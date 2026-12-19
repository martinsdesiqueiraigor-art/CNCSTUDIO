using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using CncStudio.App.Dialogs;
using CncStudio.Core.Geometry;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.App.Setup;

/// <summary>O que o painel devolve ao fechar: o bruto escolhido e se é para simular em seguida.</summary>
public sealed record SetupPanelResult(StockChoice Stock, bool Simulate);

/// <summary>
/// SETUP-DESK-01 S2: Setup de Usinagem ao lado do programa (imagens 14–16 aprovadas em 19/12). Fica no lugar do gráfico; o editor
/// continua à esquerda. Abas dos passos no topo (01 Bruto, 02 Fixação, 03 Posição, 04 Ferramentas), desenho com cotas no meio, campos
/// à direita e rodapé Cancelar / Salvar / Salvar e simular. Nesta fatia só o passo 01 Bruto é editável; 02–04 chegam nas S3 e S4.
/// </summary>
public sealed class SetupPanel : UserControl
{
    private readonly StockStep _stock;
    private readonly SetupDrawing _drawing = new();
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
    private readonly TextBlock _stockSummary = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _saveButton = new() { Content = "Salvar", MinWidth = 96 };
    private readonly Button _simulateButton = new() { Content = "Salvar e simular", MinWidth = 140 };
    private readonly Button _cancelButton = new() { Content = "Cancelar", MinWidth = 96 };

    public SetupPanel(MachiningSetup setup, MachineKind machine, Bounds3 cutting, string programText, string dialectName, bool fromCam, string? camNote)
    {
        bool lathe = machine == MachineKind.Lathe;
        _stock = new StockStep(setup.Stock, machine, cutting, programText, fromCam, camNote);
        _drawing.Machine = machine;
        _drawing.CotaClicked += _stock.FocusField;
        _stock.StockChanged += Redraw;
        _stock.HintChanged += () => _hint.Text = _stock.Hint;

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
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
        title.Children.Add(Chip((lathe ? "Torno" : "Fresa") + " · " + dialectName));
        header.Children.Add(title);
        root.Children.Add(header);

        // Abas dos passos
        var steps = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        steps.Bind(BackgroundProperty, steps.GetResourceObservable("RibbonBackground"));
        steps.Children.Add(StepTab(0, "01", "Bruto", _stockSummary, active: true, null));
        steps.Children.Add(StepTab(1, "02", "Fixação", Summary(FixtureSummary(setup.Fixtures.FirstOrDefault(), lathe)), active: false, "Fixação: próxima fatia (S3)"));
        steps.Children.Add(StepTab(2, "03", "Posição", Summary(lathe ? "X0 no eixo · Z da face no passo 01" : "zero do programa · no passo 01"), active: false, "Posição: próxima fatia (S3); por enquanto fica no passo 01"));
        steps.Children.Add(StepTab(3, "04", "Ferramentas", Summary($"{setup.Tools.Count} no setup"), active: false, "Ferramentas: fatia S4"));
        Grid.SetRow(steps, 1);
        root.Children.Add(steps);

        // Corpo: desenho (meio) e campos (direita)
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,1,370") };
        Grid.SetRow(body, 2);
        root.Children.Add(body);

        var center = new DockPanel();
        var viewBar = new DockPanel { Margin = new Thickness(16, 8, 12, 4) };
        var views = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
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

        var legend = new DockPanel { Margin = new Thickness(16, 6, 16, 8) };
        var keys = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        keys.Children.Add(Key("#4F86BC", lathe ? "barra" : "bruto"));
        keys.Children.Add(Key(null, "cadeado = do programa · mm"));
        keys.Children.Add(Key("#F08A24", "cota editável"));
        legend.Children.Add(keys);
        DockPanel.SetDock(legend, Dock.Bottom);
        center.Children.Add(legend);
        center.Children.Add(_drawing);
        body.Children.Add(center);

        var divider = new Border();
        divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("SubtleBorder"));
        Grid.SetColumn(divider, 1);
        body.Children.Add(divider);

