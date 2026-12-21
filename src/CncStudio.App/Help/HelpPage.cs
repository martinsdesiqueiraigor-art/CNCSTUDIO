using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Help;

/// <summary>
/// DESK-FAIXA-01 S4: página Ajuda (botão "?" do topo; imagens 4 e 5 aprovadas em 21/12). Só o que existe de verdade:
/// atalhos (tabela <see cref="Shortcuts"/>), códigos G/M (os mesmos textos do "Explicar" do editor, do controle e da
/// máquina atuais), ciclos (abre a gaveta), sobre e licença, suporte. Funciona sem internet.
/// </summary>
public sealed class HelpPage : UserControl
{
    public const string SectionShortcuts = "atalhos", SectionCodes = "codigos", SectionCycles = "ciclos",
        SectionAbout = "sobre", SectionSupport = "suporte";

    public const string SupportEmail = "casillas.usinagem.br@gmail.com";

    private readonly StackPanel _nav = new() { Spacing = 2, Margin = new Thickness(8, 12) };
    private readonly ContentControl _body = new();
    private readonly TextBox _search = new() { Width = 400, Watermark = "⌕ Buscar na ajuda (atalho, G71, M08…)", FontSize = 13 };
    private readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _context = new() { FontSize = 12, Margin = new Thickness(0, 6, 0, 10), TextWrapping = TextWrapping.Wrap };
    private string _section = SectionShortcuts;
    private string _note = "";

    /// <summary>Códigos com explicação para o controle e a máquina atuais, e o nome deles ("Fanuc · Fresa").</summary>
    public Func<(IReadOnlyList<(string Code, string Text)> Entries, string Label)>? GetCodes { get; set; }

    /// <summary>Texto da gaveta de ciclos para o programa atual (null = há ciclos para ele).</summary>
    public Func<string?>? CyclesUnavailable { get; set; }

    public event Action? CyclesRequested;
    public event Action? LicensesRequested;
    public event Action? AccountRequested;
    public event Action? LogsRequested;
    public event Action<string>? CopyRequested;
    public event Action? MailRequested;

    public string VersionText { get; set; } = "";

