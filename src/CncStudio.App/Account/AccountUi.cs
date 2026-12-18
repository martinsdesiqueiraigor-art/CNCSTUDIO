using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CncStudio.App.Account;

/// <summary>Peças de tela comuns às janelas da conta (cores da imagem aprovada: laranja = ação, amarelo = pendência, verde = ok, vermelho = bloqueio).</summary>
internal static class AccountUi
{
    public static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#8B98A8"));
    public static readonly Color OkColor = Color.Parse("#9FE0B1");
    public static readonly Color WarnColor = Color.Parse("#FFD58A");
    public static readonly Color BadColor = Color.Parse("#FFB4A8");
    public static readonly Color InfoColor = Color.Parse("#9CC3FF");
    public const string BrandColor = "#E36BF0";

    public static Window Dialog(string title, double width = 460) => new()
    {
        Title = title,
        Width = width,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        ShowInTaskbar = false,
    };

    public static StackPanel Root() => new() { Margin = new Thickness(24, 20), Spacing = 8 };

    public static Control Header(string text, string? icon = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 0, 0, 4) };
        if (icon is null)
        {
            row.Children.Add(new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Color.Parse(BrandColor)),
                Child = new TextBlock { Text = "C", FontWeight = FontWeight.Black, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
        }
        else
        {
            row.Children.Add(new TextBlock { Text = icon, FontSize = 18, VerticalAlignment = VerticalAlignment.Center });
        }

        row.Children.Add(new TextBlock { Text = text, FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        return row;
    }

    public static TextBlock Text(string text, double size = 13.5) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size };

    public static TextBlock Small(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = Muted };

    public static (StackPanel Wrap, TextBox Box) Field(string label, bool password = false, string? watermark = null)
    {
        var wrap = new StackPanel { Spacing = 4, Margin = new Thickness(0, 4, 0, 0) };
        wrap.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Muted });
        var box = new TextBox { PasswordChar = password ? '•' : default, Watermark = watermark, MinHeight = 34 };
        wrap.Children.Add(box);
        return (wrap, box);
    }

    public static Border Note(Color color)
    {
        var b = new Border
        {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8), IsVisible = false,
            Background = new SolidColorBrush(color, 0.12), BorderBrush = new SolidColorBrush(color, 0.55),
            Child = new TextBlock { Foreground = new SolidColorBrush(color), TextWrapping = TextWrapping.Wrap, FontSize = 13 },
        };
        return b;
    }

    public static void Say(Border note, string text, Color? color = null)
    {
        note.IsVisible = text.Length > 0;
        if (note.Child is TextBlock t)
        {
            t.Text = text;
            if (color is { } c)
            {
                t.Foreground = new SolidColorBrush(c);
                note.Background = new SolidColorBrush(c, 0.12);
                note.BorderBrush = new SolidColorBrush(c, 0.55);
            }
        }
    }

    public static Button Button(string text, bool accent = false, bool danger = false)
    {
        var b = new Button { Content = text, MinHeight = 34, Padding = new Thickness(14, 6), HorizontalContentAlignment = HorizontalAlignment.Center };
        if (accent)
        {
            b.Classes.Add("accent");
        }

        if (danger)
        {
            b.Foreground = new SolidColorBrush(Color.Parse("#FF8A7A"));
            b.BorderBrush = new SolidColorBrush(Color.Parse("#8A3A33"));
            b.BorderThickness = new Thickness(1);
            b.Background = Brushes.Transparent;
        }

        return b;
    }

    public static StackPanel Row(params Control[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        foreach (Control c in items)
        {
            row.Children.Add(c);
        }

        return row;
    }

    public static Grid KeyValue(string key, string value)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 2) };
        g.Children.Add(new TextBlock { Text = key, Foreground = Muted, FontSize = 13 });
        var v = new TextBlock { Text = value, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 0, 0) };
        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        return g;
    }

    public static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // sem navegador: nada a fazer
        }
    }
}
