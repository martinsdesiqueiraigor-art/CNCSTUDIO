using System.Globalization;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Cam;

/// <summary>
/// TORNO-RESTO-01: até que ângulo a pastilha desce num rebaixo, rumo à placa. <see cref="Degrees"/> = 180° − κ − ε − <see cref="LatheReach.Margin"/>
/// (κ = ângulo de posição do suporte, ε = ângulo da ponta da pastilha), entre 0 e 90.
/// </summary>
public sealed record LatheReachAngle(double Degrees, double Kappa, double Epsilon, string Insert, string Holder)
{
    /// <summary>"30° (DCMT 55°, suporte 93°)".</summary>
    public string Describe() =>
        $"{LatheReach.N(Degrees)}° ({Insert} {LatheReach.N(Epsilon)}°, suporte {(Holder.Length > 0 ? Holder + " " : "")}{LatheReach.N(Kappa)}°)";
}

/// <summary>Faixa de resto: o que fica entre o caminho possível (envelope) e o perfil. <see cref="Polygon"/> em (Z, raio), fechado.</summary>
public sealed record LatheRestArea(double ZFront, double ZBack, double Area, IReadOnlyList<Point2> Polygon);

/// <summary>Envelope (o caminho que a pastilha consegue fazer) e as faixas de resto.</summary>
public sealed record LatheReachResult(LatheProfile Envelope, IReadOnlyList<LatheRestArea> Rest)
{
    public bool HasRest => Rest.Count > 0;
}

/// <summary>
/// TORNO-RESTO-01: alcance da pastilha num rebaixo. Rumo à placa (Z diminuindo), a ponta desce no máximo o ângulo de
/// <see cref="MaxAngle"/>: onde o perfil desce mais íngreme, o caminho segue em reta até encontrar o perfil de novo; a área entre os
/// dois é o resto. Subir (ressalto) a aresta da frente faz em qualquer ângulo. No interno "descer" é o raio crescer.
/// </summary>
public static class LatheReach
{
    /// <summary>Folga de segurança (graus) entre a aresta de trás e a peça.</summary>
    public const double Margin = 2;

    /// <summary>Resto menor que isto (mm²) não conta (erro do arredondamento dos arcos).</summary>
    public const double MinArea = 0.01;

    private const double Eps = 1e-6;
    private const double SampleTolerance = 0.002;
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    internal static string N(double v) => v.ToString("0.#", Br);

    /// <summary>
    /// Ângulo máximo de descida da ferramenta. κ vem do ângulo de posição do cadastro ou do código do suporte; ε do código ISO da
    /// pastilha. Null quando falta um dos dois ou a pastilha é redonda (nada suposto: "alcance não conferido").
    /// </summary>
    public static LatheReachAngle? MaxAngle(LatheTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (InsertIso.Parse(tool.IsoCode?.Replace(" ", "", StringComparison.Ordinal)) is not { Shape: not 'R' } iso)
        {
            return null;
        }

        double? kappa = tool.LeadAngle ?? InsertIso.HolderApproach(tool.HolderCode);
        if (kappa is not { } k)
        {
            return null;
        }

        double deg = Math.Clamp(180 - k - iso.NoseAngle - Margin, 0, 90);
        string holder = tool.LeadAngle is null
            ? System.Text.RegularExpressions.Regex.Match((tool.HolderCode ?? "").ToUpperInvariant(), "[A-Z][CDKRSTVW][A-Z][A-Z][RLN]").Value
            : "";
        return new LatheReachAngle(deg, k, iso.NoseAngle, iso.Code.Length >= 4 ? iso.Code[..4] : iso.Code, holder);
    }

    /// <summary>
    /// Envelope do perfil para a pastilha que desce até <paramref name="degrees"/> e as faixas de resto. Sem resto, o envelope é o
    /// próprio perfil (os mesmos trechos).
    /// </summary>
    public static LatheReachResult Envelope(LatheProfile profile, double degrees, bool isInternal)
    {
        ArgumentNullException.ThrowIfNull(profile);
        double s = isInternal ? -1 : 1; // trabalha com s·raio: "descer" = s·raio diminuir
        double slope = degrees >= 90 - Eps ? double.PositiveInfinity : Math.Tan(degrees * Math.PI / 180);
        if (double.IsPositiveInfinity(slope))
        {
            return new LatheReachResult(profile, []);
        }

        IReadOnlyList<Segment2> segs = profile.Segments;
        var output = new List<Segment2>();
        var rest = new List<LatheRestArea>();

        // ponto da partida (onde o caminho deixa o perfil) e os pontos do perfil cobertos pela reta, para a área
        Point2? anchor = null;
        var under = new List<Point2>();
        int i = 0;
        Point2 cursor = segs[0].Start; // início do pedaço do trecho atual que ainda não foi para a saída
        while (i < segs.Count)
        {
            Segment2 seg = segs[i];
            List<Point2> pts = [.. seg.Sample(SampleTolerance)];
            int startK = FirstAfter(pts, cursor);
            bool restarted = false;
            for (int k = startK; k < pts.Count; k++)
            {
                Point2 q = k == startK ? cursor : pts[k - 1], p = pts[k];
                if (q.DistanceTo(p) < 1e-12)
                {
                    continue;
                }

                if (anchor is null)
                {
                    double dz = q.X - p.X, drop = s * (q.Y - p.Y);
                    if (drop > Eps && drop > (slope * dz) + Eps)
                    {
                        // parte em q: o pedaço do trecho até q fica, a reta começa em q
                        AddPiece(output, seg, cursor, q);
                        anchor = q;
                        under.Clear();
                        under.Add(q);
                        under.Add(p);
                        cursor = q;
                    }

                    continue;
                }

                Point2 a = anchor.Value;
                double lineAt(double z) => (s * a.Y) - (slope * (a.X - z));
                double fq = (s * q.Y) - lineAt(q.X), fp = (s * p.Y) - lineAt(p.X);
                if (fp >= -Eps)
                {
                    // volta ao perfil entre q e p
                    double t = Math.Abs(fp - fq) < 1e-15 ? 1 : fq / (fq - fp);
                    t = Math.Clamp(t, 0, 1);
                    var hit = new Point2(q.X + (t * (p.X - q.X)), q.Y + (t * (p.Y - q.Y)));
                    Point2 onProfile = ProjectOnSegment(seg, hit);
                    under.Add(onProfile);
                    output.Add(Segment2.Line(a, onProfile));
                    AddRest(rest, under);
                    anchor = null;
                    under.Clear();
                    cursor = onProfile;
                    restarted = true;
                    break;
                }

                under.Add(p);
            }

            if (restarted)
            {
                continue; // o mesmo trecho segue do ponto de volta
            }

            if (anchor is null)
            {
                AddPiece(output, seg, cursor, seg.End);
            }

            i++;
            if (i < segs.Count)
            {
                cursor = segs[i].Start;
            }
        }

        if (anchor is { } open)
        {
            // o perfil termina ainda abaixo da reta: a reta vai até o Z do fim
            Point2 end = segs[^1].End;
            var lineEnd = new Point2(end.X, s * ((s * open.Y) - (slope * (open.X - end.X))));
            if (open.DistanceTo(lineEnd) > Eps)
            {
                output.Add(Segment2.Line(open, lineEnd));
            }

            under.Add(lineEnd);
            AddRest(rest, under);
        }

        rest.RemoveAll(r => r.Area < MinArea);
        if (rest.Count == 0)
        {
            return new LatheReachResult(profile, []);
        }

        return new LatheReachResult(new LatheProfile(Merge(output)), rest);
    }

