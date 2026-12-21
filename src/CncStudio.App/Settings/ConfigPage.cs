using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Settings;

/// <summary>
/// DESK-FAIXA-01 S8: Config. como página (imagem 6 aprovada em 21/12). Categorias à esquerda, campos no centro, o
/// cartão "Máquina deste computador" à direita e busca no alto. Só configurações que já existem no desktop:
/// Máquina e Programa são os campos da janela de antes, sobre uma cópia, com Salvar e Cancelar; Aparência, Editor e
/// Simulação valem na hora (como nos menus de onde vieram). Ferramentas e zeros, DNC e Conta abrem as telas deles.
/// </summary>
public sealed class ConfigPage : UserControl
{
    public const string Machine = "maquina", Program = "programa", Look = "aparencia", EditorSection = "editor", Simulation = "simulacao";

    private static readonly (string Key, string Icon, string Label, string Words)[] Sections =
    [
        (Machine, "⚙", "Máquina", "máquina limites curso x y z mínimo máximo g00 rápido rotação fuso g96 rpm tempo estimado"),
        (Program, "#", "Programa", "programa números ponto decimal fanuc x10 calculadora incremento"),
        (Look, "◐", "Aparência", "aparência tema escuro claro cmyk cores"),
        (EditorSection, "✎", "Editor", "editor fonte tamanho letra explicar mouse fundo colorido linhas"),
        (Simulation, "▶", "Simulação", "simulação velocidade play vezes hd alta definição meia seção torno"),
    ];

    private readonly StackPanel _nav = new() { Spacing = 2, Margin = new Thickness(8, 12) };
    private readonly ContentControl _body = new();
    private readonly StackPanel _side = new() { Spacing = 12, Width = 290, Margin = new Thickness(0, 16, 16, 16) };
    private readonly TextBox _search = new() { Width = 340, Watermark = "⌕ Buscar configuração (G00, limite, fonte…)", FontSize = 13 };
    private readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _footer = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
    private AppSettings _edit = new();
    private string _section = Machine;

    // Campos de Máquina e Programa (os da janela de antes)
    private readonly CheckBox _limitsOn = new() { Content = "Avisar quando o programa passar dos limites" };
    private readonly NumericUpDown _minX = Num(), _maxX = Num(), _minY = Num(), _maxY = Num(), _minZ = Num(), _maxZ = Num();
    private readonly NumericUpDown _rapid = Num(100, 200_000), _spindle = Num(100, 100_000);
    private readonly RadioButton _intMm = new() { GroupName = "cfgInt", Content = "X10 = 10 mm (modo calculadora — padrão dos CAMs)" };
    private readonly RadioButton _intThousandths = new() { GroupName = "cfgInt", Content = "X10 = 0,010 mm (menor incremento — padrão de fábrica do comando)" };

    /// <summary>Configurações atuais (a página edita uma cópia).</summary>
    public Func<AppSettings>? GetSettings { get; set; }

    /// <summary>Texto da máquina e do controle que valem agora ("Fresa (automático)", "Fanuc").</summary>
    public Func<(string Machine, string Dialect)>? GetMachineLabel { get; set; }

    /// <summary>Estado das opções que valem na hora (tema claro, CMYK, fonte, explicar, fundo, velocidade, HD, meia seção visível/ligada).</summary>
    public Func<LiveOptions>? GetLive { get; set; }

    public event Action<AppSettings>? SaveRequested;
    public event Action? CancelRequested;
    public event Action<string, object>? LiveChanged;
    public event Action? ToolsRequested;
    public event Action? DncRequested;
    public event Action? AccountRequested;
    public event Action? ExportRequested;
    public event Action? ImportRequested;

