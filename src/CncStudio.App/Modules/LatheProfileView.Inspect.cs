using System.Globalization;
using Avalonia;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>CAM-GEOM-01: cotas de desenho técnico do Inspecionar e os nomes das linhas da operação. Só desenho.</summary>
public sealed partial class LatheProfileView
{
    private static readonly Color CotaColor = Color.Parse("#9CCBFF");
    private static readonly IBrush CotaBrush = new SolidColorBrush(CotaColor);
    private static readonly IPen CotaPen = new Pen(CotaBrush, 1);
    private static readonly IPen CotaGuide = new Pen(new SolidColorBrush(CotaColor, 0.55), 1);
    private static readonly IPen MeasuredPen = new Pen(CamColors.SelectBrush, 5, lineCap: PenLineCap.Round);
    private static readonly IBrush CotaBack = new SolidColorBrush(Color.FromArgb(0xE6, 0x13, 0x17, 0x1D));
    private static readonly IBrush GapBack = new SolidColorBrush(Color.FromArgb(0xF2, 0x1F, 0x3A, 0x57));

    private IReadOnlyList<LatheGeoItem> _cotas = [];
    private (LatheGeoItem A, LatheGeoItem B)? _gap;
    private IReadOnlyList<LatheGeoItem> _named = [];

    private double _legendHeight = 28;
    private bool _inspecting;

    /// <summary>Altura da legenda (muda com o que há no desenho): as etiquetas da vista ficam embaixo dela.</summary>
    public event Action<double>? LegendResized;

    /// <summary>Inspecionar ligado: guarda lugar para as cotas em cima da peça.</summary>
    public bool Inspecting
    {
        get => _inspecting;
        set
        {
            _inspecting = value;
            InvalidateVisual();
        }
    }

    /// <summary>Trechos com cota e o par da distância (Shift + clique).</summary>
    public void SetCotas(IReadOnlyList<LatheGeoItem> items, (LatheGeoItem A, LatheGeoItem B)? gap)
    {
        (_cotas, _gap) = (items, gap);
        InvalidateVisual();
    }

    /// <summary>Linhas da operação escolhida, com o nome ao lado ("Ø44", "Ressalto Z −16").</summary>
    public void SetNames(IReadOnlyList<LatheGeoItem> items)
    {
        _named = items;
        InvalidateVisual();
    }

    private void DrawInspect(DrawingContext context, Func<Point2, Point> map)
    {
        if (_named.Count <= 6)
        {
            foreach (LatheGeoItem item in _named.Except(_cotas).Where(i => i.Line is not null))
            {
                Point m = Middle(item.Line!.Value, map);
                string text = item.Shape == LatheGeoShape.Face ? $"{item.Name.Split(" Ø")[0]} {item.ZText}" : item.Shape == LatheGeoShape.Cylinder ? item.Name : LatheInspect.ShortText(item) ?? item.Name;
                Label(context, text, item.Shape == LatheGeoShape.Face ? new Point(m.X + 8, m.Y - 7) : new Point(m.X, m.Y + (Inside(item) ? 6 : -20)), Limit, center: item.Shape != LatheGeoShape.Face);
            }
        }

        double axisY = map(default).Y;
        // com a distância na tela, só ela: as outras cotas voltam no próximo clique
        IReadOnlyList<LatheGeoItem> cotas = _gap is { } two ? [two.A, two.B] : _cotas;
        foreach (LatheGeoItem item in cotas.Where(i => i.Line is not null))
        {
            Segment2 s = item.Line!.Value;
            context.DrawGeometry(null, MeasuredPen, Poly([.. s.Sample(0.05).Select(map)], false));
        }

        foreach (LatheGeoItem item in cotas.Where(i => _gap is null && i.Line is not null))
        {
            Segment2 s = item.Line!.Value;
            Point a = map(s.Start), b = map(s.End);
            switch (item.Shape)
            {
                case LatheGeoShape.Cylinder:
                    LengthCota(context, a, b, Inside(item) ? Math.Max(a.Y, b.Y) + 22 : Math.Min(a.Y, b.Y) - 24, Fmt(item.ZFront - item.ZBack), CotaBack);
                    DiameterCota(context, b.X + ((a.X - b.X) * (Inside(item) ? 0.7 : 0.3)), a.Y, axisY, "Ø" + Fmt(item.Diameter));
                    break;
                case LatheGeoShape.Face:
                    // fora do material, à frente da face; perto da borda da tela, para o outro lado
                    double side = a.X + 70 > Bounds.Width ? -1 : 1, x = a.X + (side * 26);
                    foreach (Point end in new[] { a, b }.OrderBy(p => p.Y).Where(p => axisY - p.Y > 1 && !cotas.Any(i => i.Shape == LatheGeoShape.Cylinder && Math.Abs(map(new Point2(0, i.Diameter / 2)).Y - p.Y) < 0.5)))
                    {
                        context.DrawLine(CotaGuide, new Point(a.X + (side * 4), end.Y), new Point(x + (side * 4), end.Y));
                        DiameterCota(context, x, end.Y, axisY, "Ø" + Fmt(2 * (end == a ? s.Start.Y : s.End.Y)));
                        x += side * 24;
                    }

                    Tag(context, item.ZText, new Point(a.X, Math.Min(a.Y, b.Y) - 12), CotaBack);
                    break;
                case LatheGeoShape.Cone:
                    LengthCota(context, a, b, Inside(item) ? Math.Max(a.Y, b.Y) + 22 : Math.Min(a.Y, b.Y) - 24, Fmt(item.ZFront - item.ZBack), CotaBack);
                    AngleCota(context, a, b, LatheInspect.ShortText(item)!);
                    break;
                default:
                    Point m = Middle(s, map);
                    double way = m.X + 110 > Bounds.Width ? -1 : 1;
                    var tip = new Point(m.X + (way * 34), m.Y + ((Inside(item) ? 30 : -30) * (way > 0 ? 1 : 1.7)));
                    context.DrawLine(CotaPen, m, tip);
                    Arrow(context, m, new Vector(tip.X - m.X, tip.Y - m.Y));
                    context.DrawLine(CotaPen, tip, new Point(tip.X + (way * 6), tip.Y));
                    Tag(context, LatheInspect.ShortText(item) ?? item.Name, new Point(tip.X + (way * (way > 0 ? 6 : 26)), tip.Y), CotaBack, left: way > 0);
                    break;
            }
        }

        if (_gap is { } pair && LatheInspect.Gap(pair.A, pair.B) is { } gap)
        {
            Point a = Middle(pair.A.Line!.Value, map), b = Middle(pair.B.Line!.Value, map);
            if (gap.AlongZ)
            {
                LengthCota(context, a, b, (a.Y + b.Y) / 2, Fmt(gap.Value), GapBack);
            }
            else
            {
                double x = (a.X + b.X) / 2;
                context.DrawLine(CotaGuide, a, new Point(x, a.Y));
                context.DrawLine(CotaGuide, b, new Point(x, b.Y));
                context.DrawLine(CotaPen, new Point(x, a.Y), new Point(x, b.Y));
                Arrow(context, new Point(x, a.Y), new Vector(0, b.Y - a.Y));
                Arrow(context, new Point(x, b.Y), new Vector(0, a.Y - b.Y));
                Tag(context, Fmt(gap.Value), new Point(x, (a.Y + b.Y) / 2), GapBack);
            }
        }
    }

