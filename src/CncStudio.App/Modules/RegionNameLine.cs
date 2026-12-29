using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>PECA-EXATA-01B (imagens 1 e 3): "Abre por cima e pelo lado Y+  Renomear". A mesma linha no CAM e no Assist; o campo do nome abre embaixo dela.</summary>
internal static class RegionNameLine
{
    private static readonly SolidColorBrush Blue = new(Color.Parse("#7DB7F5"));

    /// <param name="rename">Recebe o nome digitado e devolve por que não serve; null = gravou.</param>
    public static StackPanel Create(string opens, string name, string? autoName, Func<string, string?>? rename)
    {
        var line = new WrapPanel { Children = { new TextBlock { Text = opens, FontSize = 13, Foreground = Blue, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center } } };
        var all = new StackPanel { Spacing = 6, Children = { line } };
        if (rename is null)
        {
            return all;
        }

        var box = new TextBox { Text = name, Width = 200, MinHeight = 28, MaxLength = RegionNames.MaxLength, FontSize = 13 };
        var error = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = UiKit.Status("bad").Fg, IsVisible = false };
        var save = new Button { Content = "Gravar nome", Padding = new Thickness(10, 4) };
        var edit = new StackPanel
        {
            Spacing = 4, IsVisible = false,
            Children =
            {
                new WrapPanel { Children = { box, save } },
                error,
                new TextBlock { Text = autoName is null ? "O nome vale no CAM e no Assist e fica no trabalho." : $"Vazio volta para \"{autoName}\".", FontSize = 12, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap },
            },
        };
        box.Margin = new Thickness(0, 0, 8, 0);
        void Save()
        {
            error.Text = rename(box.Text ?? "") ?? "";
            error.IsVisible = error.Text.Length > 0;
            edit.IsVisible = error.IsVisible;
        }

        save.Click += (_, _) => Save();
        box.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Escape)
            {
                e.Handled = true;
                if (e.Key == Key.Enter)
                {
                    Save();
                }
                else
                {
                    (edit.IsVisible, error.IsVisible, box.Text) = (false, false, name);
                }
            }
        };
        line.Children.Add(Link("Renomear", () =>
        {
            edit.IsVisible = !edit.IsVisible;
            if (edit.IsVisible)
            {
                box.Focus();
                box.SelectAll();
            }
        }));
        all.Children.Add(edit);
        return all;
    }

    /// <summary>Aviso do nome digitado que não achou a região dele nesta peça.</summary>
    public static string LostText(IReadOnlyList<RegionName> lost) => (lost.Count == 1 ? "Nome digitado sem região nesta peça: " : "Nomes digitados sem região nesta peça: ") + string.Join(", ", lost.Select(n => n.Name));

    public static Button Link(string text, Action click)
    {
        var link = new Button
        {
            Content = new TextBlock { Text = text, TextDecorations = TextDecorations.Underline, FontSize = 13 }, Padding = new Thickness(0), MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Center,
        };
        link.Click += (_, _) => click();
        return link;
    }
}
