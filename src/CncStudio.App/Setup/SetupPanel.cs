using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Dialogs;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Setup;

/// <summary>
/// O que o painel devolve ao salvar: o bruto escolhido, as fixações e as ferramentas (null = não mexer nas do setup), o porta-ferramenta
/// da última fresa (padrão das próximas) e se é para simular em seguida.
/// </summary>
public sealed record SetupPanelResult(StockChoice Stock, List<SetupFixture>? Fixtures, List<SetupTool>? Tools, (double D, double L)? LastHolder, bool Simulate, List<WorkOffsetEntry>? WorkOffsets = null);

/// <summary>
/// SETUP-DESK-01: Setup de Usinagem ao lado do programa (imagens 14–16 aprovadas em 19/12). Fica no lugar do gráfico; o editor
/// continua à esquerda. Abas dos passos no topo (01 Bruto, 02 Fixação, 03 Posição, 04 Ferramentas), desenho com cotas no meio, campos
/// do passo à direita e rodapé Cancelar / Salvar / Salvar e simular. S2: Bruto. S3: Fixação e Posição. S4: Ferramentas.
/// </summary>
public sealed class SetupPanel : UserControl
{
    public const int StepStock = 0, StepFixture = 1, StepPosition = 2, StepTools = 3;

    private readonly bool _lathe;
    private readonly StockStep _stock;
    private readonly FixtureStep _fixture;
    private readonly ToolsStep _tools;
    private readonly OffsetsBlock _offsets;
    private readonly ToolDrawing _toolDrawing = new();
    private readonly Panel _centerHost = new();
    private readonly Control _setupCenter;
    private readonly Control _toolsCenter;
    private readonly SetupDrawing _drawing = new();
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
    private readonly TextBlock[] _summaries = new TextBlock[4];
    private readonly Border[] _tabs = new Border[4];
    private readonly StackPanel _right = new() { Spacing = 14, Margin = new Thickness(16, 12, 16, 16) };
    private readonly ScrollViewer _rightScroll;
    private readonly TextBlock _recapTitle;
    private readonly TextBlock _recap = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Opacity = 0.85 };
    private readonly Button _saveButton = new() { Content = "Salvar", MinWidth = 96 };
    private readonly Button _simulateButton = new() { Content = "Salvar e simular", MinWidth = 140 };
    private readonly Button _cancelButton = new() { Content = "Cancelar", MinWidth = 96 };
    private readonly Button _writeButton = new() { Content = "Gravar no programa" };
    private readonly WrapPanel _checks = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly IReadOnlyList<Move> _moves;
    private int _step = -1;

    public SetupPanel(MachiningSetup setup, MachineKind machine, Bounds3 cutting, string programText, string dialectName, bool fromCam, string? camNote,
        IEnumerable<(int Number, int Line)> usedTools, (double D, double L) holder, IReadOnlyList<Move> moves,
        IReadOnlyList<WorkOffsetEntry> workOffsets, IReadOnlyList<BankTool>? cabinet = null, double defaultDiameter = 10)
    {
        _offsets = new OffsetsBlock(workOffsets, dialectName == "Siemens" ? SetupLineMarker.Offsets(programText) : []);
        _lathe = machine == MachineKind.Lathe;
        _moves = moves;
        _tools = new ToolsStep(setup, _lathe, programText, usedTools, holder, cabinet, defaultDiameter);
        _tools.Changed += Redraw;
        _stock = new StockStep(setup.Stock, machine, cutting, programText, fromCam, camNote);
        _fixture = new FixtureStep(setup.Fixtures.FirstOrDefault(), _lathe);
        _drawing.Machine = machine;
        _drawing.CotaClicked += OnCotaClicked;
        _stock.StockChanged += Redraw;
        _stock.HintChanged += () =>
        {
            if (_step is StepStock or StepPosition)
            {
                _hint.Text = _stock.Hint;
            }
        };
        _fixture.Changed += Redraw;
        _recapTitle = StockStep.Heading("", top: 6);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto,Auto") };
        root.Bind(BackgroundProperty, root.GetResourceObservable("PanelBackground"));

        // Cabeçalho
        var header = new DockPanel { Margin = new Thickness(16, 10, 12, 8) };
        var close = new Button { Content = "✕ volta ao gráfico", Classes = { "flat" }, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(close, "Fecha o setup sem salvar (Esc)");
        close.Click += (_, _) => Finish(null);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var side = new TextBlock { Text = "ao lado do programa ·", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7, FontSize = 12.5, Margin = new Thickness(0, 0, 2, 0) };
        DockPanel.SetDock(side, Dock.Right);
        header.Children.Add(side);
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(new TextBlock { Text = "Setup de Usinagem", FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(Chip((_lathe ? "Torno" : "Fresa") + " · " + dialectName));
        header.Children.Add(title);
        root.Children.Add(header);

        // Abas dos passos
        var steps = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        steps.Bind(BackgroundProperty, steps.GetResourceObservable("RibbonBackground"));
        string[] names = ["Bruto", "Fixação", "Posição", "Ferramentas"];
        for (int i = 0; i < 4; i++)
        {
            steps.Children.Add(StepTab(i, names[i], null));
        }

        Grid.SetRow(steps, 1);
        root.Children.Add(steps);

        // Corpo: desenho (meio) e campos (direita)
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,1,370") };
        Grid.SetRow(body, 2);
        root.Children.Add(body);

        var center = new DockPanel();
        var viewBar = new DockPanel { Margin = new Thickness(16, 8, 12, 4) };
        var views = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var cotas = new ToggleButton { Content = "Cotas", IsChecked = true, Padding = new Thickness(14, 5) };
        cotas.Classes.Add("seg");
        cotas.Click += (_, _) => cotas.IsChecked = true;
        var view3d = new ToggleButton { Content = "3D", IsEnabled = false, Padding = new Thickness(14, 5) };
        view3d.Classes.Add("seg");
        ToolTip.SetTip(view3d, "3D do setup: numa próxima fatia (usa o OpenGL do Windows)");
        views.Children.Add(cotas);
        views.Children.Add(view3d);
        DockPanel.SetDock(views, Dock.Left);
        viewBar.Children.Add(views);
        viewBar.Children.Add(new TextBlock
        {
            Text = "Cotas com cadeado vêm do programa. Clique numa cota laranja para mudar.", TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), FontSize = 12.5, Opacity = 0.85,
        });
        DockPanel.SetDock(viewBar, Dock.Top);
        center.Children.Add(viewBar);

        var legend = new WrapPanel { Margin = new Thickness(16, 6, 16, 8) };
        legend.Children.Add(Key("#4F86BC", _lathe ? "barra" : "bruto"));
        legend.Children.Add(Key("#6B7886", _lathe ? "placa e castanhas" : "fixação"));
        legend.Children.Add(Key(null, "cadeado = do programa · mm"));
        legend.Children.Add(Key("#F08A24", "cota editável"));
        DockPanel.SetDock(legend, Dock.Bottom);
        center.Children.Add(legend);
        center.Children.Add(_drawing);
        _setupCenter = center;

        // S4: lista das ferramentas e o desenho da escolhida no lugar do desenho do bruto
        var toolsCenter = new Grid { ColumnDefinitions = new ColumnDefinitions("180,1,*") };
        toolsCenter.Children.Add(_tools.ListView);
        var listLine = new Border();
        listLine.Bind(Border.BackgroundProperty, listLine.GetResourceObservable("SubtleBorder"));
        Grid.SetColumn(listLine, 1);
        toolsCenter.Children.Add(listLine);
        var toolView = new DockPanel();
        var toolNote = new TextBlock { Text = "Muda ao vivo com os campos.", TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Opacity = 0.85, Margin = new Thickness(16, 10, 12, 0) };
        DockPanel.SetDock(toolNote, Dock.Top);
        toolView.Children.Add(toolNote);
        toolView.Children.Add(_toolDrawing);
        Grid.SetColumn(toolView, 2);
        toolsCenter.Children.Add(toolView);
        _toolsCenter = toolsCenter;
        _centerHost.Children.Add(_setupCenter);
        _centerHost.Children.Add(_toolsCenter);
        body.Children.Add(_centerHost);

        var divider = new Border();
        divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("SubtleBorder"));
        Grid.SetColumn(divider, 1);
        body.Children.Add(divider);

        _rightScroll = new ScrollViewer { Content = _right, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Grid.SetColumn(_rightScroll, 2);
        body.Children.Add(_rightScroll);

        // S5: faixa Conferência (bruto na fixação, corte longe dela, ferramentas), refeita a cada mudança
        var checkBar = new DockPanel { Margin = new Thickness(16, 5, 16, 5) };
        var checkTitle = new TextBlock { Text = "Conferência", FontSize = 13, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        DockPanel.SetDock(checkTitle, Dock.Left);
        checkBar.Children.Add(checkTitle);
        // no máximo duas linhas à vista (o resto rola), para não roubar o desenho em 1280×720
        checkBar.Children.Add(new ScrollViewer { Content = _checks, MaxHeight = 40, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var checkLine = new Border { Height = 1 };
        checkLine.Bind(Border.BackgroundProperty, checkLine.GetResourceObservable("SubtleBorder"));
        var checkHost = new DockPanel();
        checkHost.Bind(BackgroundProperty, checkHost.GetResourceObservable("RibbonBackground"));
        DockPanel.SetDock(checkLine, Dock.Top);
        checkHost.Children.Add(checkLine);
        checkHost.Children.Add(checkBar);
        Grid.SetRow(checkHost, 3);
        root.Children.Add(checkHost);

        // Rodapé
        var footer = new DockPanel { Margin = new Thickness(16, 10) };
        var line = new Border { Height = 1 };
        line.Bind(Border.BackgroundProperty, line.GetResourceObservable("SubtleBorder"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        _simulateButton.Bind(BackgroundProperty, _simulateButton.GetResourceObservable("ActionBrush"));
        _simulateButton.Foreground = Brushes.Black;
        _simulateButton.FontWeight = FontWeight.SemiBold;
        _writeButton.Classes.Add("flat");
        ToolTip.SetTip(_writeButton, "Escreve o BRUTO e as linhas FERRAMENTA no começo do programa, como no web. O Desfazer do editor volta.");
        buttons.Children.Add(_writeButton);
        buttons.Children.Add(_cancelButton);
        buttons.Children.Add(_saveButton);
        buttons.Children.Add(_simulateButton);
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_hint);
        var footerHost = new DockPanel();
        DockPanel.SetDock(line, Dock.Top);
        footerHost.Children.Add(line);
        footerHost.Children.Add(footer);
        Grid.SetRow(footerHost, 4);
        root.Children.Add(footerHost);

        _cancelButton.Click += (_, _) => Finish(null);
        _writeButton.Click += (_, _) => WriteHeader();
        _saveButton.Click += (_, _) => Save(simulate: false);
        _simulateButton.Click += (_, _) => Save(simulate: true);
        KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape)
            {
                Finish(null);
                e.Handled = true;
            }
        };
        ActualThemeVariantChanged += (_, _) => StyleTabs();

        Content = root;
        ShowStep(StepStock);
    }

    /// <summary>Fechou: resultado para salvar, ou null (cancelado).</summary>
    public event Action<SetupPanelResult?>? Finished;

    /// <summary>S5: gravar o cabeçalho (bruto e ferramentas do Setup) no texto do programa. A janela escreve com um passo de Desfazer.</summary>
    public event Action<MachiningSetup>? WriteHeaderRequested;

    /// <summary>Itens da faixa Conferência agora (para as fotos e os testes sem tela).</summary>
    public IReadOnlyList<SetupCheck> Checks { get; private set; } = [];

    /// <summary>Texto do rodapé (dica ou erro).</summary>
    public string HintText => _hint.Text ?? "";

    /// <summary>Mostra uma mensagem no rodapé (ex.: o cabeçalho foi gravado).</summary>
    public void ShowHint(string text) => _hint.Text = text;

    public StockStep StockStep => _stock;

    public FixtureStep FixtureStep => _fixture;

    public ToolsStep ToolsStep => _tools;

    public ToolDrawing ToolDrawing => _toolDrawing;

    public SetupDrawing Drawing => _drawing;

    public int Step => _step;

    /// <summary>Abre um passo: campos dele à direita e o resumo de outro passo embaixo.</summary>
    public void ShowStep(int step)
    {
        if (step == _step)
        {
            return;
        }

        _step = step;
        _right.Children.Clear();
        _setupCenter.IsVisible = step != StepTools;
        _toolsCenter.IsVisible = step == StepTools;
        switch (step)
        {
            case StepTools:
                _right.Children.Add(_tools.Fields);
                _recapTitle.Text = "BRUTO E FIXAÇÃO (RESUMO)";
                _hint.Text = "Campo vazio fica vazio: o desenho mostra \"?\" e o Salvar pede a medida.";
                break;
            case StepFixture:
                _right.Children.Add(_fixture);
                _recapTitle.Text = "01 · BRUTO (RESUMO)";
                _hint.Text = _lathe ? "A placa fica salva junto do programa; o texto do programa não muda." : "A fixação fica salva junto do programa; o texto do programa não muda.";
                break;
            case StepPosition:
                _right.Children.Add(_stock.PositionView);
                _right.Children.Add(_offsets.View);
                _recapTitle.Text = "02 · FIXAÇÃO (RESUMO)";
                _hint.Text = _stock.Hint;
                break;
            default:
                _right.Children.Add(_stock);
                _recapTitle.Text = "02 · FIXAÇÃO (RESUMO)";
                _hint.Text = _stock.Hint;
                break;
        }

        _right.Children.Add(_recapTitle);
        _right.Children.Add(_recap);
        _rightScroll.Offset = default;
        StyleTabs();
        Redraw();
    }

    private void OnCotaClicked(string key)
    {
        int step = key.StartsWith("fix.", StringComparison.Ordinal) ? StepFixture : key is "top" or "x" or "y" ? StepPosition : StepStock;
        ShowStep(step);
        Dispatcher.UIThread.Post(() =>
        {
            if (step == StepFixture)
            {
                _fixture.FocusField(key);
            }
            else
            {
                _stock.FocusField(key);
            }
        }, DispatcherPriority.Background);
    }

    private void Redraw()
    {
        _drawing.Stock = _stock.Work;
        _drawing.Locked = _stock.Locked;
        _drawing.Fixture = _fixture.Work;
        _drawing.Missing = _stock.Missing.Concat(_fixture.Missing).ToHashSet();
        _drawing.Refresh();
        _summaries[StepStock].Text = _stock.Summary;
        _summaries[StepFixture].Text = _fixture.Summary;
        _summaries[StepPosition].Text = _stock.PositionSummary;
        _summaries[StepTools].Text = _tools.Summary;
        _recap.Text = _step switch
        {
            StepFixture => _stock.Summary + ".",
            StepTools => _stock.Summary + ". " + _fixture.Summary + ".",
            _ => _fixture.Summary + ".",
        };
        _toolDrawing.Tool = _tools.Shown;
        _toolDrawing.Title = _tools.ShownLabel;
        _toolDrawing.Problem = _tools.ShownProblem;
        _toolDrawing.Refresh();
        Review();
    }

    /// <summary>Refaz a faixa Conferência: regras do Core (bruto e fixação) mais a geometria das ferramentas.</summary>
    private void Review()
    {
        var checks = new List<SetupCheck>();
        if (_stock.Missing.Count > 0)
        {
            checks.Add(new SetupCheck(SetupCheckLevel.Warning, "Preencha o bruto para conferir a fixação"));
        }
        else if (_fixture.Result(_stock.Work, out _) is { } fixtures)
        {
            checks.AddRange(SetupReview.Check(_stock.Work, fixtures.FirstOrDefault(), _moves, _lathe ? MachineKind.Lathe : MachineKind.Mill));
        }
        else
        {
            checks.Add(new SetupCheck(SetupCheckLevel.Warning, "Preencha a fixação para conferir"));
        }

        (int ok, int total, string? problem) = _tools.Review();
        if (total > 0)
        {
            checks.Add(problem is null
                ? new SetupCheck(SetupCheckLevel.Ok, total == 1 ? "1 ferramenta com geometria OK" : $"{total} ferramentas com geometria OK")
                : new SetupCheck(SetupCheckLevel.Warning, $"{ok} de {total} ferramentas OK · {problem.TrimEnd('.')}"));
        }

        checks = [.. checks.OrderByDescending(c => c.Level)]; // problema primeiro (a faixa mostra duas linhas)
        Checks = checks;
        _checks.Children.Clear();
        foreach (SetupCheck c in checks)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 1, 22, 1) };
            (string mark, string color) = c.Level switch
            {
                SetupCheckLevel.Ok => ("✓", "#3FB950"),
                SetupCheckLevel.Warning => ("!", "#F08A24"),
                _ => ("✕", "#F85149"),
            };
            row.Children.Add(new TextBlock { Text = mark, FontWeight = FontWeight.Bold, Foreground = Brush.Parse(color), FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = c.Text, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            _checks.Children.Add(row);
        }
    }

    /// <summary>S5: monta o setup como está na tela (bruto, fixação e todas as ferramentas da lista) e pede à janela para gravar.</summary>
    private void WriteHeader()
    {
        StockChoice? choice = _stock.Result(out string? error);
        if (choice is null)
        {
            ShowStep(_stock.Missing.Any(k => k is "top" or "x" or "y") ? StepPosition : StepStock);
            _hint.Text = error ?? "";
            return;
        }

        List<SetupTool>? tools = _tools.ForHeader(out error);
        if (tools is null)
        {
            ShowStep(StepTools);
            _hint.Text = "Para gravar no programa: " + (error ?? "");
            return;
        }

        var setup = new MachiningSetup { Stock = choice.Stock ?? _stock.Work, Tools = tools };
        WriteHeaderRequested?.Invoke(setup);
    }

    private void Save(bool simulate)
    {
        StockChoice? choice = _stock.Result(out string? error);
        if (choice is null)
        {
            ShowStep(_stock.Missing.Any(k => k is "top" or "x" or "y") ? StepPosition : StepStock);
            _hint.Text = error ?? "";
            return;
        }

        // a fixação acompanha o bruto que vale (o do setup, o do programa ou o automático): centrada nele, topo no fundo dele
        List<SetupFixture>? fixtures = _fixture.Result(choice.Stock ?? _stock.Work, out error);
        if (fixtures is null)
        {
            ShowStep(StepFixture);
            _hint.Text = error ?? "";
            return;
        }

        List<SetupTool>? tools = _tools.Result(out error);
        if (tools is null)
        {
            ShowStep(StepTools);
            _hint.Text = error ?? "";
            return;
        }

        bool touchFixtures = _fixture.Edited || (!choice.Unchanged && fixtures.Count > 0);
        Finish(new SetupPanelResult(choice, touchFixtures ? fixtures : null, _tools.Edited ? tools : null, _tools.LastHolder(), simulate, _offsets.Result()));
    }

    private void Finish(SetupPanelResult? result) => Finished?.Invoke(result);

    private static Border Chip(string text)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(10, 2),
            VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = text, FontSize = 13 },
        };
        b.Bind(Border.BorderBrushProperty, b.GetResourceObservable("SubtleBorder"));
        return b;
    }

    private static Control Key(string? color, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 18, 0) };
        if (color is not null)
        {
            row.Children.Add(new Border { Width = 12, Height = 12, Background = Brush.Parse(color), CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center });
        }

        row.Children.Add(new TextBlock { Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private Control StepTab(int index, string name, string? disabledTip)
    {
        var circle = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            Child = new TextBlock { Text = $"0{index + 1}", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        circle.Bind(Border.BorderBrushProperty, circle.GetResourceObservable("SubtleBorder"));
        var summary = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Opacity = 0.75 };
        _summaries[index] = summary;
        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = name, FontSize = 14.5, FontWeight = FontWeight.SemiBold });
        text.Children.Add(summary);
        var content = new DockPanel { Margin = new Thickness(14, 8, 10, 8) };
        DockPanel.SetDock(circle, Dock.Left);
        content.Children.Add(circle);
        content.Children.Add(text);

        var tab = new Border { Child = content, BorderThickness = new Thickness(0, 0, 0, 3) };
        if (disabledTip is not null)
        {
            ToolTip.SetTip(tab, disabledTip);
        }
        else
        {
            tab.Cursor = new Cursor(StandardCursorType.Hand);
            tab.PointerPressed += (_, e) =>
            {
                ShowStep(index);
                e.Handled = true;
            };
        }

        _tabs[index] = tab;
        Grid.SetColumn(tab, index);
        return tab;
    }

    /// <summary>Aba do passo aberto com fundo e traço laranja embaixo; Ferramentas apagada até a S4.</summary>
    private void StyleTabs()
    {
        IBrush Res(string key) => this.TryFindResource(key, ActualThemeVariant, out object? v) && v is IBrush b ? b : Brushes.Transparent;
        for (int i = 0; i < _tabs.Length; i++)
        {
            Border tab = _tabs[i];
            bool active = i == _step;
            tab.Background = active ? Res("TabActive") : Brushes.Transparent;
            tab.BorderBrush = active ? Res("ActionBrush") : Brushes.Transparent;
        }
    }
}
