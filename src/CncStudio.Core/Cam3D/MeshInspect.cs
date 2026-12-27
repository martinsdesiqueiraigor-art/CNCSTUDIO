using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>CAM-GEOM-01, Inspecionar: o que o quadro mostra da geometria clicada.</summary>
/// <param name="Kind">O que é ("Diâmetro externo").</param>
/// <param name="Value">A medida principal ("Ø100 mm").</param>
/// <param name="Lines">As outras medidas, com o nome de cada uma.</param>
public sealed record InspectFacts(string Kind, string Value, IReadOnlyList<(string Label, string Text)> Lines);

/// <summary>Distância entre duas geometrias paralelas e os pontos da linha que a mostra.</summary>
public sealed record InspectGap(double Value, string What, Point3 A, Point3 B)
{
    public string Text => PartGeometryList.Number(Value) + " mm";
}

/// <summary>CAM-GEOM-01: medidas de faces e arestas da malha. Só confere: nada aqui muda a peça ou o programa.</summary>
public static class MeshInspect
{
    /// <summary>|cosseno| a partir do qual duas direções são paralelas (cerca de 0,8°).</summary>
    private const double Parallel = 0.9999;

    private const double Crossed = 0.014;

    public static InspectFacts Of(PartItem item, MeshFace face)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(face);
        double dx = face.Box.Max.X - face.Box.Min.X, dy = face.Box.Max.Y - face.Box.Min.Y, dz = face.Box.Max.Z - face.Box.Min.Z;
        string kind = item.Name.Split(" Ø")[0].Split(" R")[0];
        var lines = new List<(string, string)>();
        string value;
        if (face.Kind is FaceKind.Hole or FaceKind.Boss)
        {
            value = $"Ø{N(face.Diameter)} mm";
            lines.Add((face.Kind == FaceKind.Hole ? "Profundidade" : "Comprimento", N(face.Depth) + " mm"));
            lines.Add(("Centro", item.Place));
        }
        else if (face.Kind is FaceKind.ConcaveCurve or FaceKind.ConvexCurve)
        {
            value = $"R{N(face.Diameter / 2)} mm";
        }
        else if (face.Kind == FaceKind.Plane)
        {
            double nz = Math.Abs(Unit(face.Normal).Z), long1 = Math.Sqrt((dx * dx) + (dy * dy));
            bool flat = nz > Parallel, wall = nz < Crossed;
            value = flat ? $"{N(dx)} × {N(dy)} mm" : wall ? $"{N(long1)} × {N(dz)} mm" : $"{N(Math.Acos(Math.Min(1, nz)) * 180 / Math.PI)}°";
            kind = flat ? kind.Split(' ')[0] == "Face" ? "Face de baixo" : kind.Split(' ')[0] : wall ? "Parede" : kind;
            if (!flat && !wall)
            {
                lines.Add(("Ângulo com a horizontal", value));
                lines.Add(("Altura", N(dz) + " mm"));
            }
        }
        else
        {
            value = $"{N(dx)} × {N(dy)} × {N(dz)} mm";
        }

