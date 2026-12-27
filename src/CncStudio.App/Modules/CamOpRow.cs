using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>Aviso de uma operação na árvore: "bad" (erro) ou "pending" (aviso ou campo que falta) e o texto.</summary>
public sealed record CamOpNote(string Kind, string Text);

/// <summary>
/// CAM-ARVORE-01: linha da operação na árvore (fresa e torno): alça de arrastar, caixa (no programa ou fora), olho (só mostra ou esconde a
/// trajetória), ícone na cor da operação, nome e, na segunda linha, ferramenta e tempo; o selo à direita diz se há aviso.
/// </summary>
public sealed class CamOpRow : Grid
{
    private readonly TextBlock _name;
    private readonly ContentControl _state = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 4, 0) };
    private readonly TextBlock _time = new() { FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

    public CamOpRow(string title, string tool, string icon, uint color, bool enabled, Button eye, Action<bool> toggle, string tip)
    {
        ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,*,Auto");
        RowDefinitions = new RowDefinitions("Auto,Auto");
        Background = Brushes.Transparent; // a linha toda recebe o clique e o soltar
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Margin = new Thickness(0, 2);
        Handle = new Border
        {
            Background = Brushes.Transparent, Padding = new Thickness(0, 4, 5, 4), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.SizeAll),
            Child = UiKit.Icon("alca", CamColors.Faint, 13),
        };
        ToolTip.SetTip(Handle, "Arraste para mudar a ordem no programa ou o grupo.");
        Tall(Handle, 0);
        Tall(CamShell.ProgramCheck(enabled, toggle), 1);
        eye.Margin = new Thickness(3, 0);
        Tall(eye, 2);

        var badge = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(0xFF000000 | color), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0), Child = UiKit.Icon(icon, CamColors.Chrome, 14),
        };
        ToolTip.SetTip(badge, "Cor da operação: a mesma da região pintada no 3D.");
        Tall(badge, 3);

        var name = new TextBlock { Text = title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        _name = name;
        SetTip(tip);
        SetColumn(name, 4);
        Children.Add(name);

        var second = new DockPanel { Margin = new Thickness(0, 1, 0, 0) };
        DockPanel.SetDock(_time, Dock.Right);
        _time.Margin = new Thickness(6, 0, 0, 0);
        second.Children.Add(_time);
        second.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left, Background = CamColors.InputBrush, BorderBrush = CamColors.BorderStrongBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0),
            Child = new TextBlock { Text = tool, FontSize = 10.5, Foreground = CamColors.TextBrush, TextTrimming = TextTrimming.CharacterEllipsis },
        });
        SetColumn(second, 4);
        SetRow(second, 1);
        Children.Add(second);
        Tall(_state, 5);
        Opacity = enabled ? 1 : 0.5;
    }

    /// <summary>Alça: por ela se arrasta a linha.</summary>
    public Border Handle { get; }

    /// <summary>Dica do nome: o título inteiro e o estado.</summary>
    public void SetTip(string tip) => ToolTip.SetTip(_name, tip);

    /// <summary>Tempo à direita da segunda linha.</summary>
    public void SetTime(string text, string? tip = null)
    {
        _timeShown = (text, tip);
        ShowTime();
    }

    /// <summary>CAM-OK-01: mudança no painel à espera do OK: "sem aplicar" no lugar do tempo.</summary>
    public void SetUnapplied(bool on)
    {
        _unapplied = on;
        ShowTime();
    }

    private (string Text, string? Tip) _timeShown = ("", null);
    private bool _unapplied;

    private void ShowTime()
    {
        _time.Text = _unapplied ? "sem aplicar" : _timeShown.Text;
        _time.Foreground = _unapplied ? CamColors.PendingBrush : CamColors.MutedBrush;
        _time.FontWeight = _unapplied ? FontWeight.SemiBold : FontWeight.Normal;
        ToolTip.SetTip(_time, _unapplied ? "Mudanças no painel à espera do OK. O programa e o 3D são os de antes." : _timeShown.Tip);
    }

    /// <summary>Selo: ✓ sem aviso, "!" com aviso (a dica lista), "–" fora do programa.</summary>
    public void SetState(bool enabled, IReadOnlyList<CamOpNote> notes)
    {
        string kind = !enabled ? "neutral" : notes.Any(n => n.Kind == "bad") ? "bad" : notes.Count > 0 ? "pending" : "ok";
        _state.Content = CamShell.Badge(!enabled ? "–" : notes.Count > 0 ? "!" : "✓", kind);
        ToolTip.SetTip(_state, !enabled ? "Fora do programa" : notes.Count == 0 ? "Pronta" : string.Join("\n", notes.Select(n => n.Text)));
    }

    /// <summary>Avisos escritos dentro da operação escolhida.</summary>
    public static void FillNotes(StackPanel panel, IReadOnlyList<CamOpNote> notes)
    {
        panel.Children.Clear();
        foreach (CamOpNote n in notes)
        {
            panel.Children.Add(new TextBlock { Text = n.Text, FontSize = 11.5, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = UiKit.Status(n.Kind).Fg });
        }
    }

    private void Tall(Control c, int column)
    {
        SetColumn(c, column);
        SetRowSpan(c, 2);
        Children.Add(c);
    }
}