    public ConfigPage()
    {
        Background = Brush("PanelBackground", "#0D1117");
        _search.TextChanged += (_, _) => OnSearch();
        foreach (var n in new[] { _minX, _maxX, _minY, _maxY, _minZ, _maxZ, _rapid, _spindle })
        {
            n.ValueChanged += (_, _) => RenderSide();
        }

        _limitsOn.IsCheckedChanged += (_, _) => RenderSide();
        _intMm.IsCheckedChanged += (_, _) => RenderSide();

        var navBox = new Border
        {
            Width = 220,
            Background = Brush("RibbonBackground", "#11161D"),
            BorderBrush = Brush("SubtleBorder", "#30363D"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = _nav,
        };

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(_search, Dock.Right);
        head.Children.Add(_search);
        head.Children.Add(_title);

        var center = new DockPanel { Margin = new Thickness(22, 16, 16, 16) };
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(_footer, Dock.Bottom);
        center.Children.Add(head);
        center.Children.Add(_footer);
        center.Children.Add(new ScrollViewer { Content = _body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var root = new DockPanel();
        DockPanel.SetDock(navBox, Dock.Left);
        DockPanel.SetDock(_side, Dock.Right);
        root.Children.Add(navBox);
        root.Children.Add(_side);
        root.Children.Add(center);
        Content = root;
    }

    /// <summary>Abre a página com os valores atuais (descarta o que não foi salvo).</summary>
    public void Open(string section = Machine)
    {
        _edit = GetSettings?.Invoke().Clone() ?? new AppSettings();
        _limitsOn.IsChecked = _edit.TravelLimitsEnabled;
        _minX.Value = (decimal?)_edit.LimitMinX;
        _maxX.Value = (decimal?)_edit.LimitMaxX;
        _minY.Value = (decimal?)_edit.LimitMinY;
        _maxY.Value = (decimal?)_edit.LimitMaxY;
        _minZ.Value = (decimal?)_edit.LimitMinZ;
        _maxZ.Value = (decimal?)_edit.LimitMaxZ;
        _rapid.Value = (decimal)_edit.RapidRate;
        _spindle.Value = (decimal)_edit.MaxSpindleSpeed;
        _intThousandths.IsChecked = _edit.FanucIntegersAsThousandths;
        _intMm.IsChecked = !_edit.FanucIntegersAsThousandths;
        _search.Text = "";
        ShowSection(section);
    }

    public void ShowSection(string section)
    {
        _section = section;
        Render();
    }

    private AppSettings Edited()
    {
        _edit.TravelLimitsEnabled = _limitsOn.IsChecked == true;
        _edit.LimitMinX = (double?)_minX.Value;
        _edit.LimitMaxX = (double?)_maxX.Value;
        _edit.LimitMinY = (double?)_minY.Value;
        _edit.LimitMaxY = (double?)_maxY.Value;
        _edit.LimitMinZ = (double?)_minZ.Value;
        _edit.LimitMaxZ = (double?)_maxZ.Value;
        _edit.RapidRate = (double)(_rapid.Value ?? 10_000);
        _edit.MaxSpindleSpeed = (double)(_spindle.Value ?? 4000);
        _edit.FanucIntegersAsThousandths = _intThousandths.IsChecked == true;
        return _edit;
    }

    private void OnSearch()
    {
        string q = (_search.Text ?? "").Trim();
        if (q.Length == 0)
        {
            return;
        }

        foreach (var s in Sections)
        {
            if (s.Words.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Label.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                if (s.Key != _section)
                {
                    ShowSection(s.Key);
                }

                return;
            }
        }
    }

    private void Render()
    {
        _nav.Children.Clear();
        foreach (var s in Sections)
        {
            _nav.Children.Add(NavButton(s.Icon, s.Label, s.Key == _section, () => ShowSection(s.Key)));
        }

        _nav.Children.Add(new Border { Height = 1, Margin = new Thickness(6, 8), Background = Brush("SubtleBorder", "#30363D") });
        _nav.Children.Add(NavButton("▣", "Ferramentas e zeros ↗", false, () => ToolsRequested?.Invoke()));
        _nav.Children.Add(NavButton("⇄", "DNC ↗", false, () => DncRequested?.Invoke()));
        _nav.Children.Add(NavButton("👤", "Conta e licença ↗", false, () => AccountRequested?.Invoke()));

        foreach (var n in new Control[] { _limitsOn, _minX, _maxX, _minY, _maxY, _minZ, _maxZ, _rapid, _spindle, _intMm, _intThousandths })
        {
            (n.Parent as Panel)?.Children.Remove(n);
        }

        var label = Sections.First(s => s.Key == _section).Label;
        _title.Text = "Configurações  ›  " + label;
        bool saved = _section is Machine or Program;
        _footer.Children.Clear();
        if (saved)
        {
            var cancel = new Button { Content = "Cancelar", Padding = new Thickness(16, 7) };
            cancel.Click += (_, _) => CancelRequested?.Invoke();
            var save = new Button { Content = "Salvar", Padding = new Thickness(18, 7), Background = Brush("ActionBrush", "#F08A24"), Foreground = Brushes.White };
            save.Click += (_, _) => SaveRequested?.Invoke(Edited().Clone());
            _footer.Children.Add(cancel);
            _footer.Children.Add(save);
        }
        else
        {
            _footer.Children.Add(new TextBlock { Text = "Estas opções valem na hora.", FontSize = 12, Foreground = Brush("TextMuted", "#8B98A5") });
        }

        _body.Content = _section switch
        {
            Program => ProgramView(),
            Look => LookView(),
            EditorSection => EditorView(),
            Simulation => SimulationView(),
            _ => MachineView(),
        };
        RenderSide();
    }

    private Control MachineView()
    {
        var limits = new Grid { ColumnDefinitions = new ColumnDefinitions("40,160,160"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), ColumnSpacing = 12, RowSpacing = 6 };
        AddCell(limits, Muted("Mínimo"), 0, 1);
        AddCell(limits, Muted("Máximo"), 0, 2);
        string[] axes = ["X", "Y", "Z"];
        NumericUpDown[][] boxes = [[_minX, _maxX], [_minY, _maxY], [_minZ, _maxZ]];
        for (int i = 0; i < 3; i++)
        {
            AddCell(limits, new TextBlock { Text = axes[i], VerticalAlignment = VerticalAlignment.Center }, i + 1, 0);
            AddCell(limits, boxes[i][0], i + 1, 1);
            AddCell(limits, boxes[i][1], i + 1, 2);
        }

        var time = new Grid { ColumnDefinitions = new ColumnDefinitions("*,180"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 6 };
        AddCell(time, new TextBlock { Text = "Velocidade de rápido G00 (mm/min)", VerticalAlignment = VerticalAlignment.Center }, 0, 0);
        AddCell(time, _rapid, 0, 1);
        AddCell(time, new TextBlock { Text = "Rotação máxima do fuso no G96 (rpm)", VerticalAlignment = VerticalAlignment.Center }, 1, 0);
        AddCell(time, _spindle, 1, 1);

        return new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Card("LIMITES DE CURSO", _limitsOn,
                    Muted("Em coordenadas do programa (zero de peça aplicado). No torno, X em diâmetro. Campo vazio = sem limite naquele sentido."), limits),
                Card("TEMPO ESTIMADO", time,
                    Muted("O tempo estimado não considera aceleração: em programas com muitos movimentos curtos o tempo real é maior.")),
            },
        };
    }

    private Control ProgramView() => Card("NÚMEROS SEM PONTO DECIMAL NO FANUC (EX.: X10)", _intMm, _intThousandths,
        Muted("No Siemens, números sem ponto sempre valem em milímetros."));

    private Control LookView()
    {
        LiveOptions live = GetLive?.Invoke() ?? new LiveOptions();
        return Card("TEMA",
            LiveRadio("Escuro (azul)", !live.LightTheme, () => LiveChanged?.Invoke("theme", "Dark")),
            LiveRadio("Claro", live.LightTheme, () => LiveChanged?.Invoke("theme", "Light")),
            LiveCheck("Tema CMYK (ciano, magenta, amarelo)", live.Cmyk, v => LiveChanged?.Invoke("cmyk", v)));
    }

    private Control EditorView()
    {
        LiveOptions live = GetLive?.Invoke() ?? new LiveOptions();
        var font = new NumericUpDown { Minimum = 8, Maximum = 40, Increment = 1, Value = (decimal)live.FontSize, Width = 140, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Left };
        font.ValueChanged += (_, e) =>
        {
            if (e.NewValue is { } v)
            {
                LiveChanged?.Invoke("font", (double)v);
            }
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { new TextBlock { Text = "Tamanho da fonte (pt)", VerticalAlignment = VerticalAlignment.Center, Width = 200 }, font } };
        return Card("EDITOR", row,
            LiveCheck("Explicar o código ao parar o mouse", live.Explain, v => LiveChanged?.Invoke("explain", v)),
            LiveCheck("Fundo colorido nas linhas de movimento", live.LineTint, v => LiveChanged?.Invoke("tint", v)),
            Muted("A fonte também muda com Ctrl + roda do mouse, Ctrl + / Ctrl −."));
    }

    private Control SimulationView()
    {
        LiveOptions live = GetLive?.Invoke() ?? new LiveOptions();
        var speed = new ComboBox { Width = 140 };
        foreach (int s in Graphics.GraphicsPanel.SpeedPresets)
        {
            speed.Items.Add($"{s}×");
        }

        speed.SelectedIndex = Math.Max(0, Array.IndexOf(Graphics.GraphicsPanel.SpeedPresets, live.Speed));
        speed.SelectionChanged += (_, _) => LiveChanged?.Invoke("speed", Graphics.GraphicsPanel.SpeedPresets[Math.Max(0, speed.SelectedIndex)]);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { new TextBlock { Text = "Velocidade do play", VerticalAlignment = VerticalAlignment.Center, Width = 200 }, speed } };
        var items = new List<Control>
        {
            row,
            LiveCheck("HD: 3D em alta definição (mais lento)", live.HighDetail, v => LiveChanged?.Invoke("hd", v)),
        };
        if (live.SectionAvailable)
        {
            items.Add(LiveCheck("Meia seção no 3D do torno", live.Section, v => LiveChanged?.Invoke("section", v)));
        }

        items.Insert(1, Muted("Vezes o tempo da máquina. A mesma escolha do botão ⏱ da simulação."));
        items.Add(Muted("O G00 e a rotação máxima do G96, que entram no tempo estimado, ficam em Máquina."));
        return Card("SIMULAÇÃO", [.. items]);
    }

    private void RenderSide()
    {
        _side.Children.Clear();
        var (machine, dialect) = GetMachineLabel?.Invoke() ?? ("", "");
        AppSettings e = Edited();
        string lim(double? a, double? b) => a is null && b is null ? "—" : $"{Fmt(a)} a {Fmt(b)}";
        var kv = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowSpacing = 5 };
        int r = 0;
        foreach (var (k, v) in new[]
        {
            ("Máquina", machine), ("Controle do programa", dialect),
            ("Limites", e.TravelLimitsEnabled ? "avisa" : "não avisa"),
            ("X", lim(e.LimitMinX, e.LimitMaxX)), ("Y", lim(e.LimitMinY, e.LimitMaxY)), ("Z", lim(e.LimitMinZ, e.LimitMaxZ)),
            ("G00", $"{e.RapidRate:0} mm/min"), ("Rotação máx. G96", $"{e.MaxSpindleSpeed:0} rpm"),
            ("Números sem ponto", e.FanucIntegersAsThousandths ? "X10 = 0,010 mm" : "X10 = 10 mm"),
        })
        {
            kv.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            AddCell(kv, Muted(k), r, 0);
            AddCell(kv, new TextBlock { Text = v, FontSize = 12, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), HorizontalAlignment = HorizontalAlignment.Right }, r, 1);
            r++;
        }

