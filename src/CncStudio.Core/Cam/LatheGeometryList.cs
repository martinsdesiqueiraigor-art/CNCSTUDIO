using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Cam;

/// <summary>CAM-GEOM-01: grupos das geometrias do torno na árvore, na ordem em que aparecem.</summary>
public enum LatheGeoGroup { Faces, Outside, Bore, NotTurned }

/// <summary>O que o trecho é, para as medidas e para as operações que ele permite.</summary>
public enum LatheGeoShape { Face, Cylinder, Cone, Chamfer, Arc, Other }

/// <summary>
/// Uma geometria da peça de torno: um trecho do contorno (<paramref name="Contour"/> e <paramref name="Number"/>, de 1 em diante), a face
/// da frente ou a de trás que o desenho não traz (sem contorno), ou um detalhe fora do giro (sem linha: só no 3D e na lista).
/// </summary>
/// <param name="Diameter">Ø do cilindro (0 = não se aplica).</param>
/// <param name="Triangles">Triângulos dela na malha do 3D.</param>
public sealed record LatheGeoItem(string Key, LatheGeoGroup Group, LatheGeoShape Shape, string Name, double ZFront, double ZBack, double Diameter,
    Segment2? Line, LatheContourKind? Contour, int Number, IReadOnlyList<int> Triangles)
{
    public const string FrontKey = "frente", BackKey = "tras";

    /// <summary>Quantas iguais há (só fora do giro).</summary>
    public int Count { get; init; } = 1;

    /// <summary>Face no Z da frente da peça.</summary>
    public bool IsFront { get; init; }

    public bool IsBack => Key == BackKey;

    public string ZText => PartGeometryList.Range(ZFront, ZBack);

    /// <summary>Nome por extenso, para o painel e o quadro do Inspecionar.</summary>
    public string Title => Shape == LatheGeoShape.Cylinder && Group != LatheGeoGroup.NotTurned
        ? (Group switch { LatheGeoGroup.Bore => "Furo do centro ", LatheGeoGroup.Outside => "Diâmetro externo ", _ => "" }) + Name : Name;
}

/// <summary>Clique numa geometria: onde tocou (cena do 3D) e em qual triângulo (−1 = sem malha).</summary>
public sealed record LatheGeoPick(LatheGeoItem Item, Point3 At, int Triangle);

/// <summary>
/// CAM-GEOM-01: as geometrias da peça de torno com nome, Z e triângulos do 3D. Os trechos saem do perfil (o mesmo do programa); a malha só diz
/// onde eles estão no 3D e o que não é de torno (furo fora do centro, rasgo, face plana).
/// </summary>
public sealed class LatheGeometryList
{
    private const double Eps = 1e-6;

    /// <summary>Voltas da peça feita só do perfil (DXF, pontos ou trabalho aberto sem o arquivo 3D).</summary>
    private const int Turns = 96;

    private readonly LatheGeoItem?[] _ofTriangle;
    private MeshFeatures? _features;

    private LatheGeometryList(List<LatheGeoItem> items, TriangleMesh mesh, LatheGeoItem?[] ofTriangle, MeshFeatures? features)
    {
        (Items, Mesh, _ofTriangle, _features) = (items, mesh, ofTriangle, features);
    }

    public static LatheGeometryList Empty { get; } = new([], new TriangleMesh([]), [], null);

    /// <summary>Na ordem da árvore: por grupo e, dentro dele, da frente para trás no contorno.</summary>
    public IReadOnlyList<LatheGeoItem> Items { get; }

    /// <summary>Peça na posição do 3D do torno: a do arquivo ou, sem ele, o perfil girado.</summary>
    public TriangleMesh Mesh { get; }

    public IReadOnlyList<LatheGeoItem> Of(LatheGeoGroup group) => [.. Items.Where(i => i.Group == group)];

    public LatheGeoItem? Find(string key) => Items.FirstOrDefault(i => i.Key == key);

    public LatheGeoItem? Find(LatheContourKind contour, int number) => Items.FirstOrDefault(i => i.Contour == contour && i.Number == number);

    public static string GroupName(LatheGeoGroup group) => group switch
    {
        LatheGeoGroup.Faces => "Faces",
        LatheGeoGroup.Outside => "Diâmetros externos",
        LatheGeoGroup.Bore => "Furo do centro",
        _ => "Não é de torno",
    };

