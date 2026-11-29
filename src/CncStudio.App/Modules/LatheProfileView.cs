using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>TORNO-PERFIL-01: o que a operação escolhida mostra no desenho (trechos, limites de Z e área de corte).</summary>
public sealed record LatheProfileSelection(LatheContourKind Kind, int From, int To, double? ZFront, double? ZBack, IReadOnlyList<Point2>? Area);

/// <summary>
/// TORNO-PERFIL-01: meia seção do torno como as telas Torno-Trabalho e Torno-Operacao do quadro: contorno de fora (azul), furo
/// (verde), face (lilás), bruto tracejado; percursos das outras operações apagados e o da escolhida em destaque; trechos escolhidos
/// em laranja grosso com início e fim, limites de Z tracejados e a área de corte em laranja claro. Clique num trecho = SegmentClicked.
/// </summary>
public sealed class LatheProfileView : Control
{
    private static readonly Color Outside = Color.Parse("#4C9BE8");
    private static readonly Color Bore = Color.Parse("#6CC28A");
    private static readonly Color Face = Color.Parse("#C792EA");
    private static readonly Color Stock = Color.Parse("#8A939E");
    private static readonly Color Chosen = Color.Parse("#F08A24");
    private static readonly Color Limit = Color.Parse("#F5B26B");
    private static readonly IPen AxisPen = new Pen(new SolidColorBrush(Color.Parse("#8A939E")), 1, new DashStyle([10, 4, 2, 4], 0));
    private static readonly IPen StockPen = new Pen(new SolidColorBrush(Stock), 1, new DashStyle([6, 4], 0));
    private static readonly IPen FadedPen = new Pen(new SolidColorBrush(Color.Parse("#FFB347"), 0.3), 1.1);
    private static readonly IPen ActivePen = new Pen(new SolidColorBrush(Color.Parse("#FFB347")), 1.5);
    private static readonly IPen ChosenPen = new Pen(new SolidColorBrush(Chosen), 4);
    private static readonly IPen LimitPen = new Pen(new SolidColorBrush(Limit), 1, new DashStyle([4, 4], 0));
    private static readonly IBrush AreaBrush = new SolidColorBrush(Chosen, 0.18);
    private static readonly Typeface Font = new("Inter");

    private LatheProfile? _outside, _bore, _face;
    private double? _stockR, _stockFront, _stockBack;
    private IReadOnlyList<List<Point2>> _faded = [], _active = [];
    private LatheProfileSelection? _sel;
    private double _minX, _minY, _scale, _ox, _oy;
    private bool _mapped;

    /// <summary>Clique perto de um trecho do contorno de fora ou do furo: o contorno e o número do trecho (de 1 em diante).</summary>
    public event EventHandler<(LatheContourKind Kind, int Number)>? SegmentClicked;