        _side.Children.Add(Card("MÁQUINA DESTE COMPUTADOR", kv, Muted("Só leitura: muda pelos campos de Máquina e Programa, e pelo topo (máquina) e o chip do editor (controle).")));
        var export = new Button { Content = "⇩ Exportar configurações (.json)", HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 7) };
        export.Click += (_, _) => ExportRequested?.Invoke();
        var import = new Button { Content = "⇧ Importar configurações (.json)", HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 7) };
        import.Click += (_, _) => ImportRequested?.Invoke();
        _side.Children.Add(Card("LEVAR PARA OUTRO PC", export, import,
            Muted("Arquivo no seu computador, sem internet. Leva máquina, programa, aparência, editor e simulação; não leva conta, licença, recentes nem ferramentas. Exporta o que está salvo.")));
    }

    private static string Fmt(double? v) => v is { } d ? d.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) : "—";

    private Button NavButton(string icon, string label, bool on, Action click)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(new TextBlock { Text = icon, Width = 18, TextAlignment = TextAlignment.Center, Foreground = Brush("RibbonIcon", "#9CC3E6") });
        row.Children.Add(new TextBlock { Text = label, FontSize = 13 });
        var b = new Button
        {
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 8),
            Background = on ? Brush("TabActiveBackground", "#1F2D44") : Brushes.Transparent,
            BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0),
            BorderBrush = Brush("SelectionBrush", "#1F6FEB"),
        };
        b.Click += (_, _) => click();
        return b;
    }

    private static CheckBox LiveCheck(string text, bool value, Action<bool> changed)
    {
        var c = new CheckBox { Content = text, IsChecked = value };
        c.IsCheckedChanged += (_, _) => changed(c.IsChecked == true);
        return c;
    }

    private static RadioButton LiveRadio(string text, bool value, Action chosen)
    {
        var c = new RadioButton { Content = text, IsChecked = value, GroupName = "cfgTheme" };
        c.IsCheckedChanged += (_, _) =>
        {
            if (c.IsChecked == true)
            {
                chosen();
            }
        };
        return c;
    }

    private static NumericUpDown Num(double min = -100_000, double max = 100_000) => new()
    {
        Minimum = (decimal)min,
        Maximum = (decimal)max,
        Increment = 10,
        FormatString = "0.###",
        Width = 160,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static void AddCell(Grid g, Control c, int row, int col)
    {
        Grid.SetRow(c, row);
        Grid.SetColumn(c, col);
        g.Children.Add(c);
    }

    private TextBlock Muted(string text) => new() { Text = text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = Brush("TextMuted", "#8B98A5"), VerticalAlignment = VerticalAlignment.Center };

    private Border Card(string title, params Control[] children)
    {
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(new TextBlock { Text = title, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = Brush("ActionText", "#F5B26B") });
        foreach (Control c in children)
        {
            stack.Children.Add(c);
        }

        return new Border
        {
            Child = stack,
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new Thickness(14, 12),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = Brush("SubtleBorder", "#30363D"),
            Background = Brush("RibbonBackground", "#161B22"),
        };
    }

    private static IBrush Brush(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Avalonia.Media.Brush.Parse(fallback);
}

/// <summary>Estado das opções que a página Config. muda na hora.</summary>
public sealed record LiveOptions(bool LightTheme = false, bool Cmyk = false, double FontSize = 14, bool Explain = false, bool LineTint = false,
    int Speed = 10, bool HighDetail = false, bool SectionAvailable = false, bool Section = false);