    /// <summary>Geometria no raio do clique e o ponto tocado; null = fora da peça.</summary>
    public LatheGeoPick? Pick(Point3 origin, Point3 direction)
    {
        if (Mesh.TriangleCount == 0)
        {
            return null;
        }

        (int tri, double t) = Features.PickTriangle(origin, direction);
        return tri >= 0 && _ofTriangle[tri] is { } item ? new LatheGeoPick(item, Point3.Lerp(origin, origin + direction, t), tri) : null;
    }

    /// <summary>A geometria como se tivesse sido clicada no 3D (veio da lista ou do Perfil).</summary>
    public LatheGeoPick PickOf(LatheGeoItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Triangles.Count == 0)
        {
            Point2 m = item.Line is { } s ? s.Sample(0.02).First() : default;
            return new LatheGeoPick(item, SceneMeshes.LatheToWorld(new Point3(m.Y, 0, m.X)), -1);
        }

        int tri = item.Triangles[0];
        (Point3 a, Point3 b, Point3 c) = Mesh.Triangle(tri);
        return new LatheGeoPick(item, new Point3((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3), tri);
    }

    /// <summary>Face da malha que foi clicada (cada furo é uma, mesmo juntos na lista).</summary>
    public MeshFace? FaceOf(LatheGeoPick pick)
    {
        ArgumentNullException.ThrowIfNull(pick);
        return pick.Triangle < 0 ? null : Features.Faces[Features.FaceOf(pick.Triangle)];
    }

    private MeshFeatures Features => _features ??= MeshFeatures.Analyze(Mesh);

    /// <summary><paramref name="placed"/>: a malha do arquivo já na posição (<see cref="LatheRevolutionResult.Placed"/>); null = gira o perfil.</summary>
    public static LatheGeometryList Of(LatheProfile? outside, LatheProfile? bore, LatheProfile? face, TriangleMesh? placed = null)
    {
        if (outside is null)
        {
            return Empty;
        }

        List<LatheGeoItem> items = Lines(outside, bore, face);
        TriangleMesh mesh = placed ?? Revolve(items);
        (int[] owner, bool any) = Match(mesh, items);
        MeshFeatures? features = null;
        var ofTriangle = new LatheGeoItem?[mesh.TriangleCount];
        var lists = items.Select(_ => new List<int>()).ToList();
        for (int t = 0; t < owner.Length; t++)
        {
            if (owner[t] >= 0)
            {
                lists[owner[t]].Add(t);
            }
        }

        items = [.. items.Select((x, k) => x with { Triangles = lists[k] })];
        if (any && placed is not null)
        {
            features = MeshFeatures.Analyze(mesh);
            items.AddRange(NotTurned(features, owner));
        }

        foreach (LatheGeoItem item in items)
        {
            foreach (int t in item.Triangles)
            {
                ofTriangle[t] = item;
            }
        }

        return new LatheGeometryList([.. items.OrderBy(i => i.Group)], mesh, ofTriangle, features);
    }

    // ---------------------------------------------------------------- trechos do perfil