        var right = new StackPanel { Spacing = 14, Margin = new Thickness(16, 12, 16, 16) };
        right.Children.Add(_stock);
        right.Children.Add(StockStep.Heading("02 · FIXAÇÃO (RESUMO)", top: 6));
        right.Children.Add(new TextBlock { Text = FixtureSummary(setup.Fixtures.FirstOrDefault(), lathe) + ". Editar a fixação chega na próxima fatia.", TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Opacity = 0.85 });
        var scroll = new ScrollViewer { Content = right, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Grid.SetColumn(scroll, 2);
        body.Children.Add(scroll);

        // Rodapé
        var footer = new DockPanel { Margin = new Thickness(16, 10) };
        var line = new Border { Height = 1 };
        line.Bind(Border.BackgroundProperty, line.GetResourceObservable("SubtleBorder"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        _simulateButton.Classes.Add("accent");
        _simulateButton.Bind(BackgroundProperty, _simulateButton.GetResourceObservable("ActionBrush"));
        _simulateButton.Foreground = Brushes.Black;
        _simulateButton.FontWeight = FontWeight.SemiBold;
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
        Grid.SetRow(footerHost, 3);
        root.Children.Add(footerHost);

        _cancelButton.Click += (_, _) => Finish(null);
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

        Content = root;
        _hint.Text = _stock.Hint;
        Redraw();
    }

    /// <summary>Fechou: resultado para salvar, ou null (cancelado).</summary>
    public event Action<SetupPanelResult?>? Finished;

    /// <summary>Passo 01 (para testes e para o foco ao abrir).</summary>
    public StockStep StockStep => _stock;

    public SetupDrawing Drawing => _drawing;

    private void Redraw()
    {
        _drawing.Stock = _stock.Work;
        _drawing.Locked = _stock.Locked;
        _drawing.Missing = _stock.Missing;
        _drawing.Refresh();
        _stockSummary.Text = _stock.Summary;
    }

    private void Save(bool simulate)
    {
        StockChoice? choice = _stock.Result(out string? error);
        if (choice is null)
        {
            _hint.Text = error ?? "";
            return;
        }

        Finish(new SetupPanelResult(choice, simulate));
    }

    private void Finish(SetupPanelResult? result) => Finished?.Invoke(result);

    private static TextBlock Summary(string text) => new() { Text = text, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };

    /// <summary>"Placa de 3 castanhas · preso 13" etc. (só leitura nesta fatia).</summary>
    private static string FixtureSummary(SetupFixture? f, bool lathe)
    {
        if (f is null)
        {
            return "Sem fixação";
        }

        string N(double v) => SetupDrawing.Num(v);
        return f.Kind switch
        {
            SetupFixtureKind.ThreeJawChuck when lathe => f.GripLength is { } g ? $"Placa 3 castanhas · preso {N(g)}" : "Placa 3 castanhas",
            SetupFixtureKind.ThreeJawChuck => "Placa 3 castanhas",
            SetupFixtureKind.Clamp => "Grampo",
            _ => $"Morsa · abertura {N(f.JawOpening)}",
        };
    }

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
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (color is not null)
        {
            row.Children.Add(new Border { Width = 12, Height = 12, Background = Brush.Parse(color), CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center });
        }

        row.Children.Add(new TextBlock { Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static Control StepTab(int column, string number, string name, TextBlock summary, bool active, string? disabledTip)
    {
        var circle = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = number, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        circle.Bind(Border.BorderBrushProperty, circle.GetResourceObservable("SubtleBorder"));
        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = name, FontSize = 14.5, FontWeight = FontWeight.SemiBold });
        text.Children.Add(summary);
        summary.Opacity = 0.75;
        var content = new DockPanel { Margin = new Thickness(14, 8, 10, 8) };
        DockPanel.SetDock(circle, Dock.Left);
        circle.Margin = new Thickness(0, 0, 10, 0);
        content.Children.Add(circle);
        content.Children.Add(text);

        var tab = new Border { Child = content, BorderThickness = new Thickness(0, 0, 0, 3) };
        if (active)
        {
            tab.Bind(Border.BackgroundProperty, tab.GetResourceObservable("TabActive"));
            tab.Bind(Border.BorderBrushProperty, tab.GetResourceObservable("ActionBrush"));
        }
        else
        {
            tab.BorderBrush = Brushes.Transparent;
            content.Opacity = 0.55;
        }

        if (disabledTip is not null)
        {
            ToolTip.SetTip(tab, disabledTip);
        }

        Grid.SetColumn(tab, column);
        return tab;
    }
}
