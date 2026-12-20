using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CncStudio.Core.Scene;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Controls;

/// <summary>
/// Faixa fina em cima da barra de progresso com uma marca em cada troca de ferramenta (na cor da
/// ferramenta). Tocar numa marca avisa por <see cref="MarkClicked"/>, que leva a simulação até ela.
/// As marcas ficam alinhadas com o controle deslizante logo abaixo (mesma margem das pontas).
/// </summary>
public sealed class ToolMarksStrip : Control
{
    /// <summary>Folga das pontas: o controle deslizante reserva metade do botão de cada lado.</summary>
    private const double EdgePadding = 10;

    private IReadOnlyList<ToolChange> _marks = [];
    private Func<ToolChange, double> _positionOf = _ => 0;
    private double? _end;
    private int _hover = -1;

    public ToolMarksStrip()
    {
        Height = 14;
        Cursor = new Cursor(StandardCursorType.Arrow);
    }

    /// <summary>Uma marca foi tocada (o movimento dela está em <see cref="ToolChange.MoveIndex"/>).</summary>
    public event EventHandler<ToolChange>? MarkClicked;

    /// <summary>Raio de toque em volta de cada marca (px): maior no celular, onde o dedo é largo.</summary>
    public double HitRadius { get; set; } = 9;

    /// <summary>
    /// Define as marcas. "positionOf" diz onde cada uma fica na barra, de 0 (início) a 1 (fim): quem usa
    /// a barra por movimentos (desktop) ou por passos (web) escolhe a conta. Com "endPosition" (onde o
    /// último trecho acaba, de 0 a 1), a faixa desenha também o trecho de cada ferramenta na cor dela,
    /// com "T1, T2…" em cima; sem ele, só as marcas (como a web usa).
    /// </summary>
    public void SetMarks(IReadOnlyList<ToolChange> marks, Func<ToolChange, double> positionOf, double? endPosition = null)
    {
        _marks = marks;
        _positionOf = positionOf;
        _end = endPosition;
        Height = endPosition is null ? 14 : 22;
        _hover = -1;
        ToolTip.SetTip(this, null);
        InvalidateVisual();
    }

    private double XOf(ToolChange mark) => XAt(_positionOf(mark));

    private double XAt(double position) =>
        EdgePadding + Math.Max(0, Bounds.Width - 2 * EdgePadding) * Math.Clamp(position, 0, 1);

    private static IBrush BrushOf(int tool)
    {
        uint rgb = ScenePalette.ToolColors[(Math.Max(1, tool) - 1) % ScenePalette.ToolColors.Count];
        return new SolidColorBrush(Color.FromUInt32(0xFF000000 | rgb));
    }

    private int NearestMark(double x)
    {
        int best = -1;
        double bestDistance = HitRadius;
        for (int i = 0; i < _marks.Count; i++)
        {
            double distance = Math.Abs(XOf(_marks[i]) - x);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_end is { } end)
        {
            // Trecho de cada ferramenta: da sua troca até a próxima (o último vai até o fim do programa)
            for (int i = 0; i < _marks.Count; i++)
            {
                double x0 = XOf(_marks[i]);
                double x1 = i + 1 < _marks.Count ? XOf(_marks[i + 1]) : XAt(end);
                if (x1 - x0 < 1)
                {
                    continue;
                }

                IBrush segment = BrushOf(_marks[i].Tool);
                context.FillRectangle(segment, new Rect(x0, Bounds.Height - 4, x1 - x0 - 1, 3));
                var label = new FormattedText("T" + _marks[i].Tool, System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Typeface.Default, 10, segment);
                if (x1 - x0 >= label.Width + 10)
                {
                    context.DrawText(label, new Point(x0 + 6, 1));
                }
            }
        }

        for (int i = 0; i < _marks.Count; i++)
        {
            ToolChange mark = _marks[i];
            IBrush brush = BrushOf(mark.Tool);
            double x = XOf(mark);
            double top = i == _hover ? 1 : 3;

            // Triângulo apontando para baixo (para o ponto da barra) com a haste fina
            var triangle = new StreamGeometry();
            using (StreamGeometryContext g = triangle.Open())
            {
                g.BeginFigure(new Point(x - 4.5, top), isFilled: true);
                g.LineTo(new Point(x + 4.5, top));
                g.LineTo(new Point(x, top + 8));
                g.EndFigure(isClosed: true);
            }

            context.DrawGeometry(brush, null, triangle);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int hover = NearestMark(e.GetPosition(this).X);
        if (hover == _hover)
        {
            return;
        }

        _hover = hover;
        Cursor = new Cursor(hover >= 0 ? StandardCursorType.Hand : StandardCursorType.Arrow);
        ToolTip.SetTip(this, hover >= 0 ? $"T{_marks[hover].Tool}: ir à troca de ferramenta (linha {_marks[hover].LineNumber})" : null);
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hover >= 0)
        {
            _hover = -1;
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int index = NearestMark(e.GetPosition(this).X);
        if (index >= 0)
        {
            e.Handled = true;
            MarkClicked?.Invoke(this, _marks[index]);
        }
    }
}
