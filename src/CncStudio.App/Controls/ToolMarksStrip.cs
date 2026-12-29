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
        Height = (endPosition is null ? 14 : 22) + (_fixtures.Count > 0 ? FixtureRow : 0);
        _hover = -1;
        ToolTip.SetTip(this, null);
        InvalidateVisual();
    }

    /// <summary>CODE-FIXACOES-01: um trecho entre dois M00, de 0 a 1 na barra.</summary>
    public sealed record FixtureSpan(double From, double To, string Text, bool Doubt);

    private const double FixtureRow = 16;
    private IReadOnlyList<FixtureSpan> _fixtures = [];
    private int _currentFixture = -1;

    /// <summary>Linha a mais, em cima das ferramentas, com as fixações do programa e o M00 entre elas (vazio = sem ela).</summary>
    public void SetFixtures(IReadOnlyList<FixtureSpan> fixtures)
    {
        if (fixtures.Count > 0 != _fixtures.Count > 0)
        {
            Height += fixtures.Count > 0 ? FixtureRow : -FixtureRow;
        }

        _fixtures = fixtures;
        _currentFixture = -1;
        InvalidateVisual();
    }

    /// <summary>A fixação em que a simulação está (índice).</summary>
    public int CurrentFixture
    {
        get => _currentFixture;
        set
        {
            if (value != _currentFixture)
            {
                _currentFixture = value;
                InvalidateVisual();
            }
        }
    }

    private static readonly IBrush FixtureBack = new SolidColorBrush(Color.FromRgb(0x21, 0x26, 0x2d)), FixtureText = new SolidColorBrush(Color.FromRgb(0x8b, 0x98, 0xa5));
    private static readonly IBrush CurrentBack = new SolidColorBrush(Color.FromRgb(0x2d, 0x1a, 0x0a)), CurrentText = new SolidColorBrush(Color.FromRgb(0xf5, 0xb2, 0x6b));
    private static readonly IBrush DoubtText = new SolidColorBrush(Color.FromRgb(0xff, 0x7b, 0x72)), StopBrush = new SolidColorBrush(Color.FromRgb(0xe3, 0xb3, 0x41));
    private static readonly IPen CurrentPen = new Pen(new SolidColorBrush(Color.FromRgb(0xf0, 0x8a, 0x24)), 1);

    private static FormattedText Label(string text, IBrush brush, FontWeight weight = FontWeight.Normal) =>
        new(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, weight), 10, brush);

    private void DrawFixtures(DrawingContext context)
    {
        FormattedText stop = Label("M00", Brushes.Black, FontWeight.Bold);
        double half = (stop.Width / 2) + 4;
        for (int i = 0; i < _fixtures.Count; i++)
        {
            FixtureSpan f = _fixtures[i];
            double x0 = XAt(f.From) + (i > 0 ? half + 2 : 0), x1 = XAt(f.To) - (i + 1 < _fixtures.Count ? half + 2 : 0);
            if (x1 - x0 >= 4)
            {
                var box = new Rect(x0, 0.5, x1 - x0, FixtureRow - 3);
                bool current = i == _currentFixture;
                context.DrawRectangle(current ? CurrentBack : FixtureBack, current ? CurrentPen : null, box, 3, 3);
                FormattedText label = Label(f.Text, f.Doubt ? DoubtText : current ? CurrentText : FixtureText);
                label.MaxTextWidth = Math.Max(1, box.Width - 6);
                label.MaxLineCount = 1;
                label.Trimming = TextTrimming.CharacterEllipsis;
                if (box.Width >= 24)
                {
                    context.DrawText(label, new Point(box.X + Math.Max(3, (box.Width - label.Width) / 2), 0.5));
                }
            }

            if (i > 0)
            {
                double x = XAt(f.From);
                context.FillRectangle(StopBrush, new Rect(x - 1, 0, 2, Bounds.Height));
                context.DrawRectangle(StopBrush, null, new Rect(x - half, 0, half * 2, FixtureRow - 2), 3, 3);
                context.DrawText(stop, new Point(x - (stop.Width / 2), 0.5));
            }
        }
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
        double row = _fixtures.Count > 0 ? FixtureRow : 0;
        DrawFixtures(context);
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
                    context.DrawText(label, new Point(x0 + 6, row + 1));
                }
            }
        }

        for (int i = 0; i < _marks.Count; i++)
        {
            ToolChange mark = _marks[i];
            IBrush brush = BrushOf(mark.Tool);
            double x = XOf(mark);
            double top = row + (i == _hover ? 1 : 3);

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
