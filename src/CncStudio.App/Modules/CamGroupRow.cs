using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-ARVORE-01: título do grupo na árvore (fresa e torno): caixa de três estados, pasta, nome (duplo clique ou F2 troca), quantidade,
/// olho do grupo e tempo somado. O grupo só organiza: não muda a ordem do programa.
/// </summary>
public sealed class CamGroupRow : Grid
{
    private readonly TextBlock _name = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _time = new() { FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly Action<string> _rename;
    private readonly string _title;
    private TextBox? _box;

    /// <param name="enabled">true = todas no programa, false = nenhuma, null = parte delas.</param>
    /// <param name="visible">Todas as trajetórias do grupo acesas pelo olho.</param>
    public CamGroupRow(string title, int count, bool? enabled, bool visible, Action<bool> toggle, Action toggleEye, Action<string> rename)
    {
        _title = title;
        _rename = rename;
        ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto");
        Background = Brushes.Transparent;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        MinHeight = 28;

        var check = new CheckBox { IsThreeState = false, IsChecked = enabled, IsEnabled = count > 0, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        string text = enabled == true ? "Todas no programa. Desmarque para tirar o grupo." : enabled is null ? "Só parte do grupo está no programa. Marque para incluir todas." : "Fora do programa. Marque para incluir o grupo.";
        ToolTip.SetTip(check, text);
        Avalonia.Automation.AutomationProperties.SetName(check, text);
        check.Click += (_, _) => toggle(enabled != true);
        Add(check, 0);

        Control folder = UiKit.Icon("pasta", CamColors.Accent, 15);
        folder.Margin = new Thickness(6, 0);
        Add(folder, 1);

        _name.Text = title;
        ToolTip.SetTip(_name, title + "\nDuplo clique ou F2 troca o nome.");
        var number = new TextBlock { Text = $"({count})", FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
        // o nome encolhe antes da quantidade
        var fit = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        SetColumn(number, 1);
        fit.Children.Add(_name);
        fit.Children.Add(number);
        Add(fit, 2);
        _name.MaxWidth = 150;
        _name.DoubleTapped += (_, e) =>
        {
            e.Handled = true; // sem isto o duplo clique também recolhe o grupo
            BeginRename();
        };

        Button eye = CamTree.IconButton(visible ? "olho" : "olho-fechado", visible ? "Trajetórias do grupo sempre visíveis. Clique para esconder." : "Manter visíveis as trajetórias do grupo (não muda o programa).",
            toggleEye, visible ? CamColors.Accent : CamColors.Faint);
        eye.Padding = new Thickness(3);
        eye.IsEnabled = count > 0;
        Add(eye, 3);

        var pill = new Border
        {
            Child = _time, Background = CamColors.InputBrush, BorderBrush = CamColors.BorderStrongBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1), Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(pill, "Tempo estimado das operações do grupo que estão no programa.");
        Add(pill, 4);
    }

    public void SetTime(string text) => _time.Text = text;

    /// <summary>Troca o nome no lugar: Enter ou sair do campo grava, Esc desiste.</summary>
    public void BeginRename()
    {
        if (_box is not null || _name.Parent is not Grid place)
        {
            return;
        }

        var box = new TextBox { Text = _title, FontSize = 12, MinHeight = 22, Padding = new Thickness(4, 1), MinWidth = 120, MaxWidth = 170 };
        _box = box;
        _name.IsVisible = false;
        place.Children.Add(box);
        bool done = false;
        void End(bool save)
        {
            if (done)
            {
                return;
            }

            done = true;
            string text = box.Text ?? "";
            place.Children.Remove(box);
            _box = null;
            _name.IsVisible = true;
            if (save)
            {
                _rename(text);
            }
        }

        box.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Escape)
            {
                e.Handled = true;
                End(e.Key == Key.Enter);
            }
        };
        box.LostFocus += (_, _) => End(true);
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            box.Focus();
            box.SelectAll();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void Add(Control c, int column)
    {
        SetColumn(c, column);
        Children.Add(c);
    }
}
