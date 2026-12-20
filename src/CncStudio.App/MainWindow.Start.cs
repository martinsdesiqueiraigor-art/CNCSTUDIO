using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CncStudio.App.Start;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using Path = System.IO.Path;

namespace CncStudio.App;

/// <summary>
/// DESK-INICIO-01: Início do Code (imagem 07) na aba Arquivo: novo programa por máquina, recentes em cartões
/// (Todos/Fresa/Torno), botões rápidos e a área de arrastar arquivo.
/// </summary>
public partial class MainWindow
{
    /// <summary>Modelos do "Novo programa": só o começo do programa, nada de ferramenta ou corte suposto.</summary>
    private static readonly (string Title, string Hint, Dialect Dialect, string Text)[] Templates =
    [
        ("Fresa · Fanuc", "G21 G17 G90 · O1000", Dialect.Fanuc, "%\nO1000\nG21 G17 G90 G40 G49 G80\n\nM30\n%\n"),
        ("Fresa · Siemens", "G17 G90 G71 · .MPF", Dialect.Siemens, "G17 G90 G71\n\nM30\n"),
        ("Torno · Fanuc", "G21 G18 G99 · O2000", Dialect.Fanuc, "%\nO2000\nG21 G18 G40 G99\n\nM30\n%\n"),
        ("Torno · Siemens", "G18 G90 G71 DIAMON", Dialect.Siemens, "G18 G90 G71 DIAMON\n\nM30\n"),
    ];

    private static readonly string[] DropExtensions = [".nc", ".mpf", ".spf", ".tap", ".txt", ".cnc", ".iso", ".ngc"];

    private readonly Dictionary<string, (DateTime Stamp, RecentInfo Info)> _recentCache = [];
    private string _recentFilter = "Todos";

    /// <summary>Resumo de um arquivo recente para o cartão.</summary>
    private sealed record RecentInfo(bool Lathe, Dialect Dialect, int Lines, DateTime Modified);

