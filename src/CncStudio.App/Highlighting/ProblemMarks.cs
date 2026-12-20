using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using CncStudio.Core.Parsing;

namespace CncStudio.App.Highlighting;

/// <summary>
/// DESK-MARCAS-01: o que o editor mostra de cada problema da análise, só no desktop: ícone na margem (círculo = erro, triângulo = aviso,
/// "i" = informação), número da linha na cor do problema, sublinhado ponteado no trecho, tooltip e clique no ícone.
/// Numa linha com mais de um problema vale o mais grave.
/// </summary>
public sealed class ProblemMarks
{
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#FF7B72")).ToImmutable();
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#E3B341")).ToImmutable();
    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#79C0FF")).ToImmutable();

    private Dictionary<int, ParseDiagnostic> _worst = [];

    /// <summary>Recuo entre a margem e o texto (px), pedido do Igor: o texto estava colado.</summary>
    public const double TextGap = 12;

    public ProblemMarks(TextEditor editor)
    {
        Editor = editor;
        Underline = new UnderlineRenderer(this);
        Icons = new IconMargin(this);
        Numbers = new NumberMargin(this);
        Gap = new GapMargin();
    }

    public TextEditor Editor { get; }

    /// <summary>Desenha o sublinhado ponteado (o web já tem o seu, ondulado, e desliga este).</summary>
    public bool DrawUnderline { get; set; } = true;

    /// <summary>Largura da coluna do ícone (px); no celular, maior para o toque.</summary>
    public double IconWidth { get; set; } = 20;

    internal UnderlineRenderer Underline { get; }

    internal IconMargin Icons { get; }

    internal NumberMargin Numbers { get; }

    internal GapMargin Gap { get; }

    /// <summary>Clique no ícone de um problema.</summary>
    public Action<ParseDiagnostic>? IconClicked { get; set; }

    /// <summary>Liga as margens e o sublinhado ao editor (troca os números de linha padrão pelos coloridos).</summary>
    public void Attach()
    {
        Editor.ShowLineNumbers = false;
        TextArea area = Editor.TextArea;
        area.LeftMargins.Add(Icons);
        area.LeftMargins.Add(Numbers);
        area.LeftMargins.Add(Gap);
        if (DrawUnderline)
        {
            area.TextView.BackgroundRenderers.Add(Underline);
        }
    }

