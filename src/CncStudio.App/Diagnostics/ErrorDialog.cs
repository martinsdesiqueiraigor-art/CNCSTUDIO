using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Diagnostics;

namespace CncStudio.App.Diagnostics;

/// <summary>
/// DESK-ERROS-01: aviso de erro não previsto (imagem de referência aprovada pelo Igor em 18/12/2026). Detalhes recolhíveis com
/// Copiar detalhes, Abrir pasta do registro, Enviar por e-mail e Continuar.
/// </summary>
public sealed class ErrorDialog : Window
{
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#8B929C"));

    // Construtor sem parâmetros exigido pelo Avalonia para janelas
    public ErrorDialog()
        : this("", null, "", lastTime: false)
    {
    }

    public ErrorDialog(string report, string? recovered, string logPath, bool lastTime)
    {
        Title = "Casillas Code";
        Width = 600;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new StackPanel { Margin = new Thickness(24, 22), Spacing = 10 };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.Parse("#F5B26B"), 0.15),
            Child = new TextBlock { Text = "!", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#F5B26B")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        title.Children.Add(new TextBlock
        {
            Text = lastTime ? "Na última vez o Casillas Code fechou por um erro" : "Algo deu errado no Casillas Code",
            FontSize = 19, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
        });
        root.Children.Add(title);
        root.Children.Add(new TextBlock
        {
            Text = lastTime
                ? "O erro foi registrado. Se puder, envie os detalhes para o suporte: isso ajuda a corrigir."
                : "O erro foi registrado. Você pode continuar trabalhando, mas confira o que estava fazendo.",
            TextWrapping = TextWrapping.Wrap, FontSize = 13.5,
        });

        if (recovered is not null)
        {
            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#16351F")), BorderBrush = new SolidColorBrush(Color.Parse("#2E6B3D")),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8),
                Child = new TextBlock
                {
                    Text = $"✓ O programa aberto foi guardado em cópia de segurança ({Path.GetFileName(recovered)}).",
                    Foreground = new SolidColorBrush(Color.Parse("#9BE0AE")), TextWrapping = TextWrapping.Wrap, FontSize = 13,
                },
            });
        }

        root.Children.Add(new Expander
        {
            Header = "Detalhes (para enviar ao suporte)",
            IsExpanded = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new ScrollViewer
            {
                MaxHeight = 160,
                Content = new SelectableTextBlock
                {
                    Text = report, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        });
        root.Children.Add(new TextBlock { Text = "Registro: " + logPath, Foreground = Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap });

        var status = new TextBlock { Foreground = Muted, FontSize = 11.5 };
        var buttons = new DockPanel { Margin = new Thickness(0, 6, 0, 0), LastChildFill = false };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(Button("Copiar detalhes", async () =>
        {
            if (Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(report);
                status.Text = "Detalhes copiados.";
            }
        }));
        row.Children.Add(Button("Abrir pasta do registro", () => Open(Path.GetDirectoryName(logPath)!)));
        row.Children.Add(Button("Enviar por e-mail…", () => Open(ErrorReport.MailTo(report))));
        DockPanel.SetDock(row, Dock.Left);
        buttons.Children.Add(row);
        var ok = new Button { Content = "Continuar", IsDefault = true, IsCancel = true, Classes = { "accent" }, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) => Close();
        DockPanel.SetDock(ok, Dock.Right);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        root.Children.Add(status);
        Content = root;
    }

    private Button Button(string text, Func<Task> click)
    {
        var button = new Button { Content = text };
        button.Click += async (_, _) =>
        {
            try
            {
                await click();
            }
            catch (Exception)
            {
                // o aviso não pode gerar outro aviso
            }
        };
        return button;
    }

    private Button Button(string text, Action click) => Button(text, () =>
    {
        click();
        return Task.CompletedTask;
    });

    private static void Open(string target)
    {
        if (target.StartsWith("mailto:", StringComparison.Ordinal) || Directory.Exists(target))
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
    }
}
