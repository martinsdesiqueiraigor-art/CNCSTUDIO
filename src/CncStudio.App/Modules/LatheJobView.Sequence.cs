using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// Aba Sequência do torno (TORNO-PERFIL-02 F4): uma linha por operação com ferramenta, Vc/rpm e avanço editáveis (vazio em amarelo)
/// e o estado que o Core dá. A ordem muda com ▲ ▼; o sangramento fica por último. Cada edição entra no Desfazer.
/// </summary>
public partial class LatheJobView
{
    private readonly Button[] _centerTabs = new Button[2];

    /// <summary>0 = Perfil (desenho), 1 = Sequência (tabela).</summary>
    private int _centerTab;

    private static readonly string[] SeqColumns = ["#", "Operação", "Ferramenta (banco)", "Vc / rpm", "Avanço", "Estado"];

    private void BuildCenterTabs()
    {
        string[] names = ["Perfil", "Sequência"];
        for (int k = 0; k < names.Length; k++)
        {
            int index = k;
            var tab = new Button
            {
                Content = names[k], Padding = new Thickness(14, 5), FontSize = 12, CornerRadius = new CornerRadius(6, 6, 0, 0),
                BorderThickness = new Thickness(0, 0, 0, 2), Background = Brushes.Transparent,
            };
            tab.Click += (_, _) => SetCenterTab(index);
            _centerTabs[k] = tab;
            CenterTabs.Children.Add(tab);
        }

        SetCenterTab(0);
    }

    private void SetCenterTab(int tab)
    {
        _centerTab = tab;
        CamShell.StyleTabs(_centerTabs, tab);
        ProfileArea.IsVisible = tab == 0;
        SequenceView.IsVisible = tab == 1;
        ViewBar.IsVisible = tab == 0;
        if (tab == 1)
        {
            BuildSequence();
        }
    }