    public void Update(IReadOnlyList<ParseDiagnostic>? diagnostics)
    {
        var worst = new Dictionary<int, ParseDiagnostic>();
        foreach (ParseDiagnostic d in diagnostics ?? [])
        {
            if (!worst.TryGetValue(d.LineNumber, out ParseDiagnostic? current) || Rank(d.Severity) < Rank(current.Severity))
            {
                worst[d.LineNumber] = d;
            }
        }

        _worst = worst;
        Icons.InvalidateVisual();
        Numbers.InvalidateVisual();
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Text);
    }

    private static int Rank(DiagnosticSeverity s) => s switch { DiagnosticSeverity.Error => 0, DiagnosticSeverity.Warning => 1, _ => 2 };

    private static IBrush BrushOf(DiagnosticSeverity s) => s switch { DiagnosticSeverity.Error => ErrorBrush, DiagnosticSeverity.Warning => WarningBrush, _ => InfoBrush };

    private ParseDiagnostic? At(int line) => _worst.TryGetValue(line, out ParseDiagnostic? d) ? d : null;

    // ───────────────────────── Sublinhado ─────────────────────────

    internal sealed class UnderlineRenderer(ProblemMarks owner) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Text;

        public void Draw(TextView textView, DrawingContext context)
        {
            TextDocument? document = textView.Document;
            if (document is null || owner._worst.Count == 0 || !textView.VisualLinesValid)
            {
                return;
            }

            foreach (VisualLine visual in textView.VisualLines)
            {
                int number = visual.FirstDocumentLine.LineNumber;
                if (owner.At(number) is not { } d)
                {
                    continue;
                }

                DocumentLine line = visual.FirstDocumentLine;
                int start = line.Offset + Math.Clamp(d.Column, 0, line.Length);
                int length = d.Length > 0 ? Math.Min(d.Length, line.EndOffset - start) : line.EndOffset - start;
                if (d.Length == 0 && d.Column == 0)
                {
                    // sem coluna: a linha sem o recuo e sem espaço no fim
                    string text = document.GetText(line.Offset, line.Length);
                    int lead = text.Length - text.TrimStart().Length;
                    start = line.Offset + lead;
                    length = text.Trim().Length;
                }

                if (length <= 0)
                {
                    continue;
                }

                var pen = new Pen(BrushOf(d.Severity), 1.5) { DashStyle = new DashStyle([1, 2], 0) };
                foreach (Rect rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, new TextSegment { StartOffset = start, Length = length }))
                {
                    context.DrawLine(pen, new Point(rect.Left, rect.Bottom - 1), new Point(rect.Right, rect.Bottom - 1));
                }
            }
        }
    }

    // ───────────────────────── Margens ─────────────────────────

    internal abstract class RowMargin : AbstractMargin
    {
        protected RowMargin(ProblemMarks owner) => Owner = owner;

        protected ProblemMarks Owner { get; }

        protected override void OnTextViewChanged(TextView? oldTextView, TextView? newTextView)
        {
            if (oldTextView is not null)
            {
                oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
            }

            base.OnTextViewChanged(oldTextView, newTextView);
            if (newTextView is not null)
            {
                newTextView.VisualLinesChanged += OnVisualLinesChanged;
            }

            InvalidateVisual();
        }

        private void OnVisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();

        /// <summary>Linha do documento sob a altura y desta margem (0 = nenhuma).</summary>
        protected int LineAt(double y)
        {
            TextView? view = TextView;
            if (view is null || !view.VisualLinesValid)
            {
                return 0;
            }

            VisualLine? visual = view.GetVisualLineFromVisualTop(y + view.VerticalOffset);
            return visual?.FirstDocumentLine.LineNumber ?? 0;
        }
    }

    internal sealed class IconMargin : RowMargin
    {
        public IconMargin(ProblemMarks owner) : base(owner)
        {
            Cursor = new Cursor(StandardCursorType.Arrow);
            PointerMoved += (_, e) =>
            {
                int line = LineAt(e.GetPosition(this).Y);
                ToolTip.SetTip(this, Owner.At(line) is { } d ? $"{Kind(d.Severity)} · linha {d.LineNumber}\n{d.Message}" : null);
                Cursor = new Cursor(Owner.At(line) is null ? StandardCursorType.Arrow : StandardCursorType.Hand);
            };
            PointerPressed += (_, e) =>
            {
                if (Owner.At(LineAt(e.GetPosition(this).Y)) is { } d)
                {
                    Owner.IconClicked?.Invoke(d);
                    e.Handled = true;
                }
            };
        }

        private static string Kind(DiagnosticSeverity s) => s switch { DiagnosticSeverity.Error => "Erro", DiagnosticSeverity.Warning => "Aviso", _ => "Informação" };

        protected override Size MeasureOverride(Size availableSize) => new(Owner.IconWidth, 0);

        public override void Render(DrawingContext context)
        {
            TextView? view = TextView;
            if (view is null || !view.VisualLinesValid)
            {
                return;
            }

            foreach (VisualLine visual in view.VisualLines)
            {
                if (Owner.At(visual.FirstDocumentLine.LineNumber) is not { } d)
                {
                    continue;
                }

                double top = visual.VisualTop - view.VerticalOffset;
                double h = visual.Height;
                var center = new Point(Owner.IconWidth / 2, top + h / 2);
                double r = Math.Min(6, h / 2 - 2);
                IBrush brush = BrushOf(d.Severity);
                switch (d.Severity)
                {
                    case DiagnosticSeverity.Error:
                        context.DrawEllipse(brush, null, center, r, r);
                        break;
                    case DiagnosticSeverity.Warning:
                        var tri = new StreamGeometry();
                        using (StreamGeometryContext g = tri.Open())
                        {
                            g.BeginFigure(new Point(center.X, center.Y - r), true);
                            g.LineTo(new Point(center.X + r, center.Y + r - 1));
                            g.LineTo(new Point(center.X - r, center.Y + r - 1));
                            g.EndFigure(true);
                        }

                        context.DrawGeometry(brush, null, tri);
                        break;
                    default:
                        context.DrawEllipse(null, new Pen(brush, 1.5), center, r, r);
                        var text = new FormattedText("i", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                            new Typeface(Typeface.Default.FontFamily, FontStyle.Normal, FontWeight.Bold), r * 1.3, brush);
                        context.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
                        break;
                }
            }
        }
    }

    internal sealed class NumberMargin : RowMargin
    {
        public NumberMargin(ProblemMarks owner) : base(owner)
        {
        }

        private Typeface Face => new(Owner.Editor.FontFamily);

        private IBrush Normal => Owner.Editor.LineNumbersForeground ?? Brushes.Gray;

        protected override Size MeasureOverride(Size availableSize)
        {
            int digits = Math.Max(3, (Owner.Editor.Document?.LineCount ?? 1).ToString(CultureInfo.InvariantCulture).Length);
            var sample = new FormattedText(new string('9', digits), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Owner.Editor.FontSize, Normal);
            return new Size(sample.Width + 6, 0);
        }

        public override void Render(DrawingContext context)
        {
            TextView? view = TextView;
            if (view is null || !view.VisualLinesValid)
            {
                return;
            }

            foreach (VisualLine visual in view.VisualLines)
            {
                int number = visual.FirstDocumentLine.LineNumber;
                ParseDiagnostic? d = Owner.At(number);
                var face = d is null ? Face : new Typeface(Owner.Editor.FontFamily, FontStyle.Normal, FontWeight.Bold);
                var text = new FormattedText(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    face, Owner.Editor.FontSize, d is null ? Normal : BrushOf(d.Severity));
                double top = visual.VisualTop - view.VerticalOffset;
                context.DrawText(text, new Point(Bounds.Width - text.Width - 2, top + (visual.Height - text.Height) / 2));
            }
        }
    }

    internal sealed class GapMargin : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(TextGap, 0);
    }
}
