using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Editing;
using CncStudio.Web;

namespace CncStudio.App.Cycles;

/// <summary>
/// DESK-CICLOS-01: gaveta de ciclos do torno Fanuc à direita (só o ciclo, sem cabeçalho nem aproximação, pedido
/// do Igor em 20/12). Abas por tipo, chips dos ciclos, desenho do web, campos com unidade, código gerado e o
/// botão laranja. Com o cursor num ciclo do programa, os valores vêm de lá e o botão vira "Atualizar no programa".
/// </summary>
public sealed class CycleDrawer : Border
{
    /// <summary>Abas da gaveta e os ciclos de cada uma (os modelos são os do Core).</summary>
    public static readonly (string Tab, string[] Codes)[] Tabs =
    [
        ("Desbaste", ["G71", "G72", "G73", "G70", "G90"]),
        ("Canal", ["G75"]),
        ("Rosca", ["G76", "G92"]),
        ("Furo", ["G74"]),
        ("Facear", ["G94"]),
    ];

    private static readonly Dictionary<string, string> ShortNames = new()
    {
        ["G71"] = "Desbaste", ["G72"] = "Face", ["G73"] = "Padrão", ["G70"] = "Acabamento", ["G90"] = "Simples",
        ["G75"] = "Canal", ["G76"] = "Rosca", ["G92"] = "Rosca simples", ["G74"] = "Furo", ["G94"] = "Faceamento",
    };