    private void BuildSequence()
    {
        if (_centerTab != 1)
        {
            return;
        }

        SequencePanel.Children.Clear();
        if (_job.Operations.Count == 0)
        {
            SequencePanel.Children.Add(Note("Nenhuma operação ainda: adicione pela faixa (Operações)."));
            return;
        }

        IReadOnlyList<LatheSequenceRow> rows = LatheJobSequence.Rows(_job, MachineSource?.Invoke()?.MaxSpindleRpm);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("66,1.1*,1.3*,72,136,1.2*") };
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int c = 0; c < SeqColumns.Length; c++)
        {
            Place(grid, new TextBlock { Text = SeqColumns[c], FontSize = 12, Foreground = Muted, Margin = new Thickness(4, 0, 4, 6) }, 0, c);
        }

        int selected = SelectedOp() ?? -1;
        for (int r = 0; r < rows.Count; r++)
        {
            LatheSequenceRow row = rows[r];
            int gridRow = r + 1;
            grid.RowDefinitions.Add(new RowDefinition(new GridLength(34)));
            var band = new Border
            {
                Background = row.Index == selected ? new SolidColorBrush(Color.Parse("#1F2A3A")) : Brushes.Transparent,
                BorderBrush = CamColors.BorderBrush, BorderThickness = new Thickness(0, 0, 0, 1),
            };
            Grid.SetColumnSpan(band, SeqColumns.Length);
            Place(grid, band, gridRow, 0);
            Place(grid, OrderCell(row, rows.Count), gridRow, 0);
            Place(grid, SeqText(row.Operation, row.State == LatheSequenceState.Off ? 0.5 : 1), gridRow, 1);
            Place(grid, SeqText(row.Tool, 1), gridRow, 2);
            Place(grid, SpeedCell(row), gridRow, 3);
            Place(grid, FeedCell(row), gridRow, 4);
            string kind = row.State switch
            {
                LatheSequenceState.Ready => "ok",
                LatheSequenceState.Incomplete => "pending",
                LatheSequenceState.Error => "bad",
                _ => "",
            };
            var state = SeqText(row.StateText, 1);
            if (kind.Length > 0)
            {
                state.Foreground = UiKit.Status(kind).Fg;
            }

            Place(grid, state, gridRow, 5);
        }

        SequencePanel.Children.Add(grid);
        SequencePanel.Children.Add(new TextBlock
        {
            Text = LatheJobSequence.Summary(rows) + " · ▲ ▼ mudam a ordem (o sangramento fica por último) · Desfazer volta a edição",
            FontSize = 12, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 0, 0),
        });
    }

    private static void Place(Grid grid, Control c, int row, int col)
    {
        Grid.SetRow(c, row);
        Grid.SetColumn(c, col);
        grid.Children.Add(c);
    }

    private static TextBlock SeqText(string text, double opacity) => new()
    {
        Text = text, FontSize = 12, Opacity = opacity, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0),
        TextTrimming = TextTrimming.CharacterEllipsis, [ToolTip.TipProperty] = text,
    };

    private Control OrderCell(LatheSequenceRow row, int count)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new TextBlock { Text = (row.IsParting ? "🔒 " : "") + (row.Index + 1), FontSize = 12, Width = 26, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) });
        foreach ((string arrow, int delta) in new[] { ("▲", -1), ("▼", 1) })
        {
            int to = row.Index + delta;
            var b = new Button { Content = arrow, FontSize = 8, Padding = new Thickness(3, 1), MinWidth = 0, IsEnabled = !row.IsParting && to >= 0 && to < count };
            Avalonia.Automation.AutomationProperties.SetName(b, (delta < 0 ? "Subir" : "Descer") + " operação " + (row.Index + 1));
            b.Click += (_, _) => MoveInSequence(row.Index, to);
            panel.Children.Add(b);
        }

        return panel;
    }

    private void MoveInSequence(int from, int to)
    {
        List<LatheOperationSpec> before = [.. _job.Operations];
        if (!_job.TryMoveOperation(from, to, out string? error))
        {
            Errors.Text = "• " + error;
            return;
        }

        // a pilha do Desfazer guarda a lista de antes da mudança
        _undo.Push(before);
        UndoButton.IsEnabled = true;
        Errors.Text = "";
        Refresh(op: to);
    }

    private Control SpeedCell(LatheSequenceRow row) =>
        SeqBox(row.Index, row.Speed, row.SpeedIsRpm ? "rpm" : "m/min", (s, v) => LatheJobSequence.WithSpeed(s, v));

    private Control FeedCell(LatheSequenceRow row)
    {
        if (row.Pitch is { } pitch)
        {
            return SeqText($"passo {LatheJobSequence.Text(pitch)} (só leitura)", 0.6);
        }

        if (!row.HasFinishFeed)
        {
            return SeqBox(row.Index, row.Feed, "mm/v", (s, v) => LatheJobSequence.WithFeed(s, v));
        }

        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        Control rough = SeqBox(row.Index, row.Feed, "desb.", (s, v) => LatheJobSequence.WithFeed(s, v));
        Control finish = SeqBox(row.Index, row.FinishFeed, "acab.", (s, v) => LatheJobSequence.WithFeed(s, v, finish: true));
        Grid.SetColumn(finish, 1);
        panel.Children.Add(rough);
        panel.Children.Add(finish);
        return panel;
    }

    /// <summary>Célula editável: vazio fica amarelo (a operação fica Incompleta); valor ≤ 0 ou texto é recusado em vermelho.</summary>
    private Control SeqBox(int index, double? value, string unit, Func<LatheOperationSpec, double?, LatheOperationSpec> apply)
    {
        var box = new TextBox
        {
            Text = LatheJobSequence.Text(value), FontSize = 12, Margin = new Thickness(2, 3), Padding = new Thickness(4, 2), MinHeight = 26, MinWidth = 0,
            Watermark = unit, VerticalContentAlignment = VerticalAlignment.Center, [ToolTip.TipProperty] = unit,
        };
        if (value is null)
        {
            box.Background = UiKit.Status("pending").Bg;
            box.BorderBrush = UiKit.Status("pending").Fg;
        }

        string start = box.Text ?? "";
        void Commit()
        {
            string text = (box.Text ?? "").Trim();
            if (text == start.Trim() || index >= _job.Operations.Count)
            {
                return;
            }

            double? v = text.Length == 0 ? null : ParseNum(text);
            if (v is { } n && !(n > 0))
            {
                box.BorderBrush = UiKit.Status("bad").Fg;
                Errors.Text = "• Valor inválido: digite um número maior que zero (ou apague para deixar vazio).";
                return;
            }

            Snap();
            _job.Operations[index] = apply(_job.Operations[index], v);
            Errors.Text = "";
            Refresh(keep: true);
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
                e.Handled = true;
            }
        };
        return box;
    }
}
