using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit.Document;
using CncStudio.Core.Parsing;

namespace CncStudio.App;

/// <summary>
/// DESK-AVISOS-01: o clique em "Erros" ou "Avisos" abre o cartão do problema (o que é, linha, como corrigir, Anterior e Próximo)
/// e destaca a linha inteira no editor, como no Code web.
/// </summary>
public partial class MainWindow
{
    private int _problemIndex = -1;
    private Flyout? _problemFlyout;
    private readonly TextBlock _problemTitle = new() { FontWeight = FontWeight.Bold, FontSize = 15 };
    private readonly TextBlock _problemMessage = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
    private readonly TextBlock _problemLine = new() { TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Cascadia Mono, Consolas, Menlo, monospace"), FontSize = 12, Opacity = 0.75 };
    private readonly TextBlock _problemAdvice = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Opacity = 0.85 };

    /// <summary>DESK-MARCAS-01: clique no ícone da margem abre o cartão naquele problema.</summary>
    private void OpenProblemAt(ParseDiagnostic target)
    {
        List<ParseDiagnostic> ordered = OrderedProblems();
        int index = ordered.FindIndex(d => d == target);
        if (index < 0 || _problemFlyout is null)
        {
            return;
        }

        _problemIndex = index - 1;
        StepProblem(1);
        if (!_problemFlyout.IsOpen)
        {
            _problemFlyout.ShowAt(Editor);
        }
    }

    private void WireProblemsCard()
    {
        _problemMarks.IconClicked = OpenProblemAt;
        var previous = new Button { Content = "‹ Anterior", MinWidth = 96 };
        var next = new Button { Content = "Próximo ›", MinWidth = 96 };
        previous.Click += (_, _) => StepProblem(-1);
        next.Click += (_, _) => StepProblem(1);
        var panel = new StackPanel
        {
            Spacing = 8, MaxWidth = 380,
            Children =
            {
                _problemTitle, _problemMessage, _problemLine,
                new TextBlock { Text = "Como corrigir", FontWeight = FontWeight.SemiBold, FontSize = 12, Opacity = 0.7 }, _problemAdvice,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { previous, next } },
            },
        };
        _problemFlyout = new Flyout { Content = panel, Placement = PlacementMode.TopEdgeAlignedLeft };

        // o clique abre o cartão (o filtro da lista não se mexe mais por aqui; a lista aberta mostra tudo)
        foreach (ToggleButton pill in new[] { ShowErrorsToggle, ShowWarningsToggle })
        {
            ToggleButton target = pill;
            pill.AddHandler(PointerPressedEvent, (_, e) =>
            {
                e.Handled = true;
                OpenProblemsCard(target, target == ShowErrorsToggle ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning);
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }
    }

    private List<ParseDiagnostic> OrderedProblems() =>
        [.. (CurrentAnalysis?.Diagnostics ?? []).OrderBy(d => d.Severity switch { DiagnosticSeverity.Error => 0, DiagnosticSeverity.Warning => 1, _ => 2 }).ThenBy(d => d.LineNumber)];

    private void OpenProblemsCard(Control anchor, DiagnosticSeverity severity)
    {
        List<ParseDiagnostic> ordered = OrderedProblems();
        int first = ordered.FindIndex(d => d.Severity == severity);
        if (first < 0 || _problemFlyout is null)
        {
            return;
        }

        // já em um problema deste tipo: o clique vai ao próximo
        _problemIndex = _problemIndex >= 0 && _problemIndex < ordered.Count && ordered[_problemIndex].Severity == severity && _problemFlyout.IsOpen
            ? _problemIndex
            : first - 1;
        StepProblem(1);
        if (!_problemFlyout.IsOpen)
        {
            _problemFlyout.ShowAt(anchor);
        }
    }

    private void StepProblem(int direction)
    {
        List<ParseDiagnostic> ordered = OrderedProblems();
        if (ordered.Count == 0)
        {
            _problemFlyout?.Hide();
            return;
        }

        _problemIndex = ((_problemIndex + direction) % ordered.Count + ordered.Count) % ordered.Count;
        ParseDiagnostic d = ordered[_problemIndex];
        string kind = d.Severity switch { DiagnosticSeverity.Error => "Erro", DiagnosticSeverity.Info => "Informação", _ => "Aviso" };
        _problemTitle.Text = $"{kind} {_problemIndex + 1} de {ordered.Count} · linha {d.LineNumber}";
        _problemTitle.Foreground = d.Severity switch { DiagnosticSeverity.Error => Brushes.IndianRed, DiagnosticSeverity.Info => Brushes.LightSkyBlue, _ => Brushes.Goldenrod };
        _problemMessage.Text = d.Message;
        _problemLine.Text = LineTextOf(d.LineNumber);
        _problemAdvice.Text = DiagnosticAdvice.For(d.Message, d.Severity);

        // destaca a linha inteira (seleção) e mostra no editor
        TextDocument doc = Editor.Document;
        if (doc.LineCount > 0)
        {
            int number = Math.Clamp(d.LineNumber, 1, doc.LineCount);
            DocumentLine line = doc.GetLineByNumber(number);
            Editor.Select(line.Offset, line.Length);
            Editor.ScrollToLine(number);
        }
    }

    private string LineTextOf(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > Editor.Document.LineCount)
        {
            return "";
        }

        DocumentLine line = Editor.Document.GetLineByNumber(lineNumber);
        string text = Editor.Document.GetText(line.Offset, line.Length).Trim();
        return text.Length > 80 ? text[..80] + "…" : text;
    }
}