    public LatheProfileView()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void Set(LatheProfile? outside, LatheProfile? bore, LatheProfile? face, LatheJobStock? stock, IReadOnlyList<List<Point2>> fadedPaths, IReadOnlyList<List<Point2>> activePaths, LatheProfileSelection? sel)
    {
        (_outside, _bore, _face, _faded, _active, _sel) = (outside, bore, face, fadedPaths, activePaths, sel);
        _stockR = stock?.Diameter / 2;
        _stockFront = stock?.FaceZ ?? outside?.Start.X;
        _stockBack = stock?.Length is { } len && _stockFront is { } f ? f - len : outside?.End.X;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!_mapped || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        Point at = e.GetPosition(this);
        var world = new Point2(_minX + ((at.X - _ox) / _scale), _minY + ((Bounds.Height - _oy - at.Y) / _scale));
        double best = 8 / _scale;
        (LatheContourKind Kind, int Number)? hit = null;
        foreach ((LatheContourKind kind, LatheProfile? p) in new[] { (LatheContourKind.Outside, _outside), (LatheContourKind.Bore, _bore) })
        {
            if (p is null)
            {
                continue;
            }

            for (int i = 0; i < p.Segments.Count; i++)
            {
                double d = p.Segments[i].Sample(0.02).Min(q => q.DistanceTo(world));
                if (d < best)
                {
                    best = d;
                    hit = (kind, i + 1);
                }
            }
        }

        if (hit is { } h)
        {
            SegmentClicked?.Invoke(this, h);
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _mapped = false;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var pts = new List<Point2>();
        foreach (LatheProfile? p in new[] { _outside, _bore, _face })
        {
            if (p is not null)
            {
                pts.AddRange(p.Segments.SelectMany(s => s.Sample(0.05)));
            }
        }

        pts.AddRange(_faded.SelectMany(l => l));
        if (_stockR is { } sr && _stockFront is { } sf && _stockBack is { } sb)
        {
            pts.Add(new Point2(sf, sr));
            pts.Add(new Point2(sb, sr));
        }

        if (pts.Count == 0)
        {
            return;
        }

        pts.Add(new Point2(pts.Max(p => p.X), 0));
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = Math.Min(0, pts.Min(p => p.Y)), maxY = pts.Max(p => p.Y);
        double w = Math.Max(maxX - minX, 1e-6), h = Math.Max(maxY - minY, 1e-6);
        const double margin = 40;
        double scale = Math.Min((Bounds.Width - (2 * margin)) / w, (Bounds.Height - (2 * margin)) / h);
        if (scale <= 0 || double.IsNaN(scale) || double.IsInfinity(scale))
        {
            return;
        }

        double ox = (Bounds.Width - (w * scale)) / 2, oy = (Bounds.Height - (h * scale)) / 2;
        (_minX, _minY, _scale, _ox, _oy, _mapped) = (minX, minY, scale, ox, oy, true);
        Point Map(Point2 p) => new(ox + ((p.X - minX) * scale), Bounds.Height - oy - ((p.Y - minY) * scale));

        // eixo (linha de centro)
        Point a0 = Map(new Point2(minX, 0)), a1 = Map(new Point2(maxX, 0));
        context.DrawLine(AxisPen, new Point(a0.X - 16, a0.Y), new Point(a1.X + 16, a1.Y));

        // área de corte (embaixo de tudo)
        if (_sel?.Area is { Count: > 2 } area)
        {
            context.DrawGeometry(AreaBrush, null, Poly([.. area.Select(Map)], true));
        }

        if (_stockR is { } r && _stockFront is { } front && _stockBack is { } back)
        {
            context.DrawGeometry(null, StockPen, Poly([Map(new Point2(front, 0)), Map(new Point2(front, r)), Map(new Point2(back, r)), Map(new Point2(back, 0))], false));
        }

        // peça cheia em cinza entre o furo (ou o eixo) e o contorno de fora
        if (_outside is { } o)
        {
            var body = o.Segments.SelectMany(s => s.Sample(0.05)).ToList();
            body.Add(new Point2(o.End.X, 0));
            body.Add(new Point2(o.Start.X, 0));
            context.DrawGeometry(new SolidColorBrush(Color.Parse("#3A4048")), null, Poly([.. body.Select(Map)], true));
            if (_bore is { } bo)
            {
                var hole = bo.Segments.SelectMany(s => s.Sample(0.05)).ToList();
                hole.Add(new Point2(bo.End.X, 0));
                hole.Add(new Point2(bo.Start.X, 0));
                context.DrawGeometry(new SolidColorBrush(Color.Parse("#24272D")), null, Poly([.. hole.Select(Map)], true));
            }
        }

        foreach (List<Point2> line in _faded)
        {
            context.DrawGeometry(null, FadedPen, Poly([.. line.Select(Map)], false));
        }

        DrawContour(context, _outside, Outside, Map);
        DrawContour(context, _bore, Bore, Map);
        DrawContour(context, _face, Face, Map);

        foreach (List<Point2> line in _active)
        {
            context.DrawGeometry(null, ActivePen, Poly([.. line.Select(Map)], false));
        }

        if (_sel is { } sel && (sel.Kind == LatheContourKind.Bore ? _bore : _outside) is { } c && sel.From >= 1 && sel.To <= c.Segments.Count && sel.From <= sel.To)
        {
            var chosen = c.Segments.Skip(sel.From - 1).Take(sel.To - sel.From + 1).SelectMany(s => s.Sample(0.05)).ToList();
            context.DrawGeometry(null, ChosenPen, Poly([.. chosen.Select(Map)], false));
            Dot(context, Map(chosen[0]), "início");
            Dot(context, Map(chosen[^1]), "fim");
            foreach ((double? z, string name) in new[] { (sel.ZFront, "Z frente"), (sel.ZBack, "Z trás") })
            {
                if (z is { } zv)
                {
                    Point top = Map(new Point2(zv, maxY)), bottom = Map(new Point2(zv, 0));
                    context.DrawLine(LimitPen, new Point(top.X, top.Y - 18), bottom);
                    Label(context, $"{name} {Fmt(zv)}", new Point(top.X, top.Y - 34), Limit, center: true);
                }
            }
        }

        // legenda no canto de cima, à esquerda (à direita fica o botão 3D)
        double y = 10;
        foreach ((string text, Color color, bool show) in new[] { ("contorno de fora", Outside, _outside is not null), ("furo", Bore, _bore is not null), ("face", Face, _face is not null), ("bruto (barra)", Stock, _stockR is not null) })
        {
            if (!show)
            {
                continue;
            }

            context.FillRectangle(new SolidColorBrush(color), new Rect(12, y + 3, 10, 10), 2);
            Label(context, text, new Point(28, y), Color.Parse("#C3C8CE"));
            y += 18;
        }
    }

    private static void DrawContour(DrawingContext context, LatheProfile? p, Color color, Func<Point2, Point> map)
    {
        if (p is null)
        {
            return;
        }

        var pen = new Pen(new SolidColorBrush(color), 2.5);
        context.DrawGeometry(null, pen, Poly([.. p.Segments.SelectMany(s => s.Sample(0.05)).Select(map)], false));
    }

    private static void Dot(DrawingContext context, Point at, string text)
    {
        context.DrawEllipse(new SolidColorBrush(Chosen), null, at, 6, 6);
        Label(context, text, new Point(at.X, at.Y - 24), Limit, center: true);
    }

    private static void Label(DrawingContext context, string text, Point at, Color color, bool center = false)
    {
        var ft = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight, Font, 11, new SolidColorBrush(color));
        context.DrawText(ft, center ? new Point(at.X - (ft.Width / 2), at.Y) : at);
    }

    private static string Fmt(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")).Replace("-", "−", StringComparison.Ordinal);

    private static StreamGeometry Poly(List<Point> points, bool closed)
    {
        var geometry = new StreamGeometry();
        if (points.Count < 2)
        {
            return geometry;
        }

        using (StreamGeometryContext g = geometry.Open())
        {
            g.BeginFigure(points[0], closed);
            for (int i = 1; i < points.Count; i++)
            {
                g.LineTo(points[i]);
            }

            g.EndFigure(closed);
        }

        return geometry;
    }
}