    private static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, monospace");

    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly WrapPanel _chips = new();
    private readonly StackPanel _body = new() { Spacing = 10 };
    private readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _code = new() { FontFamily = Mono, FontSize = 13, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _notes = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly Button _action = new() { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 42, FontWeight = FontWeight.SemiBold, CornerRadius = new CornerRadius(8) };
    private readonly Dictionary<string, string> _values = [];
    private readonly Dictionary<string, TextBox> _boxes = [];
    private CycleDrawing? _drawing;
    private Border? _codeBox;
    private readonly Border _tabsBox;
    private string _tab = "Desbaste";
    private CycleRead? _read;
    private Func<LatheCycle, IReadOnlyDictionary<string, string>>? _defaults;
    private CycleBuild? _build;

    public CycleDrawer()
    {
        Width = 440;
        HorizontalAlignment = HorizontalAlignment.Right;
        BorderThickness = new Thickness(1, 0, 0, 0);
        Background = Brush("PanelBackground", "#161B22");
        BorderBrush = Brush("SubtleBorder", "#30363D");

        var close = new Button { Content = "✕", MinWidth = 36, Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(close, "Fechar (Esc)");
        close.Click += (_, _) => Closed?.Invoke(this, EventArgs.Empty);
        var head = new DockPanel { Margin = new Thickness(16, 12, 10, 8) };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        _title.Text = "Assistente de Ciclos · Fanuc";
        head.Children.Add(_title);

        _tabsBox = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(4), Background = Brush("CardBackground", "#1C2330"), Child = _tabs };
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(16, 0, 16, 8) };
        top.Children.Add(_tabsBox);
        top.Children.Add(_chips);

        _action.Background = Brush("ActionBrush", "#F0883E");
        _action.Foreground = Brushes.White;
        _action.Click += (_, _) =>
        {
            if (_build is { Ok: true } b)
            {
                InsertRequested?.Invoke(b.Lines);
            }
        };
        // Código gerado fixo embaixo, sempre à vista em 1280×720 (os campos rolam em cima)
        _codeBox = new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 6), MinHeight = 40,
            BorderBrush = Brush("SubtleBorder", "#30363D"), Background = Brush("EditorBackground", "#0D1117"), Child = _code,
        };
        var footStack = new StackPanel { Spacing = 6 };
        footStack.Children.Add(new TextBlock { Text = "Código gerado", FontSize = 12, Foreground = Brush("TextSecondary", "#9DA7B3") });
        footStack.Children.Add(_codeBox);
        footStack.Children.Add(_notes);
        footStack.Children.Add(_action);
        var foot = new Border { Padding = new Thickness(16, 8, 16, 12), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Brush("SubtleBorder", "#30363D"), Child = footStack };

        var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = new Border { Padding = new Thickness(16, 0, 16, 8), Child = _body } };
        var layout = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        layout.Children.Add(head);
        layout.Children.Add(top);
        layout.Children.Add(foot);
        layout.Children.Add(scroll);
        Child = layout;
    }

    /// <summary>Fechar (✕ ou Esc).</summary>
    public event EventHandler? Closed;

    /// <summary>Linhas do ciclo para pôr no programa (inserir depois do cursor ou trocar as lidas, conforme <see cref="Read"/>).</summary>
    public event Action<IReadOnlyList<string>>? InsertRequested;

    /// <summary>Ciclo aberto agora (null = nenhum, como no aviso de controle sem ciclos).</summary>
    public LatheCycle? Cycle { get; private set; }

    /// <summary>Valores digitados do ciclo aberto (para guardar o último uso).</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Ciclo lido do programa no cursor: com ele o botão atualiza as linhas em vez de inserir.</summary>
    public CycleRead? Read => _read;

    /// <summary>
    /// Abre a gaveta. "read" = ciclo do programa no cursor (valores dele, botão "Atualizar no programa"); sem ele,
    /// o último ciclo usado com os valores de "defaults" (último uso guardado).
    /// </summary>
    public void Open(CycleRead? read, Func<LatheCycle, IReadOnlyDictionary<string, string>> defaults)
    {
        _read = read;
        _defaults = defaults;
        string code = read?.Code ?? Cycle?.Code ?? "G71";
        _tab = Tabs.First(t => t.Codes.Contains(code)).Tab;
        BuildTabs();
        ShowCycle(code, read?.Values);
    }

    /// <summary>Controle ou máquina sem ciclos na gaveta: só a frase.</summary>
    public void ShowUnsupported(string text)
    {
        _read = null;
        Cycle = null;
        _build = null;
        _tabs.Children.Clear();
        _chips.Children.Clear();
        _body.Children.Clear();
        _tabsBox.IsVisible = false;
        _body.Children.Add(new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) });
        ((Control)_codeBox!.Parent!).IsVisible = false;
    }

    private void BuildTabs()
    {
        _tabsBox.IsVisible = true;
        _tabs.Children.Clear();
        foreach ((string tab, string[] codes) in Tabs)
        {
            var button = Pill(tab, tab == _tab, 74);
            button.Click += (_, _) =>
            {
                if (_tab == tab)
                {
                    return;
                }

                _tab = tab;
                _read = null; // outra aba = ciclo novo
                BuildTabs();
                ShowCycle(codes[0], null);
            };
            _tabs.Children.Add(button);
        }
    }

    private void ShowCycle(string code, IReadOnlyDictionary<string, string>? values)
    {
        LatheCycle cycle = LatheCycleTemplates.Find(code)!;
        Cycle = cycle;
        if (_read is not null && _read.Code != code)
        {
            _read = null;
        }

        _chips.Children.Clear();
        foreach (string c in Tabs.First(t => t.Tab == _tab).Codes)
        {
            var chip = Pill($"{c} {ShortNames[c]}", c == code, 0);
            chip.Margin = new Thickness(0, 0, 6, 6);
            string target = c;
            chip.Click += (_, _) =>
            {
                if (target != Cycle?.Code)
                {
                    ShowCycle(target, null);
                }
            };
            _chips.Children.Add(chip);
        }

        _values.Clear();
        foreach (var kv in values ?? _defaults?.Invoke(cycle) ?? new Dictionary<string, string>())
        {
            _values[kv.Key] = kv.Value;
        }

        _body.Children.Clear();
        _boxes.Clear();
        _body.Children.Add(new DockPanel
        {
            Children =
            {
                new TextBlock { Text = $"{cycle.Code} · {cycle.Name}", FontWeight = FontWeight.SemiBold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center },
            },
        });
        if (_read is { } read)
        {
            var tag = new Border
            {
                CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(8, 2),
                BorderBrush = Brush("SubtleBorder", "#30363D"), HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = $"lido das linhas {read.CycleFirstLine + 1}–{read.CycleLastLine + 1}", FontSize = 12 },
            };
            _body.Children.Add(tag);
        }

        _drawing = new CycleDrawing(code) { ShowSetup = false, Height = 150 };
        _body.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(6),
            BorderBrush = Brush("SubtleBorder", "#30363D"), Background = Brush("EditorBackground", "#0D1117"), Child = _drawing,
        });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, RowSpacing = 8 };
        int index = 0;
        foreach (CycleField field in cycle.Fields)
        {
            bool wide = field.Kind == CycleFieldKind.NumberList;
            if (wide && index % 2 == 1)
            {
                index++;
            }

            int row = index / 2;
            while (grid.RowDefinitions.Count <= row)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            Control cell = Field(field);
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, index % 2);
            if (wide)
            {
                Grid.SetColumnSpan(cell, 2);
                index++;
            }

            grid.Children.Add(cell);
            index++;
        }

        _body.Children.Add(grid);
        ((Control)_codeBox!.Parent!).IsVisible = true;
        _action.IsVisible = true;
        _action.Content = _read is null ? "+  Inserir ciclo no código" : "✓  Atualizar no programa";
        UpdatePreview();
    }

    private Control Field(CycleField field)
    {
        var label = new TextBlock { Text = field.Label, FontSize = 12.5, Foreground = Brush("TextSecondary", "#9DA7B3"), TextTrimming = TextTrimming.CharacterEllipsis };
        if (field.Help.Length > 0)
        {
            ToolTip.SetTip(label, field.Help);
        }

        var box = new TextBox
        {
            Text = _values.GetValueOrDefault(field.Key, ""),
            FontFamily = Mono,
            MinHeight = 34,
            Watermark = field.Required ? "" : "opcional",
        };
        if (field.Unit.Length > 0)
        {
            box.InnerRightContent = new TextBlock { Text = field.Unit, FontSize = 11.5, Foreground = Brush("TextMuted", "#7D8590"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
        }

        if (field.Help.Length > 0)
        {
            ToolTip.SetTip(box, field.Help);
        }

        box.GotFocus += (_, _) => _drawing?.Focus(field.Key);
        box.TextChanged += (_, _) =>
        {
            string text = box.Text ?? "";
            if (text.Trim().Length == 0)
            {
                _values.Remove(field.Key);
            }
            else
            {
                _values[field.Key] = text;
            }

            UpdatePreview();
        };
        _boxes[field.Key] = box;
        var cell = new StackPanel { Spacing = 3 };
        cell.Children.Add(label);
        cell.Children.Add(box);
        return cell;
    }

    /// <summary>Gera as linhas do ciclo (só o ciclo) e mostra problemas e avisos.</summary>
    public void UpdatePreview()
    {
        if (Cycle is not { } cycle)
        {
            return;
        }

        // A aproximação lida do programa (G00 antes do ciclo) só alimenta os avisos: o bloco não a escreve
        var values = new Dictionary<string, string>(_values);
        if (_read?.Values is { } read)
        {
            foreach (string key in new[] { "appX", "appZ" })
            {
                if (read.TryGetValue(key, out string? v))
                {
                    values[key] = v;
                }
            }
        }

        _build = LatheCycleTemplates.Build(cycle.Code, values, null, writeProfile: false, cycleOnly: true);
        _code.Text = _build.Lines.Count > 0 ? string.Join('\n', _build.Lines) : "—";
        var notes = _build.Problems.Select(p => "• " + p).Concat(_build.Warnings.Select(w => "⚠ " + w)).ToList();
        _notes.Text = string.Join('\n', notes);
        _notes.IsVisible = notes.Count > 0;
        _notes.Foreground = _build.Ok ? Brush("PendingBrush", "#D29922") : Brush("ErrorBrush", "#F85149");
        _action.IsEnabled = _build.Ok;
    }

    private Button Pill(string text, bool active, double minWidth)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = minWidth,
            MinHeight = 32,
            Padding = new Thickness(12, 4),
            CornerRadius = new CornerRadius(8),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            BorderThickness = new Thickness(active ? 1.5 : 1),
            FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
        };
        if (active)
        {
            button.BorderBrush = Brush("ActionBrush", "#F0883E");
            button.Foreground = Brush("ActionBrush", "#F0883E");
            button.Background = new SolidColorBrush(Color.FromArgb(0x33, 0xF0, 0x88, 0x3E));
        }
        else
        {
            button.BorderBrush = Brushes.Transparent;
            button.Background = Brushes.Transparent;
        }

        return button;
    }

    private IBrush Brush(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Avalonia.Media.Brush.Parse(fallback);
}