    private static bool Inside(LatheGeoItem item) => item.Contour == LatheContourKind.Bore;

    private static Point Middle(Segment2 s, Func<Point2, Point> map)
    {
        List<Point2> points = [.. s.Sample(0.02)];
        return map(points.Count > 2 ? points[points.Count / 2] : s.Start + ((s.End - s.Start) * 0.5));
    }

    /// <summary>Cota deitada, com as linhas de chamada saindo das pontas; sem espaço, as setas vão por fora.</summary>
    private static void LengthCota(DrawingContext context, Point a, Point b, double y, string text, IBrush back)
    {
        (Point left, Point right) = a.X <= b.X ? (a, b) : (b, a);
        foreach (Point p in new[] { left, right })
        {
            context.DrawLine(CotaGuide, new Point(p.X, p.Y + (Math.Sign(y - p.Y) * 4)), new Point(p.X, y + (Math.Sign(y - p.Y) * 5)));
        }

        bool tight = right.X - left.X < 46;
        double over = tight ? 14 : 0;
        context.DrawLine(CotaPen, new Point(left.X - over, y), new Point(right.X + over, y));
        Arrow(context, new Point(left.X, y), new Vector(tight ? -1 : 1, 0));
        Arrow(context, new Point(right.X, y), new Vector(tight ? 1 : -1, 0));
        Tag(context, text, tight ? new Point(right.X + over, y) : new Point((left.X + right.X) / 2, y), back, left: tight);
    }

    /// <summary>Cota de Ø: da linha até passar o eixo (a outra metade é espelhada), com o texto girado.</summary>
    private static void DiameterCota(DrawingContext context, double x, double y, double axisY, string text)
    {
        context.DrawLine(CotaPen, new Point(x, y), new Point(x, axisY + 12));
        Arrow(context, new Point(x, y), new Vector(0, axisY - y));
        using (context.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(x, (y + axisY) / 2)))
        {
            Tag(context, text, default, CotaBack);
        }
    }

    /// <summary>Ângulo entre o cone e o eixo, na ponta mais perto do eixo.</summary>
    private static void AngleCota(DrawingContext context, Point a, Point b, string text)
    {
        (Point low, Point high) = a.Y >= b.Y ? (a, b) : (b, a);
        double run = Math.Abs(high.X - low.X), radius = Math.Clamp(run * 0.6, 18, 60), way = Math.Sign(high.X - low.X), angle = Math.Atan2(low.Y - high.Y, run);
        context.DrawLine(CotaGuide, low, new Point(low.X + (way * (radius + 12)), low.Y));
        context.DrawGeometry(null, CotaPen, Poly([.. Enumerable.Range(0, 13).Select(k => new Point(low.X + (way * radius * Math.Cos(angle * k / 12)), low.Y - (radius * Math.Sin(angle * k / 12))))], false));
        Tag(context, text, new Point(low.X + (way * (radius + 26)), low.Y + 2), CotaBack);
    }

    private static void Arrow(DrawingContext context, Point tip, Vector way)
    {
        double length = Math.Sqrt((way.X * way.X) + (way.Y * way.Y));
        if (length < 1e-6)
        {
            return;
        }

        Vector u = way / length, n = new(-u.Y, u.X);
        context.DrawGeometry(CotaBrush, null, Poly([tip, tip + (u * 8) + (n * 2.6), tip + (u * 8) - (n * 2.6)], true));
    }

    private static void Tag(DrawingContext context, string text, Point at, IBrush back, bool left = false)
    {
        var ft = new FormattedText(text, CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight, Font, 11.5, CotaBrush);
        var box = new Rect(left ? at.X : at.X - (ft.Width / 2) - 4, at.Y - (ft.Height / 2) - 1, ft.Width + 8, ft.Height + 2);
        context.DrawRectangle(back, null, box, 3, 3);
        context.DrawText(ft, new Point(box.X + 4, box.Y + 1));
    }
}
