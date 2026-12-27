using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>Grupos da peça na árvore do Trabalho fresa (CAM-GEOM-01), na ordem em que aparecem.</summary>
public enum PartGroup
{
    FloorsAndTops,
    HolesAndBosses,
    CurvesAndChamfers,
    Walls,
    ClosedEdges,
    OpenEdges,
}

/// <summary>Uma face ou aresta da peça com nome e alturas lidas da malha. <paramref name="Id"/> é o de <see cref="MeshFeatures"/>.</summary>
/// <param name="Side">Furo, pino ou círculo com o eixo fora da vertical: a altura mostrada é a do centro.</param>
public sealed record PartItem(GeoKind Kind, int Id, PartGroup Group, string Name, double TopZ, double BottomZ, double CenterZ, double Diameter, bool Side, double X, double Y)
{
    /// <summary>"Z −12", "Z 0 → −40" ou, de lado, a altura do centro.</summary>
    public string ZText => Side ? "Z " + PartGeometryList.Number(CenterZ) : PartGeometryList.Range(TopZ, BottomZ);

    /// <summary>Etiqueta do mouse: "Superfície curva · Z 0 → −10".</summary>
    public string Title => Name + " · " + ZText;

    /// <summary>Onde está, para a linha de dentro de uma linha repetida.</summary>
    public string Place => $"X {PartGeometryList.Number(X)} · Y {PartGeometryList.Number(Y)}";
}

/// <summary>Linha da árvore: uma face ou aresta, ou várias iguais ("4 × Furo Ø9").</summary>
public sealed record PartRow(IReadOnlyList<PartItem> Items)
{
    public PartGroup Group => Items[0].Group;

    public string Name => (Items.Count > 1 ? Items.Count.ToString(CultureInfo.InvariantCulture) + " × " : "") + Items[0].Name;

    public string ZText => Items[0].ZText;
}