    public HelpPage()
    {
        Background = Brush("PanelBackground", "#0D1117");
        _search.TextChanged += (_, _) => Render();

        var navBox = new Border
        {
            Width = 220,
            Background = Brush("RibbonBackground", "#11161D"),
            BorderBrush = Brush("SubtleBorder", "#30363D"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new DockPanel { Children = { Supportline(), _nav } },
        };

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(_search, Dock.Right);
        head.Children.Add(_search);
        head.Children.Add(_title);

        var content = new DockPanel { Margin = new Thickness(22, 16) };
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(_context, Dock.Top);
        content.Children.Add(head);
        content.Children.Add(_context);
        content.Children.Add(new ScrollViewer { Content = _body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var root = new DockPanel();
        DockPanel.SetDock(navBox, Dock.Left);
        root.Children.Add(navBox);
        root.Children.Add(content);
        Content = root;
        _context.Foreground = Brush("TextMuted", "#8B98A5");
        Render();
    }

    public string Section => _section;

    /// <summary>Abre numa seção; <paramref name="search"/> preenche a busca (F1 sobre um código).</summary>
    public void Show(string section, string search = "", string note = "")
    {
        _section = section;
        _note = note;
        _search.Text = search;
        Render();
    }

    private Control Supportline()
    {
        var t = new TextBlock { Text = "Suporte\n" + SupportEmail, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 10), Foreground = Brush("TextMuted", "#8B98A5") };
        var b = new Border { BorderBrush = Brush("SubtleBorder", "#30363D"), BorderThickness = new Thickness(0, 1, 0, 0), Child = t };
        DockPanel.SetDock(b, Dock.Bottom);
        return b;
    }

    private void Render()
    {
        _nav.Children.Clear();
        foreach (var (key, icon, label) in new[]
        {
            (SectionShortcuts, "⌨", "Atalhos"), (SectionCodes, "G", "Códigos G/M"), (SectionCycles, "⟲", "Ciclos (torno Fanuc)"),
            (SectionAbout, "ⓘ", "Sobre e licença"), (SectionSupport, "✉", "Suporte"),
        })
        {
            bool on = key == _section;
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
            string k = key;
            b.Click += (_, _) => Show(k);
            _nav.Children.Add(b);
        }

        string q = (_search.Text ?? "").Trim();
        _context.Text = _note;
        _context.IsVisible = _note.Length > 0;
        if (q.Length > 0 && _section is SectionShortcuts or SectionCodes)
        {
            // Busca: atalhos e códigos ao mesmo tempo
            _title.Text = "Resultado da busca";
            var stack = new StackPanel { Spacing = 14 };
            var shortcuts = Shortcuts.All.Where(s => Match(s.Keys, q) || Match(s.Text, q)).ToList();
            var codes = Codes().Entries.Where(e => Match(e.Code, q) || Match(e.Text, q)).ToList();
            if (codes.Count > 0)
            {
                stack.Children.Add(Heading($"Códigos G/M · {Codes().Label} · {codes.Count}"));
                stack.Children.Add(CodeList(codes, q));
            }

            if (shortcuts.Count > 0)
            {
                stack.Children.Add(Heading($"Atalhos · {shortcuts.Count}"));
                stack.Children.Add(ShortcutCard(null, shortcuts));
            }

            if (stack.Children.Count == 0)
            {
                stack.Children.Add(new TextBlock { Text = "Nada encontrado.", FontSize = 13, Foreground = Brush("TextMuted", "#8B98A5") });
            }

            _body.Content = stack;
            return;
        }

        switch (_section)
        {
            case SectionCodes:
                var (entries, label) = Codes();
                _title.Text = "Códigos G/M · " + label;
                if (_note.Length == 0)
                {
                    _context.Text = "Os mesmos textos do \"Explicar\" do editor. Trocar o controle (chip do editor) ou a máquina (topo) troca a lista.";
                    _context.IsVisible = true;
                }

                _body.Content = CodeList(entries, "");
                break;
            case SectionCycles:
                _title.Text = "Ciclos";
                _body.Content = CyclesView();
                break;
            case SectionAbout:
                _title.Text = "Sobre e licença";
                _body.Content = AboutView();
                break;
            case SectionSupport:
                _title.Text = "Suporte";
                _body.Content = SupportView();
                break;
            default:
                _title.Text = "Atalhos de teclado";
                var grid = new UniformGrid { Columns = 3 };
                foreach (string g in new[] { Shortcuts.Editor, Shortcuts.Simulation, Shortcuts.Window })
                {
                    grid.Children.Add(ShortcutCard(g, Shortcuts.All.Where(s => s.Group == g).ToList()));
                }

                _body.Content = grid;
                break;
        }
    }

    private (IReadOnlyList<(string Code, string Text)> Entries, string Label) Codes() => GetCodes?.Invoke() ?? ([], "");

    private static bool Match(string text, string q) => text.Contains(q, StringComparison.OrdinalIgnoreCase);

    private Control ShortcutCard(string? group, List<Shortcut> rows)
    {
        var stack = new StackPanel { Spacing = 4 };
        if (group is not null)
        {
            stack.Children.Add(Heading(group.ToUpperInvariant()));
        }

        foreach (Shortcut s in rows)
        {
            var row = new DockPanel();
            var key = new Border
            {
                Width = 104,
                Child = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(6, 2),
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(1, 1, 1, 2),
                    BorderBrush = Brush("SubtleBorder", "#3D4A5A"),
                    Background = Brush("CardBackground", "#1C2330"),
                    Child = new TextBlock { Text = s.Keys, FontSize = 11.5, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace") },
                },
            };
            DockPanel.SetDock(key, Dock.Left);
            row.Children.Add(key);
            row.Children.Add(new TextBlock { Text = s.Text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            stack.Children.Add(row);
        }

        return Card(stack, new Thickness(0, 0, 12, 12));
    }

    private Control CodeList(IEnumerable<(string Code, string Text)> entries, string q)
    {
        var stack = new StackPanel();
        bool first = true;
        foreach (var (code, text) in entries)
        {
            bool hit = q.Length > 0 && code.Equals(q, StringComparison.OrdinalIgnoreCase);
            var row = new DockPanel { Margin = new Thickness(0) };
            var c = new TextBlock
            {
                Text = code,
                Width = 70,
                FontWeight = FontWeight.SemiBold,
                FontSize = 13,
                FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"),
                Foreground = Brush("LegendG01", "#569CD6"),
            };
            DockPanel.SetDock(c, Dock.Left);
            row.Children.Add(c);
            row.Children.Add(new SelectableTextBlock { Text = text.Replace(" — ", "\n", StringComparison.Ordinal).Split('\n', 2).Last(), FontSize = 12.5, TextWrapping = TextWrapping.Wrap });
            stack.Children.Add(new Border
            {
                Padding = new Thickness(12, 8),
                BorderThickness = new Thickness(hit ? 2 : 0, first ? 0 : 1, 0, 0),
                BorderBrush = hit ? Brush("ActionBrush", "#F08A24") : Brush("SubtleBorder", "#21262D"),
                Background = hit ? new SolidColorBrush(Color.Parse("#2A2418")) : Brushes.Transparent,
                Child = row,
            });
            first = false;
        }

        if (stack.Children.Count == 0)
        {
            stack.Children.Add(new TextBlock { Text = "Nenhum código para este controle.", Margin = new Thickness(12, 8) });
        }

        return Card(stack, new Thickness(0), new Thickness(0));
    }

    private Control CyclesView()
    {
        var stack = new StackPanel { Spacing = 10, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        string? unavailable = CyclesUnavailable?.Invoke();
        stack.Children.Add(Para("A gaveta de ciclos ajuda a preencher G71, G72, G73, G70, G90, G75, G76, G92, G74 e G94 com desenho e conferência dos campos. Com o cursor num ciclo, ela lê os valores do programa."));
        if (unavailable is not null)
        {
            stack.Children.Add(Para(unavailable));
        }

        var open = ActionButton("Abrir a gaveta de ciclos (F9)", () => CyclesRequested?.Invoke());
        open.IsEnabled = unavailable is null;
        stack.Children.Add(open);
        return stack;
    }

    private Control AboutView()
    {
        var stack = new StackPanel { Spacing = 10, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        stack.Children.Add(new TextBlock { Text = VersionText, FontSize = 15, FontWeight = FontWeight.SemiBold });
        stack.Children.Add(Para("Guardado neste computador. Funciona sem internet (a conta confere a licença a cada 6 horas, com 7 dias de folga)."));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(ActionButton("Conta e licença", () => AccountRequested?.Invoke(), primary: false));
        row.Children.Add(ActionButton("Licenças de terceiros", () => LicensesRequested?.Invoke(), primary: false));
        stack.Children.Add(row);
        return stack;
    }

    private Control SupportView()
    {
        var stack = new StackPanel { Spacing = 10, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        stack.Children.Add(Para("Dúvida, erro ou sugestão: escreva para"));
        stack.Children.Add(new SelectableTextBlock { Text = SupportEmail, FontSize = 15, FontWeight = FontWeight.SemiBold });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(ActionButton("Escrever e-mail", () => MailRequested?.Invoke()));
        row.Children.Add(ActionButton("Copiar e-mail", () => CopyRequested?.Invoke(SupportEmail), primary: false));
        stack.Children.Add(row);
        stack.Children.Add(Para("Se o programa mostrou um erro, mande junto o arquivo da pasta de registros (o último do dia)."));
        stack.Children.Add(ActionButton("Abrir a pasta de registros de erro", () => LogsRequested?.Invoke(), primary: false));
        return stack;
    }

    private TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 11.5,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 0, 0, 6),
        Foreground = Brush("ActionText", "#F5B26B"),
    };

    private TextBlock Para(string text) => new() { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Brush("TextSecondary", "#C9D1D9") };

    private Button ActionButton(string text, Action click, bool primary = true)
    {
        var b = new Button { Content = text, Padding = new Thickness(14, 7), HorizontalAlignment = HorizontalAlignment.Left };
        if (primary)
        {
            b.Background = Brush("ActionBrush", "#F08A24");
            b.Foreground = Brushes.White;
        }

        b.Click += (_, _) => click();
        return b;
    }

    private Border Card(Control child, Thickness margin, Thickness? padding = null) => new()
    {
        Child = child,
        Margin = margin,
        Padding = padding ?? new Thickness(12, 10),
        CornerRadius = new CornerRadius(6),
        BorderThickness = new Thickness(1),
        BorderBrush = Brush("SubtleBorder", "#30363D"),
        Background = Brush("RibbonBackground", "#161B22"),
    };

    private static IBrush Brush(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Avalonia.Media.Brush.Parse(fallback);
}