    private static List<LatheGeoItem> Lines(LatheProfile outside, LatheProfile? bore, LatheProfile? face)
    {
        double zMax = outside.Start.X, back = outside.End.X;
        var items = new List<LatheGeoItem>();
        if (face is not null)
        {
            zMax = face.Segments.Max(s => Math.Max(s.Start.X, s.End.X));
            items.AddRange(face.Segments.Select((s, i) => Line(s, LatheContourKind.Face, i + 1)));
        }
        else
        {
            double inner = bore is not null && Math.Abs(bore.Start.X - zMax) < 0.01 ? bore.Start.Y : 0;
            if (outside.Start.Y - inner > Eps)
            {
                items.Add(Radial(LatheGeoItem.FrontKey, "Face da frente", Segment2.Line(outside.Start, new Point2(zMax, inner)), null, 0) with { IsFront = true });
            }
        }

        items.AddRange(outside.Segments.Select((s, i) => Line(s, LatheContourKind.Outside, i + 1)));
        double through = bore is not null && Math.Abs(bore.End.X - back) < 0.01 ? bore.End.Y : 0;
        if (outside.End.Y - through > Eps)
        {
            items.Add(Radial(LatheGeoItem.BackKey, "Face de trás", Segment2.Line(outside.End, new Point2(back, through)), null, 0));
        }

        if (bore is not null)
        {
            items.AddRange(bore.Segments.Select((s, i) => Line(s, LatheContourKind.Bore, i + 1)));
        }

        return items;

        LatheGeoItem Line(Segment2 s, LatheContourKind kind, int number)
        {
            string key = $"{kind}/{number}";
            LatheGeoGroup group = kind switch { LatheContourKind.Outside => LatheGeoGroup.Outside, LatheContourKind.Bore => LatheGeoGroup.Bore, _ => LatheGeoGroup.Faces };
            LatheGeoShape shape = ShapeOf(s);
            if (shape == LatheGeoShape.Face)
            {
                bool front = kind == LatheContourKind.Face && Math.Abs(s.Start.X - zMax) < 0.01;
                string what = kind switch { LatheContourKind.Face => front ? "Face da frente" : "Fundo do canal de face", LatheContourKind.Bore => "Ressalto do furo", _ => "Ressalto" };
                // o ressalto de fora vai com as faces; o do furo fica no furo, junto dos trechos vizinhos
                return Radial(key, what, s, kind, number) with { IsFront = front, Group = kind == LatheContourKind.Bore ? LatheGeoGroup.Bore : LatheGeoGroup.Faces };
            }

            string name = shape == LatheGeoShape.Cylinder ? (kind == LatheContourKind.Face ? "Lado do canal de face Ø" : "Ø") + N(2 * s.Start.Y) : LatheContours.SegmentName(s, kind);
            return new LatheGeoItem(key, group, shape, name, Math.Max(s.Start.X, s.End.X), Math.Min(s.Start.X, s.End.X),
                shape == LatheGeoShape.Cylinder ? 2 * s.Start.Y : 0, s, kind, number, []);
        }

        static LatheGeoItem Radial(string key, string what, Segment2 s, LatheContourKind? kind, int number)
        {
            double big = 2 * Math.Max(s.Start.Y, s.End.Y), small = 2 * Math.Min(s.Start.Y, s.End.Y);
            return new LatheGeoItem(key, LatheGeoGroup.Faces, LatheGeoShape.Face, key == LatheGeoItem.BackKey ? what : $"{what} Ø{N(big)}" + (small > Eps ? $" / Ø{N(small)}" : ""),
                s.Start.X, s.Start.X, 0, s, kind, number, []);
        }
    }

    private static LatheGeoShape ShapeOf(Segment2 s)
    {
        double dz = Math.Abs(s.End.X - s.Start.X), dr = Math.Abs(s.End.Y - s.Start.Y);
        return s.IsArc ? LatheGeoShape.Arc : dr < Eps ? LatheGeoShape.Cylinder : dz < Eps ? LatheGeoShape.Face
            : dz <= 2 + Eps && dr <= 2 + Eps ? LatheGeoShape.Chamfer : LatheGeoShape.Cone;
    }

    private static string N(double v) => PartGeometryList.Number(v);

    // ---------------------------------------------------------------- malha

    /// <summary>Dono de cada triângulo: o trecho em que os três vértices estão (−1 = nenhum: não é de torno).</summary>
    private static (int[] Owner, bool Any) Match(TriangleMesh mesh, List<LatheGeoItem> items)
    {
        double tol = Math.Max(0.03, Math.Max(mesh.Size.X, mesh.Size.Y) * 1e-4);
        Segment2[] lines = [.. items.Select(i => i.Line!.Value)];
        var owner = new int[mesh.TriangleCount];
        bool any = false;
        for (int t = 0; t < owner.Length; t++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            Point2 pa = Zr(a), pb = Zr(b), pc = Zr(c);
            owner[t] = -1;
            double best = double.MaxValue;
            for (int k = 0; k < lines.Length; k++)
            {
                double d = Math.Max(Distance(lines[k], pa, tol), Math.Max(Distance(lines[k], pb, tol), Distance(lines[k], pc, tol)));
                if (d <= tol && d < best)
                {
                    (best, owner[t]) = (d, k);
                }
            }

            any |= owner[t] < 0;
        }

        return (owner, any);

        static Point2 Zr(Point3 p) => new(p.X, Math.Sqrt((p.Y * p.Y) + (p.Z * p.Z)));
    }

