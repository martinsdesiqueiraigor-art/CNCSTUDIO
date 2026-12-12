using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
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
    private readonly ScrollViewer _body = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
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
    private Border? _frame;
    private bool _low;
    private string? _note;
    private CycleOffer? _offer;
    private string? _readNote;
    private readonly List<(TextBox X, TextBox Z)> _rows = [];
    private StackPanel? _rowsPanel;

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
            _previewBox.MaxHeight = e.NewSize.Height < 560 ? 44 : e.NewSize.Height < 700 ? 96 : 150; // PC 1280×720: sobra lugar para os campos
            // Teclado aberto: o desenho sai para o campo em foco ficar à vista
            _low = e.NewSize.Height < 560;
            if (_frame is not null)
            {
                _frame.IsVisible = !_low;
            }

            KeepFocusedVisible();
        };
    }

    public event EventHandler? Closed;

    /// <summary>Linhas para inserir no programa (o bloco completo).</summary>
    public event Action<IReadOnlyList<string>>? InsertRequested;

    /// <summary>Faz o desenho de cada ciclo (S3); o campo em foco vai em <c>focus</c>.</summary>
    public Func<LatheCycle, Control>? DrawingFactory { get; set; }

    /// <summary>Avisa o desenho do campo em foco (S3).</summary>
    public Action<Control, string>? FocusChanged { get; set; }

    /// <summary>Atualizar (true) troca as linhas lidas do programa; Inserir (false) põe depois do cursor.</summary>
    public bool UpdateMode { get; private set; }

    /// <summary>Ao atualizar, reescrever também o perfil (ele está logo depois do ciclo).</summary>
    public bool WriteProfile { get; private set; } = true;

    /// <summary>Pede ao editor os valores do ciclo para um novo (último uso e N livre).</summary>
    public Func<LatheCycle, (IReadOnlyDictionary<string, string> Values, IReadOnlyList<(double X, double Z)> Profile)>? NewValues { get; set; }

    /// <summary>
    /// Abre na lista. note: aviso no topo (ex.: o programa parece de fresa).
    /// offer: o ciclo da linha do cursor, para "Ler do programa".
    /// </summary>
    public void Open(string? note, CycleOffer? offer)
    {
        _note = note;
        _offer = offer;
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
        if (_offer is { } offer && LatheCycleTemplates.Find(offer.Read.Code) is { } found)
        {
            var read = new Button
            {
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = $"Ler do programa: {found.Code} da linha {offer.Line}", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Orange },
                        new TextBlock { Text = "Abre o ciclo do cursor para mudar e atualizar no programa.", FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap },
                    },
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(12, 10),
                CornerRadius = new CornerRadius(12),
                BorderBrush = Orange,
                BorderThickness = new Thickness(1),
            };
            read.Classes.Add("bar");
            read.Click += (_, _) => ShowWizard(found, offer.Read.Values, offer.Read.Profile, update: true, offer.Read.WriteProfile, offer.Read.Note);
            list.Children.Add(read);
        }
        else
        {
            list.Children.Add(new TextBlock { Text = "Para mudar um ciclo que já está no programa, ponha o cursor na linha dele e abra de novo.", FontSize = 11.5, Opacity = 0.6, TextWrapping = TextWrapping.Wrap });
        }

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
            card.Click += (_, _) =>
            {
                var start = NewValues?.Invoke(chosen);
                ShowWizard(chosen, start?.Values, start?.Profile);
            };
            list.Children.Add(card);
        }

        _body.Content = Padded(list);
        _body.Offset = default;
    }

    // ───────────── Assistente ─────────────

    /// <summary>Abre o assistente do ciclo com valores já preenchidos (último uso ou linha do programa).</summary>
    public void ShowWizard(LatheCycle cycle, IReadOnlyDictionary<string, string>? values = null, IReadOnlyList<(double X, double Z)>? profile = null,
        bool update = false, bool writeProfile = true, string? note = null)
    {
        _cycle = cycle;
        UpdateMode = update;
        WriteProfile = !update || writeProfile;
        _readNote = string.IsNullOrEmpty(note) ? null : note;
        _insert.Content = update ? "Atualizar no programa" : "Inserir no programa";
        Profile.Clear();
        if (profile is not null)
        {
            Profile.AddRange(profile);
        }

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

    private string? _profileProblem;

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

            var frame = _frame = new Border { IsVisible = !_low, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(6), Child = null };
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
        _body.Content = Padded(stack);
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
            return new StackPanel { Spacing = 10, Children = { grid, BuildProfileTable(cycle) } };
        }

        if (step == CycleStep.Header && _readNote is { } note)
        {
            return new StackPanel { Spacing = 10, Children = { new TextBlock { Text = note, FontSize = 12, Foreground = Orange, TextWrapping = TextWrapping.Wrap }, grid } };
        }

        return grid;
    }

    // ───────────── Tabela do perfil (S4) ─────────────

    private Control BuildProfileTable(LatheCycle cycle)
    {
        var box = new StackPanel { Spacing = 6 };
        box.Children.Add(new TextBlock { Text = "Perfil de acabamento", FontSize = 13.5, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0) });
        if (!WriteProfile)
        {
            box.Children.Add(new TextBlock { Text = "O perfil fica como está no programa: ao atualizar, só as linhas do ciclo mudam.", FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
            return box;
        }

        string first = cycle.Code == "G72" ? "1º ponto: entra em Z (G00) e depois X." : "1º ponto: entra em X (G00) e depois Z.";
        box.Children.Add(new TextBlock { Text = $"Só retas, do começo ao fim do acabamento (tipo I). {first} O N inicial vai no 1º e o final no último.", FontSize = 11.5, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*,*,40"), ColumnSpacing = 8 };
        head.Children.Add(new TextBlock { Text = "X (mm Ø)", FontSize = 12, Opacity = 0.75, [Grid.ColumnProperty] = 1 });
        head.Children.Add(new TextBlock { Text = "Z (mm)", FontSize = 12, Opacity = 0.75, [Grid.ColumnProperty] = 2 });
        box.Children.Add(head);
        _rowsPanel = new StackPanel { Spacing = 6 };
        _rows.Clear();
        foreach (var (x, z) in Profile)
        {
            AddRow(LatheCycleTemplates.Num(x).TrimEnd('.'), LatheCycleTemplates.Num(z).TrimEnd('.'));
        }

        if (_rows.Count == 0)
        {
            AddRow("", "");
            AddRow("", "");
        }

        box.Children.Add(_rowsPanel);
        var add = new Button { Content = "+ ponto", MinHeight = 38, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 4) };
        add.Classes.Add("bar");
        add.Click += (_, _) =>
        {
            AddRow("", "");
            ReadRows();
            NativeInput.Focus(_rows[^1].X, () => $"Ponto {_rows.Count} · X (mm Ø)", number: true);
        };
        box.Children.Add(add);
        ReadRows();
        return box;
    }

    private void AddRow(string x, string z)
    {
        if (_rowsPanel is null)
        {
            return;
        }

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*,*,40"), ColumnSpacing = 8 };
        var number = new TextBlock { FontSize = 12, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };
        TextBox Cell(string text, int column)
        {
            var cell = new TextBox { Text = text, MinHeight = 38, FontFamily = _preview.FontFamily, VerticalContentAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = column };
            cell.TextChanged += (_, _) =>
            {
                ReadRows();
                UpdatePreview();
            };
            cell.GotFocus += (_, _) => FocusDrawing("profile");
            NativeInput.Attach(cell, () => $"Ponto {_rowsPanel!.Children.IndexOf(row) + 1} · {(column == 1 ? "X (mm Ø)" : "Z (mm)")}", number: true, onTap: () => FocusDrawing("profile"));
            row.Children.Add(cell);
            return cell;
        }

        row.Children.Add(number);
        TextBox bx = Cell(x, 1);
        TextBox bz = Cell(z, 2);
        var remove = new Button { Content = new PathIcon { Width = 10, Height = 10, Data = Geometry.Parse("M6,4 L12,10 L18,4 L20,6 L14,12 L20,18 L18,20 L12,14 L6,20 L4,18 L10,12 L4,6 Z") }, MinWidth = 38, MinHeight = 38, HorizontalContentAlignment = HorizontalAlignment.Center, [Grid.ColumnProperty] = 3 };
        remove.Classes.Add("bar");
        ToolTip.SetTip(remove, "Tirar o ponto");
        var entry = (bx, bz);
        remove.Click += (_, _) =>
        {
            _rows.Remove(entry);
            _rowsPanel.Children.Remove(row);
            ReadRows();
            UpdatePreview();
        };
        row.Children.Add(remove);
        _rows.Add(entry);
        _rowsPanel.Children.Add(row);
    }

    /// <summary>Lê a tabela: linhas completas viram pontos; meia linha ou texto vira problema (nada suposto).</summary>
    private void ReadRows()
    {
        Profile.Clear();
        _profileProblem = null;
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rowsPanel?.Children[i] is Grid g && g.Children[0] is TextBlock n)
            {
                n.Text = (i + 1).ToString(CultureInfo.InvariantCulture);
            }

            string x = (_rows[i].X.Text ?? "").Trim().Replace(',', '.');
            string z = (_rows[i].Z.Text ?? "").Trim().Replace(',', '.');
            if (x.Length == 0 && z.Length == 0)
            {
                continue;
            }

            if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out double vx)
                && double.TryParse(z, NumberStyles.Float, CultureInfo.InvariantCulture, out double vz))
            {
                Profile.Add((vx, vz));
            }
            else
            {
                _profileProblem ??= $"Perfil: ponto {i + 1} precisa de X e Z.";
            }
        }
    }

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
            NativeInput.Attach(box, () => label, number: field.Kind != CycleFieldKind.Text, hint: field.IsMicron ? "Em µm, sem ponto (920 = 0,92 mm)." : field.Help, onTap: () => FocusDrawing(field.Key));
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

    /// <summary>Depois do teclado abrir (a tela encolhe), rola até o campo em foco.</summary>
    private void KeepFocusedVisible() =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control focused && focused.FindAncestorOfType<CyclePanel>() == this)
            {
                focused.BringIntoView();
            }
        }, Avalonia.Threading.DispatcherPriority.Background);

    private void FocusDrawing(string key)
    {
        KeepFocusedVisible();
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

        CycleBuild build = Build();
        var problems = build.Problems.ToList();
        if (_cycle.HasProfile && WriteProfile && _profileProblem is { } pp)
        {
            problems.Insert(0, pp);
        }

        _preview.Text = build.Lines.Count == 0 ? "(preencha os campos)" : string.Join('\n', build.Lines);
        _insert.IsEnabled = problems.Count == 0;
        if (problems.Count > 0)
        {
            _status.Text = "⚠ " + problems[0] + (problems.Count > 1 ? $" (+{problems.Count - 1})" : "");
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0x99, 0x22));
        }
        else if (build.Warnings.Count > 0)
        {
            _status.Text = "Confira: " + build.Warnings[0];
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0x99, 0x22));
        }
        else
        {
            string ready = UpdateMode ? "Pronto para atualizar" : "Pronto para inserir";
            _status.Text = _cycle.IsThread ? $"{ready} · rotação fixa (G97) para rosca · Fanuc 2 blocos" : $"{ready} · Fanuc 2 blocos";
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50));
        }
    }

    private void Insert()
    {
        if (_cycle is null)
        {
            return;
        }

        CycleBuild build = Build();
        if (build.Ok && (!_cycle.HasProfile || !WriteProfile || _profileProblem is null))
        {
            InsertRequested?.Invoke(build.Lines);
        }
    }

    /// <summary>Margem dentro da rolagem: o Padding do ScrollViewer não estreita o conteúdo e a coluna da direita saía da tela.</summary>
    private static Border Padded(Control content) => new() { Padding = new Thickness(14, 10, 14, 12), Child = content };

    private CycleBuild Build() =>
        LatheCycleTemplates.Build(_cycle!.Code, _values, _cycle.HasProfile ? Profile : null, WriteProfile);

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

/// <summary>Ciclo da linha do cursor (Line base 1) oferecido na lista para "Ler do programa".</summary>
public sealed record CycleOffer(CycleRead Read, int Line);
