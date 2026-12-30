using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>CAM-ASSIST-01: as três cores das regiões e a legenda delas, num controle próprio para qualquer vista da peça usar.</summary>
public sealed class RegionLegend : Border
{
    public const uint Here = CamColors.Chosen, Done = 0x3DBE6A, Elsewhere = 0xFFE040;

    public static readonly IBrush DoneBrush = Fill(Done), ElsewhereBrush = Fill(Elsewhere);

    public RegionLegend()
    {
        Background = Brush.Parse("#cc131922");
        BorderBrush = Brush.Parse(CamColors.BorderStrong);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(9, 5);
        IsHitTestVisible = false;
        var keys = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        foreach ((string text, uint color) in new[] { ("Nesta fixação", Here), ("Já usinado", Done), ("Outra fixação", Elsewhere) })
        {
            keys.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = Fill(color), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = text, FontSize = 11.5, Foreground = CamColors.TextBrush, VerticalAlignment = VerticalAlignment.Center },
                },
            });
        }

        Child = keys;
    }

    private static IBrush Fill(uint rgb) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(0xFF000000 | rgb);
}
