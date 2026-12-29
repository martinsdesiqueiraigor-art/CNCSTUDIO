using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S5: com o Setup aberto, as linhas do programa que ele lê ficam marcadas no editor (fundo laranja leve e etiqueta
/// "→ bruto", "→ zero", "→ T1" à direita). Clicar numa delas abre o passo do Setup (<see cref="StepOf"/>).
/// </summary>
public sealed partial class SetupLineMarker : IBackgroundRenderer
{
    private static readonly IBrush Band = new SolidColorBrush(Color.FromArgb(46, 240, 138, 36)).ToImmutable();
    private static readonly IBrush Bar = new SolidColorBrush(Color.Parse("#F08A24")).ToImmutable();
    private static readonly IBrush TagText = new SolidColorBrush(Color.Parse("#1B1206")).ToImmutable();

    private Dictionary<int, string> _tags = [];

    /// <summary>Marcas ligadas (só com o Setup aberto).</summary>
    public bool Enabled { get; set; }

    public KnownLayer Layer => KnownLayer.Background;

    public IReadOnlyDictionary<int, string> Tags => _tags;

    /// <summary>Linhas que o Setup lê: comentário BRUTO, G54–G59 (1ª vez de cada) e as linhas FERRAMENTA Tn do cabeçalho.</summary>
    public void Update(string program) => _tags = Read(program);

    public static Dictionary<int, string> Read(string program)
    {
        var tags = new Dictionary<int, string>();
        var zeros = new HashSet<string>();
        string[] lines = (program ?? "").Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (StockRegex().IsMatch(line))
            {
                tags[i + 1] = "bruto";
                continue;
            }

            if (ToolRegex().Match(line) is { Success: true } t)
            {
                tags[i + 1] = "T" + int.Parse(t.Groups["n"].Value, CultureInfo.InvariantCulture);
                continue;
            }

            string code = CommentRegex().Replace(line, "");
            foreach (Match m in ZeroRegex().Matches(code))
            {
                if (zeros.Add(m.Groups[1].Value))
                {
                    tags[i + 1] = "zero";
                }
            }
        }

        return tags;
    }

    /// <summary>Passo do Setup da etiqueta: bruto → 0, zero → 2, Tn → 3 (com o número).</summary>
    public static (int Step, int? Tool) StepOf(string tag) => tag switch
    {
        "bruto" => (SetupPanel.StepStock, null),
        "zero" => (SetupPanel.StepPosition, null),
        _ => (SetupPanel.StepTools, int.TryParse(tag.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : null),
    };

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!Enabled || !textView.VisualLinesValid || _tags.Count == 0)
        {
            return;
        }

        double width = textView.Bounds.Width;
        var typeface = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
        foreach (VisualLine line in textView.VisualLines)
        {
            if (!_tags.TryGetValue(line.FirstDocumentLine.LineNumber, out string? tag))
            {
                continue;
            }

            double top = line.VisualTop - textView.VerticalOffset;
            drawingContext.FillRectangle(Band, new Rect(0, top, width, line.Height));
            drawingContext.FillRectangle(Bar, new Rect(0, top, 3, line.Height));
            var text = new FormattedText("→ " + tag, CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight, typeface, 11, TagText);
            double w = text.Width + 12, h = Math.Min(line.Height - 2, text.Height + 2);
            var pill = new Rect(width - w - 6, top + (line.Height - h) / 2, w, h);
            drawingContext.DrawRectangle(Bar, null, pill, h / 2, h / 2);
            drawingContext.DrawText(text, new Point(pill.X + 6, pill.Y + (h - text.Height) / 2));
        }
    }

    /// <summary>Zeros de peça que o programa chama, fora dos comentários.</summary>
    public static IReadOnlyList<int> Offsets(string program) =>
        [.. (program ?? "").Split('\n').SelectMany(l => ZeroRegex().Matches(CommentRegex().Replace(l.TrimEnd('\r'), "")))
            .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Distinct()];

    [GeneratedRegex(@"^\s*N?\d*\s*[(;]\s*BRUTO\b", RegexOptions.IgnoreCase)]
    private static partial Regex StockRegex();

    [GeneratedRegex(@"^\s*N?\d*\s*[(;]\s*FERRAMENTA\s+T(?<n>\d{1,4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex ToolRegex();

    [GeneratedRegex(@"\([^)]*\)|;.*$")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"(?<![A-Z0-9.])G0*(5(?:[4-9]|0[5-9]|[1-9][0-9]))(?![0-9.])", RegexOptions.IgnoreCase)]
    private static partial Regex ZeroRegex();
}