    private void InitStartPage()
    {
        foreach ((string title, string hint, Dialect dialect, string text) in Templates)
        {
            var row = new Button { Classes = { "filerow" }, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            bool lathe = title.StartsWith("Torno", StringComparison.Ordinal);
            var icon = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(6), Background = StartBrush("CardBackground"),
                Child = new TextBlock { Text = lathe ? "◖" : "▦", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = StartBrush("ActionText") },
            };
            var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = title, FontSize = 14 });
            texts.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), Classes = { "key" } });
            var line = new DockPanel();
            var arrow = new TextBlock { Text = "›", FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Classes = { "key" } };
            DockPanel.SetDock(icon, Dock.Left);
            DockPanel.SetDock(arrow, Dock.Right);
            icon.Margin = new Thickness(0, 0, 10, 0);
            line.Children.Add(icon);
            line.Children.Add(arrow);
            line.Children.Add(texts);
            row.Content = line;
            ToolTip.SetTip(row, $"Programa novo de {title.ToLowerInvariant()} numa aba nova");
            row.Click += (_, _) => NewFromTemplate(title, dialect, text);
            NewTemplates.Children.Add(row);
        }

        foreach (string filter in new[] { "Todos", "Fresa", "Torno" })
        {
            var pill = new Button { Content = filter, Padding = new Thickness(12, 3), CornerRadius = new CornerRadius(6), Tag = filter };
            pill.Click += (_, _) =>
            {
                _recentFilter = filter;
                FillRecentList();
            };
            RecentFilter.Children.Add(pill);
        }

        ClearRecentButton.Click += (_, _) =>
        {
            _settings.RecentFiles.Clear();
            _settings.Save();
            FillRecentList();
        };
        ExamplesButton.Click += async (_, _) => await OpenExamplesAsync();

        DropZone.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = DroppedFile(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
            DropZone.BorderBrush = StartBrush(e.DragEffects == DragDropEffects.None ? "SubtleBorder" : "ActionBrush");
        });
        DropZone.AddHandler(DragDrop.DragLeaveEvent, (_, _) => DropZone.BorderBrush = StartBrush("SubtleBorder"));
        DropZone.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            DropZone.BorderBrush = StartBrush("SubtleBorder");
            if (DroppedFile(e) is { } path)
            {
                ShowFilePage(false);
                OpenPath(path);
            }
        });
    }

    /// <summary>Pincel do tema (TryFindResource: o FindResource com conversão direta falha antes do tema carregar).</summary>
    private IBrush StartBrush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : Brushes.Gray;

    private static string? DroppedFile(DragEventArgs e)
    {
#pragma warning disable CS0618 // GetFiles: API do Avalonia 11.3 ainda usada pelo resto do app
        string? path = e.Data.GetFiles()?.Select(f => f.TryGetLocalPath()).FirstOrDefault(p => p is not null);
#pragma warning restore CS0618
        return path is not null && File.Exists(path) && DropExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()) ? path : null;
    }

    private void NewFromTemplate(string title, Dialect dialect, string text)
    {
        ShowFilePage(false);
        // A aba vazia do começo (sem arquivo e sem alteração) é reaproveitada, para não acumular abas à toa
        if (_active.FilePath is not null || _active.IsDirty || _active.Text.TextLength > 0)
        {
            NewDocument();
        }

        _active.Text.Text = text;
        SetDialect(dialect);
        // Cursor na linha em branco do meio, onde o programa começa
        string[] lines = text.Split('\n');
        int blank = Array.FindIndex(lines, l => l.Length == 0);
        Editor.TextArea.Caret.Line = blank >= 0 ? blank + 1 : 1;
        AnalysisStatus.Text = $"Programa novo: {title}.";
        Editor.TextArea.Focus();
    }

    private RecentInfo? ReadRecent(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return null;
            }

            if (_recentCache.TryGetValue(path, out var cached) && cached.Stamp == file.LastWriteTimeUtc)
            {
                return cached.Info;
            }

            string text = file.Length > 8_000_000 ? "" : File.ReadAllText(path);
            Dialect dialect = DialectDetector.Detect(file.Name, text);
            bool lathe = text.Length > 0 && MachineDetector.Detect(GCodeParser.Parse(text, dialect)) == MachineKind.Lathe;
            int lines = text.Length == 0 ? 0 : text.Count(c => c == '\n') + (text.EndsWith('\n') ? 0 : 1);
            var info = new RecentInfo(lathe, dialect, lines, file.LastWriteTime);
            _recentCache[path] = (file.LastWriteTimeUtc, info);
            return info;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void FillRecentList()
    {
        foreach (Button pill in RecentFilter.Children.OfType<Button>())
        {
            bool on = (string?)pill.Tag == _recentFilter;
            pill.Background = on ? new SolidColorBrush(Color.FromArgb(0x33, 0xF0, 0x88, 0x3E)) : Brushes.Transparent;
            pill.BorderBrush = on ? StartBrush("ActionBrush") : Brushes.Transparent;
            pill.BorderThickness = new Thickness(on ? 1.5 : 1);
        }

        ClearRecentButton.IsVisible = _settings.RecentFiles.Count > 0;
        RecentList.Children.Clear();
        int shown = 0;
        foreach (string path in _settings.RecentFiles.ToList())
        {
            RecentInfo? info = ReadRecent(path);
            if (_recentFilter == "Fresa" && info is { Lathe: true } || _recentFilter == "Torno" && info is not { Lathe: true })
            {
                continue;
            }

            RecentList.Children.Add(RecentCard(path, info));
            shown++;
        }

        if (shown == 0)
        {
            RecentList.Children.Add(new TextBlock
            {
                Text = _settings.RecentFiles.Count == 0 ? "Nenhum programa aberto ainda. Os que você abrir ou salvar aparecem aqui." : "Nenhum recente deste tipo.",
                Margin = new Thickness(8, 4), TextWrapping = TextWrapping.Wrap, Classes = { "key" },
            });
        }
    }

    private Button RecentCard(string path, RecentInfo? info)
    {
        var texts = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = Path.GetFileName(path), FontSize = 14.5, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (info is { } i)
        {
            string control = i.Dialect switch { Dialect.Siemens => "Siemens", Dialect.Mcs => "MCS 500", _ => "Fanuc" };
            texts.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(8, 1),
                BorderBrush = StartBrush("SubtleBorder"), HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = (i.Lathe ? "Torno · " : "Fresa · ") + control, FontSize = 12 },
            });
            texts.Children.Add(new TextBlock { Text = When(i.Modified), FontSize = 12, Classes = { "key" } });
            texts.Children.Add(new TextBlock { Text = $"{i.Lines:N0} linhas".Replace(',', '.'), FontSize = 12, Classes = { "key" } });
        }
        else
        {
            texts.Children.Add(new TextBlock { Text = "arquivo não encontrado", FontSize = 12, Foreground = StartBrush("ErrorBrush") });
        }

        var thumb = new Border
        {
            Width = 96, Height = 64, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 12, 0),
            Background = StartBrush("EditorBackground"), Child = Thumbnail(info?.Lathe == true),
        };
        var content = new DockPanel();
        DockPanel.SetDock(thumb, Dock.Left);
        content.Children.Add(thumb);
        content.Children.Add(texts);
        var card = new Button { Classes = { "recent" }, Content = content };
        ToolTip.SetTip(card, path);
        card.Click += (_, _) =>
        {
            ShowFilePage(false);
            if (File.Exists(path))
            {
                OpenPath(path);
            }
            else
            {
                _settings.RecentFiles.Remove(path);
                _settings.Save();
                AnalysisStatus.Text = $"Arquivo não encontrado (removido da lista): {path}";
            }
        };
        return card;
    }

    /// <summary>Desenho simples do tipo de peça: placa com furo e bolsão (fresa) ou eixo escalonado (torno).</summary>
    private static Control Thumbnail(bool lathe)
    {
        var stroke = new SolidColorBrush(Color.FromRgb(0x4C, 0x9B, 0xE8));
        var green = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50));
        var fill = new SolidColorBrush(Color.FromArgb(0x66, 0x4C, 0x6A, 0x8C));
        var canvas = new Canvas { Width = 96, Height = 64 };
        if (lathe)
        {
            canvas.Children.Add(new Line { StartPoint = new Point(4, 32), EndPoint = new Point(92, 32), Stroke = Brushes.Gray, StrokeThickness = 1, StrokeDashArray = [4, 3] });
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M12,14 L58,14 L66,20 L84,20 L84,44 L66,44 L58,50 L12,50 Z"), Fill = fill, Stroke = stroke, StrokeThickness = 1.2 });
        }
        else
        {
            canvas.Children.Add(new Rectangle { Width = 76, Height = 48, Fill = fill, Stroke = stroke, StrokeThickness = 1.2, [Canvas.LeftProperty] = 10.0, [Canvas.TopProperty] = 8.0 });
            canvas.Children.Add(new Rectangle { Width = 62, Height = 34, RadiusX = 6, RadiusY = 6, Stroke = green, StrokeThickness = 1.2, [Canvas.LeftProperty] = 17.0, [Canvas.TopProperty] = 15.0 });
            canvas.Children.Add(new Ellipse { Width = 18, Height = 18, Stroke = stroke, StrokeThickness = 1.4, [Canvas.LeftProperty] = 26.0, [Canvas.TopProperty] = 23.0 });
            canvas.Children.Add(new Rectangle { Width = 16, Height = 16, Stroke = stroke, StrokeThickness = 1.4, [Canvas.LeftProperty] = 52.0, [Canvas.TopProperty] = 24.0 });
        }

        return canvas;
    }

    private static string When(DateTime modified)
    {
        DateTime today = DateTime.Today;
        string time = modified.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        return modified.Date == today ? "hoje " + time
            : modified.Date == today.AddDays(-1) ? "ontem " + time
            : modified.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task OpenExamplesAsync()
    {
        var dialog = new ExamplesDialog(Path.Combine(AppContext.BaseDirectory, "samples"));
        string? chosen = await dialog.ShowDialog<string?>(this);
        if (chosen is null)
        {
            return;
        }

        ShowFilePage(false);
        string relative = Path.GetRelativePath(Path.Combine(AppContext.BaseDirectory, "samples"), chosen);
        LoadSample(relative);
    }
}
