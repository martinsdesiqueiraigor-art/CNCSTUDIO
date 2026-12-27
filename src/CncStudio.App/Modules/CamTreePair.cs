using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-TELA-01: as duas partes da árvore (peça e fixação em cima, operações embaixo) com uma escolha só, como se fossem uma árvore.
/// Escolher numa parte desmarca a outra, e <see cref="Changed"/> avisa uma vez por mudança.
/// </summary>
public sealed class CamTreePair
{
    private readonly TreeView _upper, _lower;
    private bool _syncing;

    public CamTreePair(TreeView upper, TreeView lower)
    {
        _upper = upper;
        _lower = lower;
        upper.SelectionChanged += (_, _) => Follow(upper, lower);
        lower.SelectionChanged += (_, _) => Follow(lower, upper);
    }

    public event Action? Changed;

    /// <summary>Linha escolhida, de qualquer das partes.</summary>
    public TreeViewItem? SelectedItem
    {
        get => (_lower.SelectedItem ?? _upper.SelectedItem) as TreeViewItem;
        set
        {
            TreeViewItem? before = SelectedItem;
            TreeView? home = value is null ? null : All(_lower).Contains(value) ? _lower : _upper;
            _syncing = true;
            try
            {
                _lower.SelectedItem = home == _lower ? value : null;
                _upper.SelectedItem = home == _upper ? value : null;
            }
            finally
            {
                _syncing = false;
            }

            if (!ReferenceEquals(before, SelectedItem))
            {
                Changed?.Invoke();
            }
        }
    }

    /// <summary>Todas as linhas das duas partes, de cima para baixo.</summary>
    public IEnumerable<TreeViewItem> Items => All(_upper).Concat(All(_lower));

    public static IEnumerable<TreeViewItem> All(ItemsControl parent) => parent.Items.OfType<TreeViewItem>().SelectMany(x => All(x).Prepend(x));

    private void Follow(TreeView changed, TreeView other)
    {
        if (_syncing)
        {
            return;
        }

        if (changed.SelectedItem is not null && other.SelectedItem is not null)
        {
            _syncing = true;
            other.SelectedItem = null;
            _syncing = false;
        }

        Changed?.Invoke();
    }
}

/// <summary>Título de uma parte da árvore: nome, resumo apagado e botões de ícone à direita. Com <paramref name="folds"/>, o clique recolhe a parte.</summary>
public sealed class CamTreeHeader : Border
{
    private readonly TextBlock _arrow = new() { FontSize = 11, Width = 12, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _text = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _mark = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = 1 };
    private readonly Button _button;
    private readonly string _title;

    public CamTreeHeader(string title, bool folds)
    {
        _title = title;
        Background = CamColors.CardBrush;
        BorderBrush = CamColors.BorderBrush;
        BorderThickness = new Thickness(0, 1);
        Height = 26;
        Padding = new Thickness(8, 0, 6, 0);
        var row = new DockPanel();
        DockPanel.SetDock(_arrow, Dock.Left);
        DockPanel.SetDock(_mark, Dock.Right);
        _arrow.IsVisible = folds;
        row.Children.Add(_arrow);
        row.Children.Add(_mark);
        row.Children.Add(_text);
        _button = new Button
        {
            Content = row, Padding = new Thickness(0), MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center, IsHitTestVisible = folds, Focusable = folds,
        };
        if (folds)
        {
            _button.Click += (_, _) => Folded?.Invoke();
            _button.Cursor = new Cursor(StandardCursorType.Hand);
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 4 };
        grid.Children.Add(_button);
        Grid.SetColumn(_actions, 1);
        grid.Children.Add(_actions);
        Child = grid;
        Show("", true, null);
    }

    /// <summary>Clique no título.</summary>
    public event Action? Folded;

    public void AddAction(string icon, string tip, Action click) => _actions.Children.Add(CamTree.IconButton(icon, tip, click));

    /// <param name="summary">Texto apagado depois do nome.</param>
    /// <param name="open">Parte aberta; fechada, os botões de recolher e expandir somem.</param>
    /// <param name="pending">Com a parte fechada, o que falta nela ("!" com o motivo na dica).</param>
    public void Show(string summary, bool open, string? pending)
    {
        _arrow.Text = open ? "▾" : "▸";
        _text.Inlines = [new Run(_title) { FontWeight = FontWeight.SemiBold, Foreground = CamColors.TextBrush }, new Run("  " + summary) { Foreground = CamColors.MutedBrush }];
        _mark.Children.Clear();
        if (pending is not null)
        {
            _mark.Children.Add(CamShell.Badge("!", "pending"));
        }

        _actions.IsVisible = open;
        ToolTip.SetTip(_button, $"{_title}: {summary}\n" + (pending is null ? "" : pending + "\n") + (open ? "Clique para recolher esta parte" : "Clique para abrir esta parte"));
        AutomationProperties.SetName(_button, _title);
    }
}

/// <summary>
/// CAM-TELA-01: divisória entre as duas partes da árvore. A parte de cima fica com uma fração da altura (arrastar muda; duplo clique volta ao
/// padrão) ou recolhida; as duas escolhas ficam nas preferências do app, nunca no trabalho.
/// </summary>
public sealed class CamTreeSplit
{
    /// <summary>Parte de cima no começo: sobram seis operações à vista embaixo em 1280×720.</summary>
    private const double DefaultShare = 0.35;

    private const double UpperMin = 52, LowerMin = 130, SplitterHeight = 7;

    private readonly Grid _grid;
    private readonly GridSplitter _splitter;
    private double _share = DefaultShare;

    /// <summary>Grade com 4 linhas: título de cima, árvore de cima, divisória, parte de baixo.</summary>
    public CamTreeSplit(Grid grid, GridSplitter splitter)
    {
        _grid = grid;
        _splitter = splitter;
        splitter.DragCompleted += (_, _) =>
        {
            double upper = grid.RowDefinitions[1].ActualHeight, lower = grid.RowDefinitions[3].ActualHeight;
            if (upper + lower > 0)
            {
                _share = Clamp(upper / (upper + lower));
                Save?.Invoke(_share, IsOpen);
            }

            Apply();
        };
        splitter.DoubleTapped += (_, _) =>
        {
            _share = DefaultShare;
            Save?.Invoke(0, IsOpen);
            Apply();
        };
        Apply();
    }

    /// <summary>Parte de cima aberta.</summary>
    public bool IsOpen { get; private set; } = true;

    /// <summary>Guarda a fração (0 = padrão) e se a parte de cima está aberta.</summary>
    public Action<double, bool>? Save { get; set; }

    public void Set(double share, bool open)
    {
        _share = share > 0 ? Clamp(share) : DefaultShare;
        IsOpen = open;
        Apply();
    }

    public void SetOpen(bool open)
    {
        if (IsOpen != open)
        {
            IsOpen = open;
            Save?.Invoke(_share == DefaultShare ? 0 : _share, open);
            Apply();
        }
    }

    private static double Clamp(double share) => double.IsFinite(share) ? Math.Clamp(share, 0.1, 0.85) : DefaultShare;

    private void Apply()
    {
        RowDefinitions rows = _grid.RowDefinitions;
        rows[1].MinHeight = IsOpen ? UpperMin : 0;
        rows[1].Height = IsOpen ? new GridLength(_share, GridUnitType.Star) : new GridLength(0);
        rows[2].Height = new GridLength(IsOpen ? SplitterHeight : 0);
        rows[3].MinHeight = LowerMin;
        rows[3].Height = new GridLength(1 - _share, GridUnitType.Star);
        _splitter.IsVisible = IsOpen;
    }
}
