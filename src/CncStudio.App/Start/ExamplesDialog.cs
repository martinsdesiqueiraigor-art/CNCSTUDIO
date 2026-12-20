using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Start;

/// <summary>
/// DESK-INICIO-01 S2: janela de Exemplos (imagem 05). Peças de teste em destaque e os exemplos de cada pasta de
/// "samples", com busca e prévia (o comentário do começo do arquivo). Fecha com o caminho escolhido (null = cancelou).
/// </summary>
public sealed class ExamplesDialog : Window
{
    /// <summary>Pastas mostradas, na ordem (caminho relativo a "samples" e título da seção).</summary>
    private static readonly (string Folder, string Title)[] Sections =
    [
        ("pecas-teste", "PEÇAS DE TESTE"),
        (Path.Combine("exemplos", "fanuc-fresa"), "FANUC FRESA"),
        (Path.Combine("exemplos", "fanuc-torno"), "FANUC TORNO"),
        (Path.Combine("exemplos", "siemens-fresa"), "SIEMENS FRESA"),
        (Path.Combine("exemplos", "siemens-torno"), "SIEMENS TORNO"),
        ("ferramentas-torno", "TORNO · PEÇAS COM FERRAMENTAS"),
        ("macros", "MACROS"),
        ("academy", "ACADEMY"),
        ("", "GERAIS"),
    ];

    private static readonly string[] Extensions = [".nc", ".mpf", ".spf", ".tap", ".txt"];

    private static readonly HashSet<string> Keywords = ["WHILE", "FOR", "REPEAT", "IF", "GOTOB", "MCALL", "CR", "ATRANS", "ELSE"];

    private readonly List<Example> _all = [];
    private readonly StackPanel _list = new() { Spacing = 6 };
    private readonly TextBox _search = new() { Watermark = "buscar: G76, rosca, macro…", Width = 320 };
    private readonly TextBlock _previewTitle = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _previewText = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
    private readonly TextBlock _previewLines = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
    private readonly Button _open = new() { Content = "Abrir exemplo", Padding = new Thickness(18, 8), CornerRadius = new CornerRadius(8), FontWeight = FontWeight.SemiBold, IsEnabled = false };
    private Example? _selected;
    private Button? _selectedButton;

    /// <summary>Um arquivo de exemplo.</summary>
    public sealed record Example(string Path, string Section, string Code, string Title, string Description, int Lines);

    public ExamplesDialog()
        : this(System.IO.Path.Combine(AppContext.BaseDirectory, "samples"))
    {
    }