    /// <summary>Faixas de resto dentro de [<paramref name="zBack"/>, <paramref name="zFront"/>] (pedaço da operação).</summary>
    public static IReadOnlyList<LatheRestArea> Within(IReadOnlyList<LatheRestArea> rest, double zFront, double zBack) =>
        [.. rest.Where(r => r.ZBack < zFront - Eps && r.ZFront > zBack + Eps)];

    /// <summary>"Z−20 a Z−28,7 (25,6 mm²)" de uma ou mais faixas.</summary>
    public static string Describe(IReadOnlyList<LatheRestArea> rest) =>
        string.Join("; ", rest.Select(r => $"Z{Z(r.ZFront)} a Z{Z(r.ZBack)} ({r.Area.ToString("0.#", Br)} mm²)"));

    internal static string Z(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.#", Br);

    private static int FirstAfter(List<Point2> pts, Point2 cursor)
    {
        if (pts[0].DistanceTo(cursor) < 1e-9)
        {
            return 1;
        }

        // o cursor está no meio do trecho (volta ao perfil): segue do primeiro ponto depois dele, rumo à placa
        for (int k = 1; k < pts.Count; k++)
        {
            if (pts[k].X < cursor.X - 1e-9 || (Math.Abs(pts[k].X - cursor.X) < 1e-9 && pts[k].DistanceTo(cursor) > 1e-9 && k == pts.Count - 1))
            {
                return k;
            }
        }

        return pts.Count;
    }

    private static void AddPiece(List<Segment2> output, Segment2 seg, Point2 from, Point2 to)
    {
        if (from.DistanceTo(to) < 1e-9)
        {
            return;
        }

        output.Add(seg.IsArc ? Segment2.Arc(from, to, seg.Center, seg.Ccw) : Segment2.Line(from, to));
    }

    private static Point2 ProjectOnSegment(Segment2 seg, Point2 p)
    {
        if (!seg.IsArc)
        {
            Point2 d = seg.End - seg.Start;
            double len2 = d.Dot(d);
            if (len2 < 1e-18)
            {
                return seg.Start;
            }

            double t = Math.Clamp((p - seg.Start).Dot(d) / len2, 0, 1);
            return seg.Start + (d * t);
        }

        Point2 v = (p - seg.Center).Normalized();
        return seg.Center + (v * seg.Radius);
    }

    private static void AddRest(List<LatheRestArea> rest, List<Point2> under)
    {
        // polígono: perfil de anchor até o fim (under) e volta pela reta (fim → anchor)
        var poly = new List<Point2>(under);
        double area = 0;
        for (int k = 0; k < poly.Count; k++)
        {
            Point2 a = poly[k], b = poly[(k + 1) % poly.Count];
            area += a.Cross(b);
        }

        area = Math.Abs(area) / 2;
        double zFront = poly.Max(p => p.X), zBack = poly.Min(p => p.X);
        rest.Add(new LatheRestArea(zFront, zBack, area, poly));
    }

    /// <summary>Junta retas seguidas e colineares (a reta do envelope pode nascer em pedaços).</summary>
    private static List<Segment2> Merge(List<Segment2> segs)
    {
        var list = new List<Segment2>();
        foreach (Segment2 g in segs.Where(g => g.Start.DistanceTo(g.End) > 1e-9))
        {
            if (list.Count > 0 && !g.IsArc && !list[^1].IsArc)
            {
                Segment2 prev = list[^1];
                Point2 d1 = prev.End - prev.Start, d2 = g.End - g.Start;
                if (Math.Abs(d1.Cross(d2)) < 1e-9 * d1.Length * d2.Length && d1.Dot(d2) > 0)
                {
                    list[^1] = Segment2.Line(prev.Start, g.End);
                    continue;
                }
            }

            list.Add(g);
        }

        return list;
    }
}
