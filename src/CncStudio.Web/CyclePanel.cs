using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Editing;

namespace CncStudio.Web;

/// <summary>
/// CODE-CICLOS-01: ajuda de programação (folha que sobe de baixo, com o código atrás). Lista dos ciclos
/// do torno Fanuc com filtros; ao escolher, o assistente em 3 passos (cabeçalho, aproximação, ciclo)
/// com a prévia fixa embaixo e o aviso de conferência. "Inserir no programa" devolve as linhas.
/// Segue o protótipo do Igor (11/12).
/// </summary>
public sealed class CyclePanel : UserControl
{
    private static readonly string[] Groups = ["Todos", "Desbaste", "Rosca", "Canal/Furo"];

    private readonly Border _sheet;
    private readonly TextBlock _title = new() { FontSize = 15.5, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _back = new() { Content = "← Ciclos", IsVisible = false };
    private readonly ScrollViewer _body = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(14, 10, 14, 12) };
    private readonly Border _foot = new() { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 8, 14, 12), IsVisible = false };
    private readonly TextBlock _preview = new() { FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), FontSize = 12.5, LineHeight = 18 };
    private readonly Border _previewBox = new() { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(10, 6), MaxHeight = 150 };
    private readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _insert = new() { Content = "Inserir no programa", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 44, FontWeight = FontWeight.SemiBold };

    private string _group = "Todos";
    private LatheCycle? _cycle;
    private CycleStep _step = CycleStep.Header;
    private readonly Dictionary<string, string> _values = [];
    private readonly Dictionary<CycleStep, Control> _panes = [];
    private Control? _drawing;
    private string? _note;

    public CyclePanel()
    {
        _back.Classes.Add("bar");
        _back.Click += (_, _) => ShowCatalog();
        var close = new Button { Content = new PathIcon { Width = 12, Height = 12, Data = Geometry.Parse("M6,4 L12,10 L18,4 L20,6 L14,12 L20,18 L18,20 L12,14 L6,20 L4,18 L10,12 L4,6 Z") }, MinWidth = 40, MinHeight = 36, HorizontalContentAlignment = HorizontalAlignment.Center };
        close.Classes.Add("bar");
        ToolTip.SetTip(close, "Fechar");
        close.Click += (_, _) => Closed?.Invoke(this, EventArgs.Empty);

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(14, 4, 14, 8), ColumnSpacing = 8 };
        head.Children.Add(_back);
        Grid.SetColumn(_title, 1);
        head.Children.Add(_title);
        Grid.SetColumn(close, 2);
        head.Children.Add(close);

        var handle = new Border { Width = 40, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 4) };
        handle.Bind(Border.BackgroundProperty, this.GetResourceObservable("SubtleBorder"));

        _insert.Classes.Add("bar");
        _insert.Classes.Add("primary");
        _insert.Click += (_, _) => Insert();
        var cancel = new Button { Content = "Cancelar", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 44 };
        cancel.Classes.Add("bar");
        cancel.Click += (_, _) => Closed?.Invoke(this, EventArgs.Empty);
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,1.6*"), ColumnSpacing = 8 };
        actions.Children.Add(cancel);
        Grid.SetColumn(_insert, 1);
        actions.Children.Add(_insert);

        _previewBox.Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _preview };
        _previewBox.Bind(Border.BackgroundProperty, this.GetResourceObservable("AppBackground"));
        _previewBox.Bind(Border.BorderBrushProperty, this.GetResourceObservable("SubtleBorder"));
        _foot.Child = new StackPanel { Spacing = 7, Children = { _previewBox, _status, actions } };
        _foot.Bind(Border.BorderBrushProperty, this.GetResourceObservable("SubtleBorder"));

        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        layout.Children.Add(handle);
        Grid.SetRow(head, 1);
        layout.Children.Add(head);
        Grid.SetRow(_body, 2);
        layout.Children.Add(_body);
        Grid.SetRow(_foot, 3);
        layout.Children.Add(_foot);

        _sheet = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(16, 16, 0, 0),
            VerticalAlignment = VerticalAlignment.Bottom,
            MaxWidth = 520,
            Child = layout,
        };
        _sheet.Bind(Border.BackgroundProperty, this.GetResourceObservable("BarBackground"));
        _sheet.Bind(Border.BorderBrushProperty, this.GetResourceObservable("SubtleBorder"));

        var dim = new Border { Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };
        dim.PointerPressed += (_, _) => Closed?.Invoke(this, EventArgs.Empty);
        var root = new Grid();
        root.Children.Add(dim);
        root.Children.Add(_sheet);
        Content = root;
        // A folha ocupa no máximo 92% da altura; tela baixa (teclado aberto) encolhe a prévia
        root.SizeChanged += (_, e) =>
        {
            _sheet.Height = Math.Max(260, e.NewSize.Height * 0.92); // altura fixa: os campos não pulam ao trocar de passo
            _previewBox.MaxHeight = e.NewSize.Height < 560 ? 44 : 150;
        };
    }

    public event EventHandler? Closed;

    /// <summary>Linhas para inserir no programa (o bloco completo).</summary>
    public event Action<IReadOnlyList<string>>? InsertRequested;

    /// <summary>Faz o desenho de cada ciclo (S3); o campo em foco vai em <c>focus</c>.</summary>
    public Func<LatheCycle, Control>? DrawingFactory { get; set; }

    /// <summary>Avisa o desenho do campo em foco (S3).</summary>
    public Action<Control, string>? FocusChanged { get; set; }

    /// <summary>Abre na lista. note: aviso no topo (ex.: o programa parece de fresa).</summary>
    public void Open(string? note)
    {
        _note = note;
        ShowCatalog();
    }

    // ───────────── Lista ─────────────

    private void ShowCatalog()
    {
        _cycle = null;
        _back.IsVisible = false;
        _foot.IsVisible = false;
        _title.Text = "Escolher ciclo · Fanuc torno";

        var list = new StackPanel { Spacing = 8 };
        if (_note is { } note)
        {
            list.Children.Add(new TextBlock { Text = note, FontSize = 12, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, Foreground = Orange });
        }

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (string group in Groups)
        {
            var chip = new ToggleButton { Content = group, IsChecked = group == _group, MinHeight = 34, Padding = new Thickness(12, 4), CornerRadius = new CornerRadius(17), FontSize = 12.5 };
            chip.Click += (_, _) =>
            {
                _group = group;
                ShowCatalog();
            };
            chips.Children.Add(chip);
        }

        list.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = chips });
        foreach (LatheCycle cycle in LatheCycleTemplates.All.Where(c => _group == "Todos" || c.Group == _group))
        {
            var text = new StackPanel { Spacing = 2 };
            text.Children.Add(new TextBlock { Text = cycle.Name, FontSize = 14, FontWeight = FontWeight.SemiBold });
            text.Children.Add(new TextBlock { Text = cycle.Description, FontSize = 12, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis });
            var tag = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = cycle.Code, FontFamily = _preview.FontFamily, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x6C, 0xB6, 0xFF)) },
            };
            tag.Bind(Border.BackgroundProperty, this.GetResourceObservable("HudBackground"));
            var row = new DockPanel();
            tag.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(tag, Dock.Right);
            row.Children.Add(tag);
            row.Children.Add(text);
            var card = new Button
            {
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(12, 10),
                CornerRadius = new CornerRadius(12),
            };
            card.Classes.Add("bar");
            LatheCycle chosen = cycle;
            card.Click += (_, _) => ShowWizard(chosen);
            list.Children.Add(card);
        }

        _body.Content = list;
        _body.Offset = default;
    }

    // ───────────── Assistente ─────────────

    /// <summary>Abre o assistente do ciclo com valores já preenchidos (último uso ou linha do programa).</summary>
    public void ShowWizard(LatheCycle cycle, IReadOnlyDictionary<string, string>? values = null)
    {
        _cycle = cycle;
        _back.IsVisible = true;
        _foot.IsVisible = true;
        _title.Text = $"{cycle.Code} · {cycle.Name}";
        _values.Clear();
        if (values is not null)
        {
            foreach ((string k, string v) in values)
            {
                _values[k] = v;
            }
        }

        _panes.Clear();
        foreach (CycleStep step in Enum.GetValues<CycleStep>())
        {
            _panes[step] = BuildPane(cycle, step);
        }

        _drawing = DrawingFactory?.Invoke(cycle);
        _step = CycleStep.Header;
        LayoutWizard();
        UpdatePreview();
    }

    /// <summary>Valores atuais (para guardar o último uso).</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>O ciclo aberto no assistente (null na lista).</summary>
    public LatheCycle? Cycle => _cycle;

    /// <summary>Pontos do perfil (G71/G72/G73), preenchidos pela tabela (S4).</summary>
    public List<(double X, double Z)> Profile { get; } = [];

    private void LayoutWizard()
    {
        var tabs = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6 };
        string[] names = ["1. Cabeçalho", "2. Aproxim.", "3. Ciclo"];
        for (int i = 0; i < 3; i++)
        {
            var step = (CycleStep)i;
            var tab = new ToggleButton
            {
                Content = names[i],
                IsChecked = step == _step,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                MinHeight = 38,
                FontSize = 12.5,
            };
            tab.Click += (_, _) =>
            {
                _step = step;
                LayoutWizard();
            };
            Grid.SetColumn(tab, i);
            tabs.Children.Add(tab);
        }

        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(tabs);
        if (_drawing is not null)
        {
            if (_drawing.Parent is Panel old)
            {
                old.Children.Remove(_drawing);
            }

            var frame = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(6), Child = null };
            frame.Bind(Border.BorderBrushProperty, this.GetResourceObservable("SubtleBorder"));
            frame.Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x15));
            var holder = new Panel();
            holder.Children.Add(_drawing);
            frame.Child = holder;
            stack.Children.Add(frame);
        }

        Control pane = _panes[_step];
        if (pane.Parent is Panel parent)
        {
            parent.Children.Remove(pane);
        }

        stack.Children.Add(pane);
        _body.Content = stack;
        _body.Offset = default;
    }

    private Control BuildPane(LatheCycle cycle, CycleStep step)
    {
        IEnumerable<CycleField> fields = step == CycleStep.Cycle ? cycle.Fields : LatheCycleTemplates.CommonFields.Where(f => f.Step == step);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10, RowSpacing = 10 };
        int index = 0;
        foreach (CycleField field in fields)
        {
            Control cell = BuildField(field);
            bool wide = field.Kind is CycleFieldKind.Flag or CycleFieldKind.NumberList;
            if (wide && index % 2 == 1)
            {
                index++;
            }

            int row = index / 2;
            while (grid.RowDefinitions.Count <= row)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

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

        if (step == CycleStep.Cycle && cycle.HasProfile)
        {
            var host = new StackPanel { Spacing = 10, Children = { grid } };
            ProfileHostReady?.Invoke(host);
            return host;
        }

        return grid;
    }

    /// <summary>Recebe o painel do passo Ciclo dos ciclos de perfil, para a tabela de pontos (S4).</summary>
    public Action<StackPanel>? ProfileHostReady { get; set; }

    private Control BuildField(CycleField field)
    {
        string label = field.Label + (field.Required ? " *" : "") + (field.Unit.Length > 0 && field.Kind != CycleFieldKind.Flag ? $" ({field.Unit})" : "");
        _values.TryGetValue(field.Key, out string? current);
        if (field.Kind == CycleFieldKind.Flag)
        {
            var box = new CheckBox { Content = field.Label, IsChecked = current == "1", MinHeight = 36 };
            box.IsCheckedChanged += (_, _) =>
            {
                _values[field.Key] = box.IsChecked == true ? "1" : "";
                UpdatePreview();
            };
            return box;
        }

        var cell = new StackPanel { Spacing = 3 };
        cell.Children.Add(new TextBlock { Text = label, FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        if (field.Kind == CycleFieldKind.Choice)
        {
            var items = new List<string> { "—" };
            items.AddRange(field.Options ?? []);
            var combo = new ComboBox { ItemsSource = items, SelectedItem = string.IsNullOrEmpty(current) ? "—" : current, HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 38 };
            combo.SelectionChanged += (_, _) =>
            {
                _values[field.Key] = combo.SelectedItem is string s && s != "—" ? s : "";
                UpdatePreview();
            };
            combo.GotFocus += (_, _) => FocusDrawing(field.Key);
            cell.Children.Add(combo);
        }
        else
        {
            var box = new TextBox
            {
                Text = current ?? "",
                MinHeight = 38,
                FontFamily = _preview.FontFamily,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            var hint = new TextBlock { FontSize = 11, Opacity = 0.65, IsVisible = field.IsMicron, TextWrapping = TextWrapping.Wrap };
            void PaintHint()
            {
                if (field.IsMicron)
                {
                    hint.Text = int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int um)
                        ? (um / 1000.0).ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',') + " mm"
                        : "em µm (920 = 0,92 mm)";
                }
            }

            PaintHint();
            box.TextChanged += (_, _) =>
            {
                _values[field.Key] = box.Text ?? "";
                PaintHint();
                UpdatePreview();
            };
            box.GotFocus += (_, _) => FocusDrawing(field.Key);
            if (field.Help.Length > 0)
            {
                ToolTip.SetTip(box, field.Help);
            }

            cell.Children.Add(box);
            cell.Children.Add(hint);
            if (field.Help.Length > 0 && !field.IsMicron)
            {
                cell.Children.Add(new TextBlock { Text = field.Help, FontSize = 11, Opacity = 0.6, TextWrapping = TextWrapping.Wrap });
            }
        }

        return cell;
    }

    private void FocusDrawing(string key)
    {
        if (_drawing is not null)
        {
            FocusChanged?.Invoke(_drawing, key);
        }
    }

    /// <summary>Refaz a prévia e o aviso a cada mudança de campo.</summary>
    public void UpdatePreview()
    {
        if (_cycle is null)
        {
            return;
        }

        CycleBuild build = LatheCycleTemplates.Build(_cycle.Code, _values, _cycle.HasProfile ? Profile : null);
        _preview.Text = build.Lines.Count == 0 ? "(preencha os campos)" : string.Join('\n', build.Lines);
        _insert.IsEnabled = build.Ok;
        if (!build.Ok)
        {
            _status.Text = "⚠ " + build.Problems[0] + (build.Problems.Count > 1 ? $" (+{build.Problems.Count - 1})" : "");
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0x99, 0x22));
        }
        else if (build.Warnings.Count > 0)
        {
            _status.Text = "Confira: " + build.Warnings[0];
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0x99, 0x22));
        }
        else
        {
            _status.Text = _cycle.IsThread ? "Pronto · rotação fixa (G97) para rosca · Fanuc 2 blocos" : "Pronto para inserir · Fanuc 2 blocos";
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50));
        }
    }

    private void Insert()
    {
        if (_cycle is null)
        {
            return;
        }

        CycleBuild build = LatheCycleTemplates.Build(_cycle.Code, _values, _cycle.HasProfile ? Profile : null);
        if (build.Ok)
        {
            InsertRequested?.Invoke(build.Lines);
        }
    }

    private static IBrush Orange => new SolidColorBrush(Color.FromRgb(0xF0, 0x88, 0x3E));

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            Closed?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }
}