    public ExamplesDialog(string samplesFolder)
    {
        Title = "Exemplos";
        Width = 1040;
        Height = 640;
        MinWidth = 820;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Res("PanelBackground", "#161B22");
        Load(samplesFolder);

        var head = new DockPanel { Margin = new Thickness(20, 14, 20, 10) };
        DockPanel.SetDock(_search, Dock.Right);
        head.Children.Add(_search);
        head.Children.Add(new TextBlock { Text = "Exemplos", FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        _search.TextChanged += (_, _) => Fill();

        var preview = new StackPanel { Spacing = 10, Margin = new Thickness(18) };
        preview.Children.Add(_previewTitle);
        preview.Children.Add(_previewText);
        preview.Children.Add(_previewLines);
        preview.Children.Add(new TextBlock { Text = "Abre numa aba nova; o exemplo original não muda.", FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Res("TextMuted", "#7D8590"), Margin = new Thickness(0, 12, 0, 0) });
        var previewBox = new Border { Width = 320, BorderThickness = new Thickness(1, 0, 0, 0), BorderBrush = Res("SubtleBorder", "#30363D"), Child = preview };

        var cancel = new Button { Content = "Cancelar", Padding = new Thickness(16, 8), CornerRadius = new CornerRadius(8), IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        _open.Background = Res("ActionBrush", "#F0883E");
        _open.Foreground = Brushes.White;
        _open.IsDefault = true;
        _open.Click += (_, _) => Close(_selected?.Path);
        var foot = new DockPanel { Margin = new Thickness(20, 10, 20, 14) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        buttons.Children.Add(cancel);
        buttons.Children.Add(_open);
        DockPanel.SetDock(buttons, Dock.Right);
        foot.Children.Add(buttons);
        foot.Children.Add(new TextBlock { Text = $"{_all.Count} exemplos · funcionam sem internet", VerticalAlignment = VerticalAlignment.Center, Foreground = Res("TextMuted", "#7D8590") });

        var middle = new DockPanel();
        DockPanel.SetDock(previewBox, Dock.Right);
        middle.Children.Add(previewBox);
        middle.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = new Border { Padding = new Thickness(20, 4, 16, 12), Child = _list } });

        var root = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        root.Children.Add(head);
        root.Children.Add(foot);
        root.Children.Add(new Border { Height = 1, Background = Res("SubtleBorder", "#30363D") }.WithDock(Dock.Bottom));
        root.Children.Add(middle);
        Content = root;

        Fill();
        if (_all.FirstOrDefault() is { } first)
        {
            Select(first, null);
        }
    }

    /// <summary>Exemplos lidos (para as fotos e testes sem tela).</summary>
    public IReadOnlyList<Example> All => _all;

    private void Load(string samplesFolder)
    {
        foreach ((string folder, string title) in Sections)
        {
            string dir = System.IO.Path.Combine(samplesFolder, folder);
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (string file in Directory.GetFiles(dir).Where(f => Extensions.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())).Order(StringComparer.OrdinalIgnoreCase))
            {
                string[] lines;
                try
                {
                    lines = File.ReadAllLines(file);
                }
                catch (IOException)
                {
                    continue;
                }

                string description = string.Join(' ', lines.Take(15).Select(Comment).Where(c => c.Length > 0).Take(4));
                (string code, string name) = Name(System.IO.Path.GetFileNameWithoutExtension(file), description);
                _all.Add(new Example(file, title, code, name, description, lines.Length));
            }
        }
    }

    /// <summary>"01_G71_G70_DESBASTE_E_ACABAMENTO" → ("G71/G70", "Desbaste e acabamento").</summary>
    internal static (string Code, string Title) Name(string stem, string description)
    {
        string[] parts = stem.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var codes = new List<string>();
        var words = new List<string>();
        foreach (string part in parts)
        {
            string p = part.ToUpperInvariant();
            if (words.Count == 0 && Regex.IsMatch(p, @"^\d+$"))
            {
                continue;
            }

            if (words.Count == 0 && (Regex.IsMatch(p, @"^(G|M|CYCLE|F|T)\d+$") || Keywords.Contains(p)))
            {
                codes.Add(p);
            }
            else
            {
                words.Add(part.ToLowerInvariant());
            }
        }

        string title = string.Join(' ', words);
        if (title.Length == 0 || parts.Length == 1)
        {
            title = description.Length > 0 ? description : stem;
        }

        title = title.Length > 0 ? char.ToUpperInvariant(title[0]) + title[1..] : title;
        string code = codes.Count > 0 ? string.Join('/', codes.Take(2)) : parts.Length == 1 ? stem.ToUpperInvariant() : "";
        return (code, title);
    }

    private static string Comment(string line)
    {
        string t = line.Trim();
        if (t.StartsWith('(') && t.EndsWith(')'))
        {
            return t[1..^1].Trim();
        }

        return t.StartsWith(';') ? t[1..].Trim() : "";
    }

    private void Fill()
    {
        string query = (_search.Text ?? "").Trim();
        _list.Children.Clear();
        foreach (var group in _all.Where(e => query.Length == 0 || Matches(e, query)).GroupBy(e => e.Section))
        {
            _list.Children.Add(new TextBlock
            {
                Text = $"{group.Key} ({group.Count()})", FontSize = 13, FontWeight = FontWeight.SemiBold,
                Foreground = Res("ActionText", "#F0883E"), Margin = new Thickness(0, 8, 0, 2),
            });
            var wrap = new WrapPanel();
            bool big = group.Key == "PEÇAS DE TESTE";
            foreach (Example e in group)
            {
                wrap.Children.Add(Item(e, big));
            }

            _list.Children.Add(wrap);
        }
    }

    private static bool Matches(Example e, string query) =>
        e.Code.Contains(query, StringComparison.OrdinalIgnoreCase) || e.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || e.Section.Contains(query, StringComparison.OrdinalIgnoreCase) || e.Description.Contains(query, StringComparison.OrdinalIgnoreCase);

    private Button Item(Example e, bool big)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(big ? "44,*" : "92,*") };
        grid.Children.Add(new TextBlock { Text = e.Code, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), FontSize = 13, Foreground = Res("ActionText", "#F0883E"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var title = new TextBlock { Text = e.Title, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 2, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(title, 1);
        grid.Children.Add(title);
        var button = new Button
        {
            Content = grid, Width = big ? 300 : 212, MinHeight = big ? 62 : 54, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 6),
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Res("SubtleBorder", "#30363D"),
            Background = Res("CardBackground", "#1C2330"), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        ToolTip.SetTip(button, System.IO.Path.GetFileName(e.Path));
        button.Click += (_, _) => Select(e, button);
        button.DoubleTapped += (_, _) => Close(e.Path);
        if (_selected == e)
        {
            Highlight(button);
        }

        return button;
    }

    private void Select(Example e, Button? button)
    {
        _selected = e;
        if (_selectedButton is not null)
        {
            _selectedButton.BorderBrush = Res("SubtleBorder", "#30363D");
            _selectedButton.BorderThickness = new Thickness(1);
        }

        if (button is not null)
        {
            Highlight(button);
        }

        _previewTitle.Text = e.Code.Length > 0 ? $"{e.Code} · {e.Title}" : e.Title;
        _previewText.Text = e.Description.Length > 0 ? e.Description : "Sem comentário no começo do arquivo.";
        _previewLines.Text = $"{System.IO.Path.GetFileName(e.Path)} · {e.Lines} linhas";
        _open.IsEnabled = true;
    }

    private void Highlight(Button button)
    {
        _selectedButton = button;
        button.BorderBrush = Res("ActionBrush", "#F0883E");
        button.BorderThickness = new Thickness(1.5);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            Close(null);
        }
    }

    private static IBrush Res(string key, string fallback) =>
        Application.Current?.TryFindResource(key, Application.Current.ActualThemeVariant, out object? value) == true && value is IBrush brush
            ? brush
            : Brush.Parse(fallback);
}

/// <summary>Atalho para encaixar um controle no DockPanel numa linha.</summary>
internal static class DockExtensions
{
    public static T WithDock<T>(this T control, Dock dock)
        where T : Control
    {
        DockPanel.SetDock(control, dock);
        return control;
    }
}