    /// <summary>Distância do ponto ao trecho; acima de <paramref name="tol"/> pode vir só "longe".</summary>
    private static double Distance(Segment2 s, Point2 p, double tol)
    {
        if (!s.IsArc)
        {
            Point2 d = s.End - s.Start;
            double t = Math.Clamp((p - s.Start).Dot(d) / d.Dot(d), 0, 1);
            return p.DistanceTo(s.Start + (d * t));
        }

        double off = Math.Abs(p.DistanceTo(s.Center) - s.Radius);
        return off <= tol && InSweep(s, p, tol) ? off : double.MaxValue;
    }

    private static bool InSweep(Segment2 s, Point2 p, double tol)
    {
        double slack = tol / Math.Max(s.Radius, tol), from = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X), at = Math.Atan2(p.Y - s.Center.Y, p.X - s.Center.X);
        double turned = (at - from) * Math.Sign(s.Sweep);
        turned = ((turned % (2 * Math.PI)) + (2 * Math.PI)) % (2 * Math.PI);
        return turned <= Math.Abs(s.Sweep) + slack || turned >= (2 * Math.PI) - slack;
    }

    /// <summary>Peça maciça do perfil girado, com as normais para fora.</summary>
    private static TriangleMesh Revolve(List<LatheGeoItem> items)
    {
        var tris = new List<(Point3, Point3, Point3)>();
        foreach (LatheGeoItem item in items)
        {
            List<Point2> pts = [.. item.Line!.Value.Sample(0.02)];
            // material à direita de quem anda no contorno de fora e na face de trás; no furo e na face da frente, ao contrário
            bool turn = item.Contour is LatheContourKind.Bore or LatheContourKind.Face || item.IsFront;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                (Point2 p, Point2 q) = turn ? (pts[i + 1], pts[i]) : (pts[i], pts[i + 1]);
                for (int k = 0; k < Turns; k++)
                {
                    double a = 2 * Math.PI * k / Turns, b = 2 * Math.PI * (k + 1) / Turns;
                    Point3 pa = At(p, a), pb = At(p, b), qa = At(q, a), qb = At(q, b);
                    if (p.Y > Eps)
                    {
                        tris.Add((pa, qa, pb));
                    }

                    if (q.Y > Eps)
                    {
                        tris.Add((pb, qa, qb));
                    }
                }
            }
        }

        return new TriangleMesh(tris);

        static Point3 At(Point2 p, double angle) => SceneMeshes.LatheToWorld(new Point3(p.Y * Math.Cos(angle), p.Y * Math.Sin(angle), p.X));
    }

    // ---------------------------------------------------------------- fora do giro

    private static IEnumerable<LatheGeoItem> NotTurned(MeshFeatures features, int[] owner)
    {
        var found = new List<(string Name, double Front, double Back, double Diameter, LatheGeoShape Shape, List<int> Triangles)>();
        foreach (MeshFace f in features.Faces)
        {
            List<int> loose = [.. f.Triangles.Where(t => owner[t] < 0)];
            if (loose.Count * 2 <= f.Triangles.Count)
            {
                continue; // só sobras na emenda de um trecho de revolução
            }

            bool round = f.Kind is FaceKind.Hole or FaceKind.Boss;
            string name;
            if (round)
            {
                double pitch = 2 * Math.Sqrt((f.Center.Y * f.Center.Y) + (f.Center.Z * f.Center.Z));
                bool along = f.Axis is { } a && Math.Abs(a.X) > 0.99;
                name = $"{(f.Kind == FaceKind.Hole ? "Furo" : "Pino")} Ø{N(f.Diameter)}" + (along ? $" em Ø{N(Math.Round(pitch, 1))}" : " de lado");
            }
            else
            {
                name = f.Kind == FaceKind.Plane ? "Face plana" : "Superfície";
            }

            found.Add((name, f.Box.Max.X, f.Box.Min.X, round ? f.Diameter : 0, round ? LatheGeoShape.Cylinder : LatheGeoShape.Other, loose));
        }

        return found.GroupBy(f => (f.Name, PartGeometryList.Range(f.Front, f.Back))).Select((g, i) =>
        {
            var one = g.First();
            int n = g.Count();
            return new LatheGeoItem($"fora/{i + 1}", LatheGeoGroup.NotTurned, one.Shape, (n > 1 ? $"{n} × " : "") + one.Name, one.Front, one.Back, one.Diameter,
                null, null, 0, [.. g.SelectMany(x => x.Triangles)]) { Count = n };
        });
    }
}