        lines.Add(("Z", item.ZText[2..]));
        return new InspectFacts(kind, value, lines);
    }

    public static InspectFacts Of(PartItem item, MeshEdge edge)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(edge);
        string value = edge.Kind switch
        {
            EdgeKind.Circle => $"Ø{N(edge.Diameter)} mm",
            EdgeKind.Arc => $"R{N(edge.Diameter / 2)} mm",
            _ => N(edge.Length) + " mm",
        };
        string kind = edge.Kind switch { EdgeKind.Circle => "Círculo", EdgeKind.Arc => "Arco", EdgeKind.Line => "Reta", _ => edge.Closed ? "Contorno" : "Aresta" };
        var lines = new List<(string, string)>();
        if (edge.Kind is EdgeKind.Circle or EdgeKind.Arc)
        {
            lines.Add(("Centro", $"X {N(edge.Center.X)} · Y {N(edge.Center.Y)}"));
        }

        if (edge.Kind != EdgeKind.Line && edge.Kind != EdgeKind.Circle)
        {
            lines.Add(("Comprimento", N(edge.Length) + " mm"));
        }

        lines.Add(("Z", item.ZText[2..]));
        return new InspectFacts(kind, value, lines);
    }

    /// <summary>Distância entre duas faces; null quando não são paralelas (aí não há uma distância só). <paramref name="at"/>: onde a primeira foi clicada.</summary>
    public static InspectGap? Gap(MeshFace a, Point3 at, MeshFace b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        Point3? axisA = AxisOf(a), axisB = AxisOf(b);
        if (axisA is null && axisB is null)
        {
            if (a.Kind != FaceKind.Plane || b.Kind != FaceKind.Plane)
            {
                return null;
            }

            Point3 n = Unit(a.Normal);
            return Math.Abs(n.Dot(Unit(b.Normal))) < Parallel ? null : Along(at, n, (b.Center - at).Dot(n), "Entre as faces");
        }

        if (axisA is { } u && axisB is { } v)
        {
            if (Math.Abs(u.Dot(v)) < Parallel)
            {
                return null;
            }

            Point3 d = b.Center - a.Center;
            Point3 across = d - Times(u, d.Dot(u));
            double between = Math.Sqrt(across.Dot(across));
            if (between > 0.01)
            {
                return new InspectGap(between, "Entre os eixos", a.Center, a.Center + across);
            }

            // mesmo eixo: a distância é entre as duas paredes
            Point3 r = at - a.Center;
            r = Unit(r - Times(u, r.Dot(u)));
            return Along(at, r, (b.Diameter - a.Diameter) / 2, "Entre os diâmetros, no raio");
        }

        (MeshFace round, Point3 axis, MeshFace flat) = axisA is { } x ? (a, x, b) : (b, axisB!.Value, a);
        if (flat.Kind != FaceKind.Plane)
        {
            return null;
        }

        Point3 normal = Unit(flat.Normal);
        return Math.Abs(normal.Dot(axis)) > Crossed ? null : Along(round.Center, normal, (flat.Center - round.Center).Dot(normal), "Do eixo até a face");
    }

    /// <summary>Distância entre duas arestas: círculos pelo centro, retas paralelas entre si; null no resto.</summary>
    public static InspectGap? Gap(MeshEdge a, MeshEdge b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        bool Round(MeshEdge e) => e.Kind is EdgeKind.Circle or EdgeKind.Arc;
        if (Round(a) && Round(b))
        {
            return new InspectGap(Length(b.Center - a.Center), "Entre os centros", a.Center, b.Center);
        }

        if (a.Kind != EdgeKind.Line || b.Kind != EdgeKind.Line)
        {
            return null;
        }

        Point3 u = Unit(a.Points[^1] - a.Points[0]), v = Unit(b.Points[^1] - b.Points[0]);
        if (Math.Abs(u.Dot(v)) < Parallel)
        {
            return null;
        }

        Point3 d = b.Center - a.Center;
        Point3 across = d - Times(u, d.Dot(u));
        return new InspectGap(Length(across), "Entre as retas", a.Center, a.Center + across);
    }

    private static Point3? AxisOf(MeshFace f) => f.Kind is FaceKind.Hole or FaceKind.Boss && f.Axis is { } a ? Unit(a) : null;

    private static InspectGap Along(Point3 from, Point3 direction, double distance, string what) =>
        new(Math.Abs(distance), what, from, from + Times(direction, distance));

    private static Point3 Times(Point3 p, double k) => new(p.X * k, p.Y * k, p.Z * k);

    private static double Length(Point3 p) => Math.Sqrt(p.Dot(p));

    private static Point3 Unit(Point3 p) => Length(p) is > 1e-12 and var l ? Times(p, 1 / l) : p;

    private static string N(double v) => PartGeometryList.Number(v);
}
