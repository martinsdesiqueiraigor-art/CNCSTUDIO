using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-AVISOS-01: o console da fresa, com a lista única do Core (<see cref="CamWarnings.List"/>): graves no alto, o que é para conferir
/// embaixo e os lembretes fechados num botão. CAM-TELA-01: começa recolhido, em uma linha; o erro grave aparece nela. O que falta para gerar fica na barra de baixo e no Validar, não aqui.
/// </summary>
public sealed partial class AvisosConsole
{
    private readonly TextBlock _state = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), IsVisible = false };
    // recolhido e com erro grave: a operação e o texto do primeiro, e à direita o que é para conferir
    private readonly TextBlock _graveTag = new() { FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = UiKit.Status("bad").Fg };
    private readonly Border _graveBox;
    private readonly TextBlock _graveText = new() { FontSize = 12, Foreground = CamColors.TextBrush, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false };
    private readonly TextBlock _checkCount = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = UiKit.Status("pending").Fg, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0), IsVisible = false };
    private static readonly IBrush GraveLineBrush = Brush.Parse("#2A1A1C"), GraveBorderBrush = Brush.Parse("#7A3030");
    private readonly Button _reminderButton = new() { FontSize = 11, Padding = new Thickness(8, 1), MinHeight = 0, CornerRadius = new CornerRadius(9), HorizontalAlignment = HorizontalAlignment.Right, IsVisible = false };

    private IReadOnlyList<CamWarning>? _list;
    private Func<CamWarning, Action?> _show3D = _ => null;
    private bool _calculating;
    private bool _remindersOpen;
    private bool _elsewhere;
    private bool _peek;
    private int? _selected;

    private Grid BuildHeader()
    {
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,*,Auto") };
        foreach ((int column, Control part) in new Control[] { _arrow, _title, _state, _graveBox, _graveText, _checkCount }.Index())
        {
            Grid.SetColumn(part, column);
            line.Children.Add(part);
        }

        _header.Content = line;
        _reminderButton.Click += (_, _) =>
        {
            _remindersOpen = !_remindersOpen;
            if (_remindersOpen)
            {
                Expand();
            }

            Render();
        };
        ToolTip.SetTip(_reminderButton, "Lembretes só explicam como a operação funciona. Clique para abrir ou fechar.");
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(_header);
        Grid.SetColumn(_reminderButton, 1);
        row.Children.Add(_reminderButton);
        return row;
    }

    private bool Expanded => _elsewhere ? _peek : _open;

    private void ToggleOpen()
    {
        if (_elsewhere)
        {
            _peek = !_peek;
        }
        else
        {
            _open = !_open;
        }
    }

    private void Expand()
    {
        if (_elsewhere)
        {
            _peek = true;
        }
        else
        {
            _open = true;
        }
    }

    /// <summary>Troca a lista. <paramref name="show3D"/>: o que "Ver no 3D" faz (null = a linha não tem). <paramref name="calculating"/>: o material ainda está sendo calculado.</summary>
    public void ShowList(IReadOnlyList<CamWarning> list, Func<CamWarning, Action?> show3D, bool calculating)
    {
        _list = list;
        _show3D = show3D;
        _calculating = calculating;
        Render();
    }

    /// <summary>Operação escolhida na árvore: as linhas dela ficam realçadas.</summary>
    public void Select(int? operation)
    {
        if (_selected != operation)
        {
            _selected = operation;
            Render();
        }
    }

    /// <summary>Com o Validar aberto a mesma lista está ao lado: aqui fica só uma linha (o clique abre assim mesmo).</summary>
    public void ShownElsewhere(bool elsewhere)
    {
        if (_elsewhere != elsewhere)
        {
            _elsewhere = elsewhere;
            _peek = false;
            Render();
        }
    }

    /// <summary>Mostra as linhas da operação (o clique na contagem da árvore): abre o console e, se ela só tem lembrete, os lembretes.</summary>
    public void Reveal(int operation)
    {
        _selected = operation;
        Expand();
        _remindersOpen |= _list is { } list && !list.Any(w => w.Level is CamWarningLevel.Grave or CamWarningLevel.Check && w.Operations.Contains(operation));
        Render();
        Control? first = _rows.Children.FirstOrDefault(c => Equals(c.Tag, true));
        Avalonia.Threading.Dispatcher.UIThread.Post(() => first?.BringIntoView());
    }

    private void RenderList()
    {
        IReadOnlyList<CamWarning> list = _list!;
        int grave = CamWarnings.Count(list, CamWarningLevel.Grave), check = CamWarnings.Count(list, CamWarningLevel.Check), reminders = CamWarnings.Count(list, CamWarningLevel.Reminder);
        check += CamWarnings.Count(list, CamWarningLevel.NotChecked);
        bool open = Expanded;
        _arrow.Text = open ? "▾" : "▸";
        _title.Text = "Avisos";
        string text = _elsewhere && !open ? "a lista está aberta no Validar, ao lado"
            : grave + check == 0 ? "nada para conferir" : CamWarnings.Summary(list.Where(w => w.Level != CamWarningLevel.Missing));
        _state.IsVisible = true;
        _state.Text = _calculating ? (grave + check == 0 ? "calculando o material…" : text + " · calculando o material…") : text;
        _state.FontWeight = grave + check == 0 || (_elsewhere && !open) ? FontWeight.Normal : FontWeight.SemiBold;
        _state.Foreground = grave + check == 0 || (_elsewhere && !open) ? CamColors.MutedBrush : UiKit.Status(grave > 0 ? "bad" : "pending").Fg;
        CamWarning? worst = open || _elsewhere ? null : list.FirstOrDefault(w => w.Level == CamWarningLevel.Grave);
        _graveBox.IsVisible = _graveText.IsVisible = worst is not null;
        _checkCount.IsVisible = worst is not null && check > 0;
        Background = worst is null ? CamColors.PanelBrush : GraveLineBrush;
        BorderBrush = worst is null ? CamColors.BorderBrush : GraveBorderBrush;
        if (worst is not null)
        {
            _state.Text = CamWarnings.Summary(list.Where(w => w.Level == CamWarningLevel.Grave)) + (_calculating ? " · calculando o material…" : "");
            _graveTag.Text = worst.Tag;
            _graveText.Text = worst.Text;
            _checkCount.Text = CamWarnings.Summary(list.Where(w => w.Level is CamWarningLevel.Check or CamWarningLevel.NotChecked));
        }

        _reminderButton.IsVisible = reminders > 0 && (!_elsewhere || open);
        _reminderButton.Content = (_remindersOpen ? "▾ " : "▸ ") + CamWarnings.ReminderCount(reminders);

        _rows.Children.Clear();
        _rows.Spacing = 0;
        foreach ((AvisoNivel level, string message) in Messages.Entries)
        {
            _rows.Children.Add(Row(level, message, oneLine: !open)); // andamento ou erro de um comando (abrir, salvar): aparece mesmo com o console fechado
        }

        if (open)
        {
            foreach (CamWarning w in list.Where(w => w.Level is CamWarningLevel.Grave or CamWarningLevel.Check or CamWarningLevel.NotChecked || (_remindersOpen && w.Level == CamWarningLevel.Reminder)))
            {
                _rows.Children.Add(ListRow(w));
            }
        }

        _scroll.MaxHeight = _remindersOpen && open ? 168 : 112;
        _scroll.IsVisible = _rows.Children.Count > 0;
        IsVisible = true;
    }

    private Border ListRow(CamWarning w)
    {
        (IBrush fg, IBrush bg) = UiKit.Status(w.Level switch { CamWarningLevel.Grave => "bad", CamWarningLevel.Check => "pending", _ => "neutral" });
        bool selected = _selected is { } op && w.Operations.Contains(op);
        var tag = new Border
        {
            Background = bg, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0), Margin = new Thickness(0, 1, 8, 1), MinWidth = 64, VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = w.Tag, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center },
        };
        var body = new TextBlock { Text = w.Text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = CamColors.TextBrush, VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        grid.Children.Add(tag);
        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        if (_show3D(w) is { } show)
        {
            var link = new Button { Content = "Ver no 3D", FontSize = 11, Padding = new Thickness(6, 0), MinHeight = 0, Margin = new Thickness(8, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            link.Click += (_, _) => show();
            Grid.SetColumn(link, 2);
            grid.Children.Add(link);
        }

        var row = new Border
        {
            Child = grid, Tag = selected, Padding = new Thickness(4, 1, 0, 1), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(3),
            BorderBrush = selected ? CamColors.SelectBrush : Brushes.Transparent, Background = selected ? CamColors.SelectBgBrush : Brushes.Transparent,
        };
        ToolTip.SetTip(row, w.Detail);
        return row;
    }

    /// <summary>Na fresa, o andamento da folha de setup só informa, e o que a leitura do arquivo achou é para conferir, não erro.</summary>
    private static AvisoNivel ClassifyMill(string line)
    {
        string[] check = ["ignorad", "não informa a unidade", "A unidade do DXF não é", "cadeia(s) aberta(s)", "Medidas convertidas"];
        return line.StartsWith("Montando ", StringComparison.Ordinal) || line.StartsWith("Folha de setup aberta", StringComparison.Ordinal) ? AvisoNivel.Info
            : check.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)) ? AvisoNivel.Conferir : MessageChannel.Classify(line);
    }
}
