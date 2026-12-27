using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-ARVORE-01: peças da árvore de operações, sem nada próprio da fresa (o torno usa as mesmas). Aqui só o desenho: quem decide o que
/// mostrar e o que cada clique faz é a tela.
/// </summary>
public static class CamTree
{
    /// <summary>Botão só com ícone; o nome vai na dica e para o leitor de tela.</summary>
    public static Button IconButton(string icon, string tip, Action click, string color = CamColors.Muted)
    {
        var b = new Button
        {
            Padding = new Thickness(5), MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        SetIcon(b, icon, tip, color);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Põe o ícone e a dica num botão que já existe na tela.</summary>
    public static void SetIcon(Button b, string icon, string tip, string color = CamColors.Muted)
    {
        b.Content = UiKit.Icon(icon, color, 15);
        ToolTip.SetTip(b, tip);
        ToolTip.SetShowOnDisabled(b, true);
        AutomationProperties.SetName(b, tip);
    }

    /// <summary>Etiqueta "Máquina: nome" do alto da árvore; com pendência, a borda fica âmbar e a dica diz o motivo.</summary>
    public static Border Pill(string icon, string label, string value, string? pending = null, string? tip = null)
    {
        var text = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Foreground = CamColors.TextBrush };
        text.Inlines = [new Avalonia.Controls.Documents.Run(label + " ") { Foreground = CamColors.MutedBrush }, new Avalonia.Controls.Documents.Run(value) { FontWeight = FontWeight.SemiBold }];
        var row = new DockPanel();
        Control mark = UiKit.Icon(icon, pending is null ? CamColors.Muted : CamColors.Pending, 13);
        mark.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        row.Children.Add(text);
        var pill = new Border
        {
            Child = row, Background = CamColors.InputBrush, BorderBrush = pending is null ? CamColors.BorderStrongBrush : CamColors.PendingBrush,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3),
        };
        ToolTip.SetTip(pill, $"{label} {value}" + (pending is null ? "" : "\n" + pending) + (tip is null ? "" : "\n" + tip));
        return pill;
    }

    /// <summary>Linha de informação de uma altura só: ícone, rótulo apagado, valor e, quando falta algo, "!" com o motivo na dica.</summary>
    public static DockPanel InfoRow(string icon, string label, string value, string? pending = null, string? tip = null)
    {
        var row = new DockPanel { HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, MinHeight = 22 };
        Control mark = pending is null ? UiKit.Icon(icon, CamColors.Muted, 14) : CamShell.Badge("!", "pending");
        mark.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        var text = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        text.Inlines = [new Avalonia.Controls.Documents.Run(label) { Foreground = value.Length > 0 ? CamColors.MutedBrush : CamColors.TextBrush }];
        if (value.Length > 0)
        {
            text.Inlines.Add(new Avalonia.Controls.Documents.Run(" " + value) { Foreground = CamColors.TextBrush });
        }

        row.Children.Add(text);
        ToolTip.SetTip(row, $"{label} {value}".Trim() + (pending is null ? "" : "\n" + pending) + (tip is null ? "" : "\n" + tip));
        return row;
    }

    /// <summary>Título de grupo da peça: nome e quantos há dentro.</summary>
    public static StackPanel CountRow(string text, int count) => new()
    {
        Orientation = Orientation.Horizontal, Spacing = 7, MinHeight = 22, Background = Brushes.Transparent,
        Children =
        {
            new TextBlock { Text = text, FontSize = 12, Foreground = CamColors.TextBrush, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture), FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    /// <summary>Tempo curto da árvore: "48m 57s", "11 s"; sem estimativa, "–".</summary>
    public static string ShortTime(TimeSpan? t) => t is not { } v ? "–"
        : v.TotalSeconds < 60 ? $"{Math.Max(v > TimeSpan.Zero ? 1 : 0, (int)Math.Round(v.TotalSeconds))} s"
        : v.TotalHours < 1 ? $"{(int)v.TotalMinutes}m {v.Seconds:00}s" : $"{(int)v.TotalHours}h {v.Minutes:00}m";
}

/// <summary>CAM-GEOM-01: linha de uma face ou aresta da peça: quadradinho da cor (laranja = escolhida, branco = mouse), nome e Z à direita.</summary>
public sealed class CamGeoRow : DockPanel
{
    private readonly TextBlock _op = new() { FontSize = 10.5, Foreground = CamColors.TextBrush };
    private readonly Border _used;
    private readonly Border _swatch = new() { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };

    public CamGeoRow(string name, string z)
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Background = Brushes.Transparent;
        MinHeight = 22;
        var height = new TextBlock { Text = z, FontSize = 11, Foreground = CamColors.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
        _used = new Border
        {
            Child = _op, IsVisible = false, BorderBrush = CamColors.SelectBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 0), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        SetDock(height, Dock.Right);
        SetDock(_used, Dock.Right);
        SetDock(_swatch, Dock.Left);
        Children.Add(height);
        Children.Add(_used);
        Children.Add(_swatch);
        Children.Add(new TextBlock { Text = name, FontSize = 12, Foreground = CamColors.TextBrush, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        Show(false, false, null);
    }

    /// <param name="usedBy">Número da operação escolhida que usa esta geometria (null = não usa).</param>
    public void Show(bool chosen, bool hovered, int? usedBy)
    {
        _swatch.Background = hovered ? CamColors.HoverBrush : chosen ? CamColors.ChosenBrush : usedBy is not null ? CamColors.SelectBrush : CamColors.IdleBrush;
        _used.IsVisible = usedBy is not null;
        _op.Text = "op. " + usedBy?.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>No torno a etiqueta diz todas as operações que usam a geometria; <paramref name="notTurned"/> = fora do giro (violeta).</summary>
    public void Show(bool chosen, bool hovered, bool used, IReadOnlyList<int> operations, bool notTurned)
    {
        Show(chosen, hovered, used ? operations[0] : null);
        if (notTurned && !chosen && !hovered)
        {
            _swatch.Background = CamColors.NotTurnedBrush;
        }

        _used.IsVisible = operations.Count > 0;
        _op.Text = "op. " + string.Join(", ", operations);
    }
}