/// <summary>
/// CAM-GEOM-01: as faces e arestas da peça, com nome, alturas e grupo, prontas para a árvore e para a etiqueta do mouse. Só leitura da
/// malha: nada aqui muda a peça ou o programa.
/// </summary>
public sealed class PartGeometryList
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>|nz| a partir do qual a face é horizontal, e até o qual é vertical (as medidas do menu da face).</summary>
    private const double Flat = 0.99;

    /// <summary>Quanto a inclinação (nz) pode variar numa face para ela ser um chanfro ou cone, e não uma superfície curva.</summary>
    private const double SlopeSpread = 0.05;

    private readonly Dictionary<int, PartItem> _faces = [];
    private readonly Dictionary<int, PartItem> _edges = [];

    private PartGeometryList(MeshFeatures features)
    {
        double top = features.Mesh.Bounds.Max.Z;
        foreach (MeshFace f in features.Faces)
        {
            _faces[f.Id] = Describe(features, f, top);
        }

        foreach (MeshEdge e in features.Edges)
        {
            _edges[e.Id] = Describe(e);
        }

        Rows = [.. _faces.Values.Concat(_edges.Values)
            .GroupBy(i => (i.Group, i.Name, i.ZText))
            .Select(g => new PartRow([.. g.OrderBy(i => i.Y).ThenBy(i => i.X)]))
            .OrderBy(r => r.Group).ThenBy(Order).ThenByDescending(r => Math.Round(r.Items[0].TopZ, 2))
            .ThenByDescending(r => r.Items.Count).ThenBy(r => r.Items[0].BottomZ).ThenByDescending(r => r.Items[0].Diameter)];
    }

    private const string CurvedName = "Superfície curva";

    /// <summary>A face é uma superfície curva (a inclinação muda nela), e não parede, chanfro, furo ou raio.</summary>
    public static bool IsCurved(MeshFeatures features, MeshFace face) => Name(features, face, face.Box.Max.Z).Name == CurvedName;

    public static PartGeometryList Of(MeshFeatures features) => new(features);

    /// <summary>Linhas na ordem da árvore (por grupo, de cima para baixo na peça).</summary>
    public IReadOnlyList<PartRow> Rows { get; }

    public IReadOnlyList<PartRow> RowsOf(PartGroup group) => [.. Rows.Where(r => r.Group == group)];

    /// <summary>Quantas faces ou arestas há no grupo.</summary>
    public int CountOf(PartGroup group) => Rows.Where(r => r.Group == group).Sum(r => r.Items.Count);

    public PartItem Item(MeshFace face) => _faces[face.Id];

    public PartItem Item(MeshEdge edge) => _edges[edge.Id];

    public static string GroupName(PartGroup group) => group switch
    {
        PartGroup.FloorsAndTops => "Fundos e topos",
        PartGroup.HolesAndBosses => "Furos e pinos",
        PartGroup.CurvesAndChamfers => "Superfícies curvas e chanfros",
        PartGroup.Walls => "Paredes e face de baixo",
        PartGroup.ClosedEdges => "Fechadas",
        _ => "Abertas",
    };

    /// <summary>Número da tela: até duas casas, vírgula e o sinal de menos tipográfico; nunca "−0".</summary>
    public static string Number(double v)
    {
        double r = Math.Round(v, 2);
        return (r < 0 ? "−" : "") + Math.Abs(r).ToString("0.##", Pt);
    }

    public static string Range(double top, double bottom) =>
        Math.Abs(top - bottom) < 0.01 ? "Z " + Number(top) : $"Z {Number(top)} → {Number(bottom)}";

    /// <summary>Ordem dentro do grupo: furo em pé, furo de lado, pino; nos outros grupos vale só a altura.</summary>
    private static int Order(PartRow r) => r.Group != PartGroup.HolesAndBosses ? 0
        : r.Items[0].Name.StartsWith("Pino", StringComparison.Ordinal) ? 2 : r.Items[0].Side ? 1 : 0;

    private static PartItem Describe(MeshFeatures features, MeshFace f, double top)
    {
        (PartGroup group, string name, bool side) = Name(features, f, top);
        return new PartItem(GeoKind.Face, f.Id, group, name, f.Box.Max.Z, f.Box.Min.Z, f.Center.Z,
            f.Kind is FaceKind.Hole or FaceKind.Boss ? f.Diameter : 0, side, f.Center.X, f.Center.Y);
    }

    private static (PartGroup Group, string Name, bool Side) Name(MeshFeatures features, MeshFace f, double top)
    {
        double dx = f.Box.Max.X - f.Box.Min.X, dy = f.Box.Max.Y - f.Box.Min.Y;
        bool upright = f.Axis is { } a && Math.Abs(a.Z) >= Flat;
        switch (f.Kind)
        {
            case FaceKind.Plane when f.Normal.Z >= Flat:
                return (PartGroup.FloorsAndTops, (f.Center.Z >= top - FaceMenuRules.TopTolerance ? "Topo " : "Fundo ")
                    + (IsRound(features, f, dx, dy) ? "Ø" + Length(dx) : Size(dx, dy)), false);
            case FaceKind.Plane when f.Normal.Z <= -Flat:
                return (PartGroup.Walls, "Face de baixo " + Size(dx, dy), false);
            case FaceKind.Hole or FaceKind.Boss:
                string what = (f.Kind == FaceKind.Hole ? "Furo Ø" : "Pino Ø") + Number(f.Diameter);
                return (PartGroup.HolesAndBosses, upright ? what : what + (Math.Abs(f.Axis!.Value.Z) <= 0.01 ? " de lado" : " inclinado"), !upright);
            case FaceKind.ConcaveCurve when upright:
                return (PartGroup.Walls, "Canto interno R" + Number(f.Diameter / 2), false);
            case FaceKind.ConvexCurve when upright:
                return (PartGroup.Walls, "Canto externo R" + Number(f.Diameter / 2), false);
            case FaceKind.ConcaveCurve or FaceKind.ConvexCurve:
                return (PartGroup.CurvesAndChamfers, "Raio R" + Number(f.Diameter / 2), false);
        }

        (double slope, double spread) = Slope(features, f);
        if (Math.Abs(slope) < WallSection.VerticalNz && spread < WallSection.VerticalNz)
        {
            return (PartGroup.Walls, f.Kind == FaceKind.Plane ? $"Parede {Length(Math.Sqrt((dx * dx) + (dy * dy)))} mm" : "Parede curva", false);
        }

        if (spread > SlopeSpread)
        {
            return (PartGroup.CurvesAndChamfers, CurvedName, false);
        }

        // inclinação constante: um círculo sem nada dentro é a ponta de um furo; entre 15° e 75° da vertical, chanfro
        if (f.Kind == FaceKind.Free && features.BoundaryLoops(f).Count == 1 && IsRound(features, f, dx, dy))
        {
            return (PartGroup.CurvesAndChamfers, "Cone", false);
        }

        double angle = Math.Asin(Math.Clamp(slope, -1, 1)) * 180 / Math.PI;
        return (PartGroup.CurvesAndChamfers, angle is >= 15 and <= 75 ? "Chanfro" : "Parede inclinada", false);
    }

    /// <summary>nz médio da face e quanto ele varia (desvio), com a área como peso: um triângulo fino torto não muda o nome.</summary>
    private static (double Mean, double Spread) Slope(MeshFeatures features, MeshFace f)
    {
        double area = 0, sum = 0, squares = 0;
        foreach (int t in f.Triangles)
        {
            (Point3 a, Point3 b, Point3 c) = features.Mesh.Triangle(t);
            Point3 n = Rendering.ViewCamera.Cross(b - a, c - a);
            double size = Math.Sqrt(n.Dot(n)), nz = n.Z / size;
            area += size;
            sum += size * nz;
            squares += size * nz * nz;
        }

        double mean = sum / area;
        return (mean, Math.Sqrt(Math.Max(0, (squares / area) - (mean * mean))));
    }

    private static PartItem Describe(MeshEdge e)
    {
        double x0 = e.Points.Min(p => p.X), x1 = e.Points.Max(p => p.X), y0 = e.Points.Min(p => p.Y), y1 = e.Points.Max(p => p.Y);
        double top = e.Points.Max(p => p.Z), bottom = e.Points.Min(p => p.Z);
        bool side = e.Kind == EdgeKind.Circle && top - bottom > FaceMenuRules.TopTolerance;
        string name = e.Kind switch
        {
            EdgeKind.Circle => "Círculo Ø" + Number(e.Diameter) + (side ? " de lado" : ""),
            _ when e.Closed => "Contorno " + Size(x1 - x0, y1 - y0),
            EdgeKind.Line => $"Reta {Length(e.Length)} mm",
            EdgeKind.Arc => "Arco R" + Number(e.Diameter / 2),
            _ => $"Aresta {Length(e.Length)} mm",
        };
        return new PartItem(GeoKind.Edge, e.Id, e.Closed ? PartGroup.ClosedEdges : PartGroup.OpenEdges, name, top, bottom, (top + bottom) / 2, e.Diameter, side,
            (x0 + x1) / 2, (y0 + y1) / 2);
    }

    private static string Size(double x, double y) => $"{Length(x)} × {Length(y)}";

    /// <summary>Comprimento medido entre vértices da malha: uma casa (a segunda já é a corda da malha, não a peça).</summary>
    private static string Length(double v) => Number(Math.Round(v, 1));

    /// <summary>O laço de fora da face é um círculo (ilhas e furos dentro não contam).</summary>
    private static bool IsRound(MeshFeatures features, MeshFace f, double dx, double dy)
    {
        IReadOnlyList<IReadOnlyList<Point3>> loops = features.BoundaryLoops(f);
        return loops.Count > 0 && Math.Abs(dx - dy) < 0.01 * dx
            && Math.Abs(CamJobPart.Polygon(CamJobFromGeometry.SplitLoops(loops).Outer).SignedArea) is double area
            && Math.Abs(area - (Math.PI * dx * dy / 4)) < 0.02 * area;
    }
}
