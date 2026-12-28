using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.App.Modules;

namespace CncStudio.App.Dialogs;

/// <summary>
/// CONFERIDOR-01: "Gerar com 1 aviso grave?". Mostra cada aviso e só deixa gerar depois da marca de que a pessoa conferiu. Fecha com true
/// quando ela libera.
/// </summary>
public sealed class ReleaseDialog : Window
{
    // Construtor sem parâmetros exigido pelo Avalonia para janelas
    public ReleaseDialog()
        : this([])
    {
    }

    /// <param name="graves">Onde ("Op. 8 · RESTO BOLSAO") e o que o aviso diz.</param>
    public ReleaseDialog(IReadOnlyList<(string Place, string Text)> graves)
    {
        bool one = graves.Count == 1;
        Title = "Casillas CAM";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        (IBrush red, IBrush redBack) = UiKit.Status("bad");
        var root = new StackPanel { Margin = new Thickness(22, 20), Spacing = 14 };
        root.Children.Add(new TextBlock { Text = one ? "Gerar com 1 aviso grave?" : $"Gerar com {graves.Count} avisos graves?", FontSize = 18, FontWeight = FontWeight.SemiBold });

        var list = new StackPanel { Spacing = 8 };
        foreach ((string place, string text) in graves)
        {
            list.Children.Add(new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = place, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = red, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = text, FontSize = 13, Foreground = red, TextWrapping = TextWrapping.Wrap },
                },
            });
        }

        root.Children.Add(new Border
        {
            Background = redBack, BorderBrush = red, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9),
            Child = new ScrollViewer { MaxHeight = 260, Content = list },
        });

        var seen = new CheckBox { Content = one ? "Conferi este aviso e quero gerar mesmo assim" : "Conferi estes avisos e quero gerar mesmo assim", FontSize = 13.5 };
        root.Children.Add(seen);
        root.Children.Add(new TextBlock
        {
            Text = "Vale só para este programa. Se o trabalho mudar, trava de novo. A folha de setup vai dizer que foi liberado com aviso grave.",
            FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
        });

        var back = new Button { Content = "Voltar", IsCancel = true, IsDefault = true, Padding = new Thickness(14, 7) };
        back.Click += (_, _) => Close(false);
        var generate = new Button { Content = "Gerar G-code", IsEnabled = false, Padding = new Thickness(14, 7), FontWeight = FontWeight.SemiBold, Foreground = red, BorderBrush = red, BorderThickness = new Thickness(1) };
        generate.Click += (_, _) => Close(true);
        seen.IsCheckedChanged += (_, _) => generate.IsEnabled = seen.IsChecked == true;
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { back, generate } });
        Content = root;
    }
}
