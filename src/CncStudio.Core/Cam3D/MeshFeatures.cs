using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;

namespace CncStudio.Core.Cam3D;

/// <summary>Tipo de uma região de superfície detectada na malha.</summary>
public enum FaceKind
{
    /// <summary>Região plana.</summary>
    Plane,

    /// <summary>Cilindro côncavo e (quase) completo: um furo.</summary>
    Hole,

    /// <summary>Cilindro convexo e (quase) completo: um pino ou boss.</summary>
    Boss,

    /// <summary>Pedaço de cilindro côncavo (raio interno, rebaixo).</summary>
    ConcaveCurve,

    /// <summary>Pedaço de cilindro convexo (arredondamento, filete).</summary>
    ConvexCurve,

    /// <summary>Superfície livre (cone, esfera, forma qualquer).</summary>
    Free,
}

/// <summary>Tipo de uma aresta detectada na malha.</summary>
public enum EdgeKind
{
    Line,
    Circle,
    Arc,
    Curve,
}

/// <summary>
/// Região de superfície: triângulos vizinhos sem dobra forte entre eles. Não é a face do CAD (o STEP chega
/// aqui já como malha), é a região que a malha mostra.
/// </summary>
public sealed record MeshFace(
    int Id,
    FaceKind Kind,
    IReadOnlyList<int> Triangles,
    double Area,
    Point3 Normal,
    Point3 Center,
    Bounds3 Box,
    double Diameter = 0,
    Point3? Axis = null,
    double Depth = 0);

/// <summary>Para que lado vai a parede num laço da face de fundo (CAM-ILHAS-01).</summary>
public enum LoopSide
{
    /// <summary>Parede sobe (material acima do fundo): ilha ou parede do bolsão.</summary>
    Up,

    /// <summary>Parede desce (nada acima do fundo): furo, borda aberta, chanfro ou escareado.</summary>
    Down,

    /// <summary>Parte sobe, parte desce.</summary>
    Mixed,
}

/// <summary>Laço da borda de uma face de fundo com o lado da parede.</summary>
public sealed record SidedLoop(IReadOnlyList<Point3> Points, LoopSide Side);

/// <summary>Aresta viva (dobra forte ou borda aberta), uma cadeia de segmentos.</summary>
public sealed record MeshEdge(
    int Id,
    EdgeKind Kind,
    IReadOnlyList<Point3> Points,
    bool Closed,
    double Length,
    Point3 Center,
    double Diameter = 0,
    Point3? Normal = null);

/// <summary>
/// Detecta, na malha, as regiões de superfície ("faces") e as arestas vivas, e escolhe uma delas por um raio
/// (clique na tela 3D). Tudo em mm, sem pacotes. O resultado é uma leitura da malha: com malha grossa um
/// furo pode virar vários pedaços, e a normal da malha precisa apontar para fora do material.
/// </summary>
public sealed class MeshFeatures
{
    private readonly TriangleMesh _mesh;
    private readonly int[] _faceOfTriangle;
    private readonly List<(Point3 A, Point3 B, int Edge)> _segments = [];

    private MeshFeatures(TriangleMesh mesh, int[] faceOfTriangle, List<MeshFace> faces, List<MeshEdge> edges)
    {
        _mesh = mesh;
        _faceOfTriangle = faceOfTriangle;
        Faces = faces;
        Edges = edges;
        foreach (MeshEdge e in edges)
        {
            for (int i = 0; i + 1 < e.Points.Count; i++)
            {
                _segments.Add((e.Points[i], e.Points[i + 1], e.Id));
            }
        }
    }

    public IReadOnlyList<MeshFace> Faces { get; }

    /// <summary>CAM-FACE-02: a malha lida (para cortar seções horizontais na parede clicada).</summary>
    public TriangleMesh Mesh => _mesh;

    public IReadOnlyList<MeshEdge> Edges { get; }

    /// <summary>Região de cada triângulo (−1 se o triângulo é degenerado).</summary>
    public int FaceOf(int triangle) => _faceOfTriangle[triangle];

    /// <summary>Lê a malha. <paramref name="creaseDegrees"/> é a dobra a partir da qual há aresta viva.</summary>
    public static MeshFeatures Analyze(TriangleMesh mesh, double creaseDegrees = 30)
    {
        int count = mesh.TriangleCount;
        double cosCrease = Math.Cos(creaseDegrees * Math.PI / 180);

        // Vértices soldados (o STL repete o vértice em cada triângulo)
        var ids = new Dictionary<(long, long, long), int>();
        var points = new List<Point3>();
        var tri = new int[count][];
        var normal = new Point3[count];
        var area = new double[count];
        for (int i = 0; i < count; i++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(i);
            tri[i] = [Weld(ids, points, a), Weld(ids, points, b), Weld(ids, points, c)];
            Point3 n = ViewCamera.Cross(b - a, c - a);
            double len = Math.Sqrt((n.X * n.X) + (n.Y * n.Y) + (n.Z * n.Z));
            area[i] = len / 2;
            normal[i] = len < 1e-12 ? Point3.Origin : new Point3(n.X / len, n.Y / len, n.Z / len);
        }

        // Triângulos de cada aresta da malha
        var edgeTris = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < count; i++)
        {
            if (area[i] < 1e-12)
            {
                continue;
            }

            for (int k = 0; k < 3; k++)
            {
                int p = tri[i][k], q = tri[i][(k + 1) % 3];
                if (p == q)
                {
                    continue;
                }

                (int, int) key = p < q ? (p, q) : (q, p);
                if (!edgeTris.TryGetValue(key, out List<int>? list))
                {
                    edgeTris[key] = list = [];
                }

                list.Add(i);
            }
        }

        // Regiões: espalha por arestas sem dobra forte
        var faceOf = new int[count];
        Array.Fill(faceOf, -1);
        var faces = new List<MeshFace>();
        for (int seed = 0; seed < count; seed++)
        {
            if (faceOf[seed] != -1 || area[seed] < 1e-12)
            {
                continue;
            }

            var members = new List<int>();
            var stack = new Stack<int>();
            stack.Push(seed);
            faceOf[seed] = faces.Count;
            while (stack.Count > 0)
            {
                int t = stack.Pop();
                members.Add(t);
                for (int k = 0; k < 3; k++)
                {
                    int p = tri[t][k], q = tri[t][(k + 1) % 3];
                    if (p == q || !edgeTris.TryGetValue(p < q ? (p, q) : (q, p), out List<int>? list) || list.Count != 2)
                    {
                        continue;
                    }

                    int other = list[0] == t ? list[1] : list[0];
                    if (faceOf[other] != -1 || Dot(normal[t], normal[other]) < cosCrease)
                    {
                        continue;
                    }

                    faceOf[other] = faces.Count;
                    stack.Push(other);
                }
            }

            MeshFace face = BuildFace(faces.Count, members, tri, points, normal, area);
            List<List<int>>? parts = face.Kind == FaceKind.Free ? SplitPlanes(members, tri, points, normal, edgeTris, cosCrease) : null;
            if (parts is null)
            {
                faces.Add(face);
                continue;
            }

            foreach (List<int> part in parts)
            {
                foreach (int t in part)
                {
                    faceOf[t] = faces.Count;
                }

                faces.Add(BuildFace(faces.Count, part, tri, points, normal, area));
            }
        }

        List<MeshEdge> edges = BuildEdges(edgeTris, points, normal, cosCrease);
        return new MeshFeatures(mesh, faceOf, faces, edges);
    }

    /// <summary>
    /// Contornos da borda de uma região, como laços de pontos (arestas usadas por um só triângulo da região).
    /// Pontos alinhados no meio de uma reta são removidos. O laço de maior área vem primeiro.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<Point3>> BoundaryLoops(MeshFace face)
    {
        var ids = new Dictionary<(long, long, long), int>();
        var points = new List<Point3>();
        List<List<int>> rings = Rings(face, ids, points);
        return [.. rings.Select(r => Simplify([.. r.Select(i => points[i])])).Where(l => l.Count >= 3).OrderByDescending(l => Math.Abs(AreaXY(l)))];
    }

    /// <summary>Quantos laços a borda da região tem, em qualquer posição (um disco tem um; um anel, dois).</summary>
    internal int RingCount(MeshFace face) => Rings(face, [], []).Count;

    /// <summary>
    /// Laços da borda de uma face plana de fundo com o lado de cada um (CAM-ILHAS-01): olha a região vizinha de cada aresta do laço.
    /// Vizinha toda acima do fundo = parede que <see cref="LoopSide.Up"/> (ilha ou parede); toda abaixo = <see cref="LoopSide.Down"/>
    /// (furo, borda, chanfro ou escareado); raio ou chanfro tangente entre os dois decide pelo lado do triângulo vizinho. Laço com os
    /// dois lados é <see cref="LoopSide.Mixed"/>. O laço de maior área vem primeiro, como em <see cref="BoundaryLoops"/>.
    /// </summary>
    public IReadOnlyList<SidedLoop> ClassifiedLoops(MeshFace face, double tolerance = 0.01)
    {
        var ids = new Dictionary<(long, long, long), int>();
        var points = new List<Point3>();
        List<List<int>> rings = Rings(face, ids, points);

        // triângulos de cada aresta na malha inteira (mesma solda dos laços)
        var edgeTris = new Dictionary<(int, int), List<int>>();
        var triIds = new int[_mesh.TriangleCount][];
        for (int t = 0; t < _mesh.TriangleCount; t++)
        {
            (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(t);
            int[] v = [Weld(ids, points, a), Weld(ids, points, b), Weld(ids, points, c)];
            triIds[t] = v;
            for (int k = 0; k < 3; k++)
            {
                int p = v[k], q = v[(k + 1) % 3];
                if (p == q)
                {
                    continue;
                }

                (int, int) key = p < q ? (p, q) : (q, p);
                if (!edgeTris.TryGetValue(key, out List<int>? list))
                {
                    edgeTris[key] = list = [];
                }

                list.Add(t);
            }
        }

        double zf = face.Center.Z;
        var result = new List<SidedLoop>();
        foreach (List<int> ring in rings)
        {
            bool up = false, down = false;
            for (int k = 0; k < ring.Count; k++)
            {
                int p = ring[k], q = ring[(k + 1) % ring.Count];
                if (!edgeTris.TryGetValue(p < q ? (p, q) : (q, p), out List<int>? tris))
                {
                    continue;
                }

                foreach (int t in tris)
                {
                    int region = _faceOfTriangle[t];
                    if (region < 0 || region == face.Id)
                    {
                        continue;
                    }

                    Bounds3 box = Faces[region].Box;
                    if (box.Min.Z >= zf - tolerance)
                    {
                        up = true;
                    }
                    else if (box.Max.Z <= zf + tolerance)
                    {
                        down = true;
                    }
                    else
                    {
                        // região que passa dos dois lados: decide pelo vértice do triângulo vizinho que não é da aresta
                        int other = triIds[t].FirstOrDefault(v => v != p && v != q, p);
                        double z = points[other].Z;
                        if (z > zf + tolerance)
                        {
                            up = true;
                        }
                        else if (z < zf - tolerance)
                        {
                            down = true;
                        }
                    }
                }
            }

            List<Point3> loop = Simplify([.. ring.Select(i => points[i])]);
            if (loop.Count < 3)
            {
                continue;
            }

            // sem vizinha nenhuma (malha aberta ou com vértice no meio da aresta): conta como subindo, o lado seguro (não corta parede)
            LoopSide side = up && down ? LoopSide.Mixed : down ? LoopSide.Down : LoopSide.Up;
            result.Add(new SidedLoop(loop, side));
        }

        return [.. result.OrderByDescending(l => Math.Abs(AreaXY(l.Points)))];
    }

    /// <summary>Laços da borda de uma região como listas de vértices soldados, no sentido dos triângulos.</summary>
    private List<List<int>> Rings(MeshFace face, Dictionary<(long, long, long), int> ids, List<Point3> points)
    {
        var count = new Dictionary<(int, int), int>();
        var dir = new Dictionary<(int, int), (int, int)>();
        foreach (int t in face.Triangles)
        {
            (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(t);
            int[] v = [Weld(ids, points, a), Weld(ids, points, b), Weld(ids, points, c)];
            for (int k = 0; k < 3; k++)
            {
                int p = v[k], q = v[(k + 1) % 3];
                if (p == q)
                {
                    continue;
                }

                (int, int) key = p < q ? (p, q) : (q, p);
                count[key] = count.GetValueOrDefault(key) + 1;
                dir[key] = (p, q);
            }
        }

        // aresta de borda: p -> q no sentido do triângulo
        var next = new Dictionary<int, List<int>>();
        foreach (((int, int) key, int n) in count)
        {
            if (n == 1)
            {
                (int p, int q) = dir[key];
                if (!next.TryGetValue(p, out List<int>? l))
                {
                    next[p] = l = [];
                }

                l.Add(q);
            }
        }

        var rings = new List<List<int>>();
        foreach (int start in next.Keys.OrderBy(k => k).ToList())
        {
            while (next[start].Count > 0)
            {
                var ring = new List<int> { start };
                int cur = start;
                while (true)
                {
                    if (!next.TryGetValue(cur, out List<int>? outs) || outs.Count == 0)
                    {
                        break;
                    }

                    int to = outs[0];
                    outs.RemoveAt(0);
                    if (to == start)
                    {
                        rings.Add(ring);
                        break;
                    }

                    ring.Add(to);
                    cur = to;
                }

                if (next[start].Count == 0)
                {
                    break;
                }
            }
        }

        return rings;
    }

    private static double AreaXY(IReadOnlyList<Point3> l)
    {
        double a = 0;
        for (int i = 0; i < l.Count; i++)
        {
            Point3 p = l[i], q = l[(i + 1) % l.Count];
            a += (p.X * q.Y) - (q.X * p.Y);
        }

        return a / 2;
    }

    private static List<Point3> Simplify(List<Point3> ring)
    {
        bool changed = true;
        while (changed && ring.Count > 3)
        {
            changed = false;
            for (int i = 0; i < ring.Count; i++)
            {
                Point3 a = ring[(i + ring.Count - 1) % ring.Count], b = ring[i], c = ring[(i + 1) % ring.Count];
                Point3 ab = b - a, ac = c - a;
                Point3 cr = ViewCamera.Cross(ab, ac);
                double l = Math.Sqrt(ac.Dot(ac));
                if (l > 1e-9 && Math.Sqrt(cr.Dot(cr)) / l < 1e-6 && ab.Dot(ac) > 0)
                {
                    ring.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
        }

        return ring;
    }

    /// <summary>Primeira região atingida pelo raio (origem, direção) e a distância até ela.</summary>
    public (MeshFace? Face, double Distance) PickFace(Point3 origin, Point3 direction)
    {
        (int tri, double t) = PickTriangle(origin, direction);
        return tri < 0 ? (null, 0) : (Faces[_faceOfTriangle[tri]], t);
    }

    /// <summary>Primeiro triângulo atingido pelo raio e a distância até ele (−1 = nenhum).</summary>
    public (int Triangle, double Distance) PickTriangle(Point3 origin, Point3 direction)
    {
        double best = double.MaxValue;
        int bestTri = -1;
        for (int i = 0; i < _mesh.TriangleCount; i++)
        {
            if (_faceOfTriangle[i] < 0)
            {
                continue;
            }

            (Point3 a, Point3 b, Point3 c) = _mesh.Triangle(i);
            double t = RayTriangle(origin, direction, a, b, c);
            if (t > 0 && t < best)
            {
                best = t;
                bestTri = i;
            }
        }

        return bestTri < 0 ? (-1, 0) : (bestTri, best);
    }

    /// <summary>
    /// Aresta mais perto do raio, dentro da tolerância angular (radianos vistos do olho).
    /// A distância devolvida é ao longo do raio.
    /// </summary>
    public (MeshEdge? Edge, double Distance) PickEdge(Point3 origin, Point3 direction, double angularTolerance)
    {
        double bestScore = double.MaxValue, bestT = 0;
        int bestEdge = -1;
        foreach ((Point3 a, Point3 b, int edge) in _segments)
        {
            (double t, double distance) = RaySegment(origin, direction, a, b);
            if (t <= 0 || distance > t * angularTolerance)
            {
                continue;
            }

            // dentro da tolerância vale a mais perto do olho (a de trás fica escondida pela da frente)
            if (t < bestScore)
            {
                bestScore = t;
                bestT = t;
                bestEdge = edge;
            }
        }

        return bestEdge < 0 ? (null, 0) : (Edges[bestEdge], bestT);
    }

    /// <summary>Clique: a aresta ganha da região quando está na frente (ou colada) a ela.</summary>
    public (MeshFace? Face, MeshEdge? Edge) Pick(Point3 origin, Point3 direction, double angularTolerance)
    {
        (MeshFace? face, double faceT) = PickFace(origin, direction);
        (MeshEdge? edge, double edgeT) = PickEdge(origin, direction, angularTolerance);
        if (edge is not null && (face is null || edgeT <= faceT + (faceT * angularTolerance * 4) + 1e-6))
        {
            return (null, edge);
        }

        return (face, null);
    }

    // ---------------------------------------------------------------- regiões

    private static MeshFace BuildFace(int id, List<int> members, int[][] tri, List<Point3> points, Point3[] normal, double[] area)
    {
        double total = 0;
        double nx = 0, ny = 0, nz = 0, cx = 0, cy = 0, cz = 0;
        var box = Bounds3.Empty;
        var verts = new HashSet<int>();
        foreach (int t in members)
        {
            total += area[t];
            nx += normal[t].X * area[t];
            ny += normal[t].Y * area[t];
            nz += normal[t].Z * area[t];
            foreach (int vi2 in tri[t])
            {
                verts.Add(vi2);
                box = box.Include(points[vi2]);
                cx += points[vi2].X * area[t] / 3;
                cy += points[vi2].Y * area[t] / 3;
                cz += points[vi2].Z * area[t] / 3;
            }
        }

        Point3 center = new(cx / total, cy / total, cz / total);
        double nl = Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
        Point3 avg = nl < 1e-9 ? new Point3(0, 0, 1) : new Point3(nx / nl, ny / nl, nz / nl);

        // Plana: todas as normais quase iguais
        double cosPlane = Math.Cos(3 * Math.PI / 180);
        if (members.All(t => Dot(normal[t], avg) >= cosPlane))
        {
            return new MeshFace(id, FaceKind.Plane, members, total, avg, center, box);
        }

        // Cilindro: eixo = direção em que as normais quase não têm componente (menor autovalor)
        var m = new double[3, 3];
        foreach (int t in members)
        {
            double[] n = [normal[t].X, normal[t].Y, normal[t].Z];
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    m[r, c] += area[t] * n[r] * n[c];
                }
            }
        }

        Point3 axis = SmallestEigenvector(m);
        double off = members.Sum(t => area[t] * Dot(normal[t], axis) * Dot(normal[t], axis)) / total;
        if (off > 0.01)
        {
            return new MeshFace(id, FaceKind.Free, members, total, avg, center, box);
        }

        (Point3 u, Point3 v) = Basis(axis);
        Point3 o = center;
        var uv = verts.Select(i => ((points[i] - o).Dot(u), (points[i] - o).Dot(v), (points[i] - o).Dot(axis))).ToList();
        if (!FitCircle(uv.Select(p => (p.Item1, p.Item2)).ToList(), out double ccx, out double ccy, out double radius) || radius <= 0)
        {
            return new MeshFace(id, FaceKind.Free, members, total, avg, center, box);
        }

        double rms = Math.Sqrt(uv.Average(p => Math.Pow(Math.Sqrt(((p.Item1 - ccx) * (p.Item1 - ccx)) + ((p.Item2 - ccy) * (p.Item2 - ccy))) - radius, 2)));
        if (rms > 0.02 * radius)
        {
            return new MeshFace(id, FaceKind.Free, members, total, avg, center, box);
        }

        // Côncavo (furo) ou convexo (pino): a normal aponta para o eixo ou para longe dele
        double side = 0, radial = 0;
        foreach (int t in members)
        {
            Point3 g = Point3.Origin;
            foreach (int vi in tri[t])
            {
                g = new Point3(g.X + points[vi].X / 3, g.Y + points[vi].Y / 3, g.Z + points[vi].Z / 3);
            }

            Point3 d = g - o;
            double radialU = d.Dot(u) - ccx, radialV = d.Dot(v) - ccy;
            double toAxis = (normal[t].Dot(u) * radialU) + (normal[t].Dot(v) * radialV);
            side += area[t] * toAxis;
            double distance = Math.Sqrt((radialU * radialU) + (radialV * radialV));
            radial += distance > 1e-9 ? area[t] * Math.Abs(toAxis) / distance : 0;
        }

        // CAM-GEOM-01: quatro paredes com raio nos cantos também têm os vértices perto de um círculo (o STEP só põe vértice nas pontas da
        // parede), mas as normais delas não apontam para o eixo: não é cilindro
        if (radial / total < RadialShare)
        {
            return new MeshFace(id, FaceKind.Free, members, total, avg, center, box);
        }

        bool concave = side < 0;
        var angles = uv.Select(p => Math.Atan2(p.Item2 - ccy, p.Item1 - ccx) * 180 / Math.PI).OrderBy(a => a).ToList();
        double maxGap = 360 - (angles[^1] - angles[0]);
        for (int i = 1; i < angles.Count; i++)
        {
            maxGap = Math.Max(maxGap, angles[i] - angles[i - 1]);
        }

        double span = 360 - maxGap;
        double tMin = uv.Min(p => p.Item3), tMax = uv.Max(p => p.Item3);
        Point3 axisCenter = o + Scale(u, ccx) + Scale(v, ccy) + Scale(axis, (tMin + tMax) / 2);
        FaceKind kind = span >= 300
            ? (concave ? FaceKind.Hole : FaceKind.Boss)
            : (concave ? FaceKind.ConcaveCurve : FaceKind.ConvexCurve);
        return new MeshFace(id, kind, members, total, avg, axisCenter, box, radius * 2, axis, tMax - tMin);
    }

    /// <summary>Num cilindro as normais apontam para o eixo; abaixo desta parte (média pela área) a região não é cilindro.</summary>
    private const double RadialShare = 0.98;

    /// <summary>Normal igual à do primeiro triângulo da peça plana (sem deriva: compara sempre com a semente).</summary>
    private static readonly double CosFlat = Math.Cos(1 * Math.PI / 180);

    /// <summary>Um plano de verdade é bem mais largo que as faixas vizinhas (as facetas do filete).</summary>
    private const double PlaneWidthRatio = 4;

    /// <summary>
    /// CAM-11. Uma região "livre" pode ser um plano emendado a um filete (a dobra entre o plano e a primeira
    /// faceta do filete é pequena, então o espalhamento passa). Aqui a região é partida em peças planas; a
    /// peça bem mais larga que todas as vizinhas é um plano de verdade e sai sozinha. O resto (as facetas)
    /// volta a ser agrupado por vizinhança, sem atravessar os planos. Um cilindro facetado tem faixas de
    /// largura parecida e não é partido. Devolve null se não há plano a separar.
    /// </summary>
    private static List<List<int>>? SplitPlanes(List<int> members, int[][] tri, List<Point3> points, Point3[] normal, Dictionary<(int, int), List<int>> edgeTris, double cosCrease)
    {
        var inRegion = new HashSet<int>(members);

        // vizinhos dentro da região, pelo mesmo critério do espalhamento
        List<int> Neighbors(int t)
        {
            var result = new List<int>(3);
            for (int k = 0; k < 3; k++)
            {
                int p = tri[t][k], q = tri[t][(k + 1) % 3];
                if (p == q || !edgeTris.TryGetValue(p < q ? (p, q) : (q, p), out List<int>? list) || list.Count != 2)
                {
                    continue;
                }

                int other = list[0] == t ? list[1] : list[0];
                if (inRegion.Contains(other) && Dot(normal[t], normal[other]) >= cosCrease)
                {
                    result.Add(other);
                }
            }

            return result;
        }

        // peças planas
        var piece = new Dictionary<int, int>();
        var pieces = new List<List<int>>();
        foreach (int seed in members)
        {
            if (piece.ContainsKey(seed))
            {
                continue;
            }

            var list = new List<int>();
            var stack = new Stack<int>();
            stack.Push(seed);
            piece[seed] = pieces.Count;
            while (stack.Count > 0)
            {
                int t = stack.Pop();
                list.Add(t);
                foreach (int o in Neighbors(t))
                {
                    if (!piece.ContainsKey(o) && Dot(normal[seed], normal[o]) >= CosFlat)
                    {
                        piece[o] = pieces.Count;
                        stack.Push(o);
                    }
                }
            }

            pieces.Add(list);
        }

        if (pieces.Count < 2)
        {
            return null;
        }

        double[] width = [.. pieces.Select(p => PieceWidth(p, tri, points, normal[p[0]]))];
        var adjacent = new HashSet<int>[pieces.Count];
        for (int i = 0; i < pieces.Count; i++)
        {
            adjacent[i] = [];
            foreach (int t in pieces[i])
            {
                foreach (int o in Neighbors(t))
                {
                    if (piece[o] != i)
                    {
                        adjacent[i].Add(piece[o]);
                    }
                }
            }
        }

        var isPlane = new bool[pieces.Count];
        for (int i = 0; i < pieces.Count; i++)
        {
            isPlane[i] = width[i] > 1e-9 && adjacent[i].Count > 0 && adjacent[i].All(j => width[i] >= PlaneWidthRatio * width[j]);
        }

        if (!isPlane.Any(x => x))
        {
            return null;
        }

        var parts = new List<List<int>>();
        for (int i = 0; i < pieces.Count; i++)
        {
            if (isPlane[i])
            {
                parts.Add(pieces[i]);
            }
        }

        // o resto: agrupa de novo por vizinhança, sem passar pelos planos
        var done = new HashSet<int>();
        foreach (int seed in members)
        {
            if (isPlane[piece[seed]] || !done.Add(seed))
            {
                continue;
            }

            var list = new List<int>();
            var stack = new Stack<int>();
            stack.Push(seed);
            while (stack.Count > 0)
            {
                int t = stack.Pop();
                list.Add(t);
                foreach (int o in Neighbors(t))
                {
                    if (!isPlane[piece[o]] && done.Add(o))
                    {
                        stack.Push(o);
                    }
                }
            }

            parts.Add(list);
        }

        return parts;
    }

    /// <summary>Largura de uma peça plana: extensão dos vértices na direção mais curta do plano.</summary>
    private static double PieceWidth(List<int> piece, int[][] tri, List<Point3> points, Point3 n)
    {
        (Point3 u, Point3 v) = Basis(n);
        var verts = new HashSet<int>(piece.SelectMany(t => tri[t]));
        var uv = verts.Select(i => (points[i].Dot(u), points[i].Dot(v))).ToList();
        double mu = uv.Average(p => p.Item1), mv = uv.Average(p => p.Item2);
        double suu = 0, suv = 0, svv = 0;
        foreach ((double a, double b) in uv)
        {
            suu += (a - mu) * (a - mu);
            suv += (a - mu) * (b - mv);
            svv += (b - mv) * (b - mv);
        }

        // direção do menor autovalor da covariância 2×2
        double angle = 0.5 * Math.Atan2(2 * suv, suu - svv) + (Math.PI / 2);
        double dx = Math.Cos(angle), dy = Math.Sin(angle);
        double min = double.MaxValue, max = double.MinValue;
        foreach ((double a, double b) in uv)
        {
            double s = (a * dx) + (b * dy);
            min = Math.Min(min, s);
            max = Math.Max(max, s);
        }

        return max - min;
    }

    // ---------------------------------------------------------------- arestas

    private static List<MeshEdge> BuildEdges(Dictionary<(int, int), List<int>> edgeTris, List<Point3> points, Point3[] normal, double cosCrease)
    {
        var feature = new List<(int A, int B)>();
        foreach (((int p, int q), List<int> list) in edgeTris)
        {
            if (list.Count != 2 || Dot(normal[list[0]], normal[list[1]]) < cosCrease)
            {
                feature.Add((p, q));
            }
        }

        var byVertex = new Dictionary<int, List<int>>();
        for (int i = 0; i < feature.Count; i++)
        {
            foreach (int v in new[] { feature[i].A, feature[i].B })
            {
                if (!byVertex.TryGetValue(v, out List<int>? l))
                {
                    byVertex[v] = l = [];
                }

                l.Add(i);
            }
        }

        var used = new bool[feature.Count];
        var edges = new List<MeshEdge>();

        void Walk(int startVertex, int firstEdge)
        {
            var chain = new List<int> { startVertex };
            int vertex = startVertex, edge = firstEdge;
            bool closed = false;
            while (true)
            {
                used[edge] = true;
                int next = feature[edge].A == vertex ? feature[edge].B : feature[edge].A;
                chain.Add(next);
                vertex = next;
                if (vertex == startVertex)
                {
                    closed = true;
                    break;
                }

                List<int> around = byVertex[vertex];
                if (around.Count != 2)
                {
                    break;
                }

                int following = around[0] == edge ? around[1] : around[0];
                if (used[following])
                {
                    break;
                }

                edge = following;
            }

            edges.Add(MakeEdge(edges.Count, chain.Select(i => points[i]).ToList(), closed));
        }

        // primeiro as pontas (cadeias abertas), depois os laços
        foreach ((int v, List<int> list) in byVertex.OrderBy(k => k.Key))
        {
            if (list.Count == 2)
            {
                continue;
            }

            foreach (int e in list)
            {
                if (!used[e])
                {
                    Walk(v, e);
                }
            }
        }

        for (int e = 0; e < feature.Count; e++)
        {
            if (!used[e])
            {
                Walk(feature[e].A, e);
            }
        }

        return edges;
    }

    private static MeshEdge MakeEdge(int id, List<Point3> pts, bool closed)
    {
        double length = 0;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            length += pts[i].DistanceTo(pts[i + 1]);
        }

        Point3 mid = Point3.Lerp(pts[0], pts[^1], 0.5);
        double dev = 0;
        Point3 d0 = pts[^1] - pts[0];
        double l0 = Math.Sqrt(d0.Dot(d0));
        if (!closed && l0 > 1e-9)
        {
            foreach (Point3 p in pts)
            {
                Point3 c = ViewCamera.Cross(p - pts[0], d0);
                dev = Math.Max(dev, Math.Sqrt(c.Dot(c)) / l0);
            }

            if (dev <= 1e-4 + (1e-6 * length))
            {
                return new MeshEdge(id, EdgeKind.Line, pts, false, length, mid);
            }
        }

        // círculo / arco: plano pelos pontos + ajuste de círculo
        if (pts.Count >= (closed ? 8 : 5))
        {
            var ring = closed ? pts.Take(pts.Count - 1).ToList() : pts;
            Point3 g = new(ring.Average(p => p.X), ring.Average(p => p.Y), ring.Average(p => p.Z));
            Point3 n = Point3.Origin;
            for (int i = 0; i < ring.Count; i++)
            {
                Point3 a = ring[i] - g, b = ring[(i + 1) % ring.Count] - g;
                Point3 c = ViewCamera.Cross(a, b);
                n = new Point3(n.X + c.X, n.Y + c.Y, n.Z + c.Z);
            }

            double nl = Math.Sqrt(n.Dot(n));
            if (nl > 1e-9)
            {
                n = new Point3(n.X / nl, n.Y / nl, n.Z / nl);
                (Point3 u, Point3 v) = Basis(n);
                var flat = ring.Select(p => ((p - g).Dot(u), (p - g).Dot(v))).ToList();
                double planeDev = ring.Max(p => Math.Abs((p - g).Dot(n)));
                if (FitCircle(flat, out double cx, out double cy, out double r) && r > 0 && planeDev < 0.01 * r + 1e-6
                    && flat.All(p => Math.Abs(Math.Sqrt(((p.Item1 - cx) * (p.Item1 - cx)) + ((p.Item2 - cy) * (p.Item2 - cy))) - r) < 0.01 * r + 1e-6))
                {
                    Point3 center = g + Scale(u, cx) + Scale(v, cy);
                    return new MeshEdge(id, closed ? EdgeKind.Circle : EdgeKind.Arc, pts, closed, length, center, r * 2, n);
                }
            }
        }

        return new MeshEdge(id, EdgeKind.Curve, pts, closed, length, mid);
    }

    // ---------------------------------------------------------------- matemática

    /// <summary>Vértice soldado: dois pontos a menos de 0,0001 mm são o mesmo.</summary>
    internal static (long, long, long) Key(Point3 p) => ((long)Math.Round(p.X * 1e4), (long)Math.Round(p.Y * 1e4), (long)Math.Round(p.Z * 1e4));

    private static int Weld(Dictionary<(long, long, long), int> ids, List<Point3> points, Point3 p)
    {
        (long, long, long) key = Key(p);
        if (!ids.TryGetValue(key, out int id))
        {
            id = points.Count;
            ids[key] = id;
            points.Add(p);
        }

        return id;
    }

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static Point3 Scale(Point3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);

    private static (Point3 U, Point3 V) Basis(Point3 n)
    {
        Point3 helper = Math.Abs(n.Z) < 0.9 ? new Point3(0, 0, 1) : new Point3(1, 0, 0);
        Point3 u = ViewCamera.Normalize(ViewCamera.Cross(helper, n));
        Point3 v = ViewCamera.Cross(n, u);
        return (u, v);
    }

    /// <summary>Círculo por mínimos quadrados (Kasa), com os pontos centralizados antes.</summary>
    private static bool FitCircle(List<(double X, double Y)> pts, out double cx, out double cy, out double r)
    {
        cx = cy = r = 0;
        if (pts.Count < 3)
        {
            return false;
        }

        double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y);
        double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, sxz = 0, syz = 0, sz = 0;
        foreach ((double px, double py) in pts)
        {
            double x = px - mx, y = py - my, z = (x * x) + (y * y);
            sxx += x * x;
            sxy += x * y;
            syy += y * y;
            sx += x;
            sy += y;
            sxz += x * z;
            syz += y * z;
            sz += z;
        }

        // [sxx sxy sx][D]   [-sxz]
        // [sxy syy sy][E] = [-syz]
        // [sx  sy  n ][F]   [-sz ]
        double n = pts.Count;
        double det = (sxx * ((syy * n) - (sy * sy))) - (sxy * ((sxy * n) - (sy * sx))) + (sx * ((sxy * sy) - (syy * sx)));
        if (Math.Abs(det) < 1e-18)
        {
            return false;
        }

        double d = ((-sxz * ((syy * n) - (sy * sy))) - (sxy * ((-syz * n) - (sy * -sz))) + (sx * ((-syz * sy) - (syy * -sz)))) / det;
        double e = ((sxx * ((-syz * n) - (sy * -sz))) - (-sxz * ((sxy * n) - (sy * sx))) + (sx * ((sxy * -sz) - (-syz * sx)))) / det;
        double f = ((sxx * ((syy * -sz) - (-syz * sy))) - (sxy * ((sxy * -sz) - (-syz * sx))) + (-sxz * ((sxy * sy) - (syy * sx)))) / det;
        double ccx = -d / 2, ccy = -e / 2;
        double rr = (ccx * ccx) + (ccy * ccy) - f;
        if (rr <= 0)
        {
            return false;
        }

        cx = ccx + mx;
        cy = ccy + my;
        r = Math.Sqrt(rr);
        return true;
    }

    /// <summary>Autovetor do menor autovalor de uma matriz 3×3 simétrica (Jacobi).</summary>
    private static Point3 SmallestEigenvector(double[,] a)
    {
        var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (int sweep = 0; sweep < 50; sweep++)
        {
            double off = Math.Abs(a[0, 1]) + Math.Abs(a[0, 2]) + Math.Abs(a[1, 2]);
            if (off < 1e-14)
            {
                break;
            }

            for (int p = 0; p < 2; p++)
            {
                for (int q = p + 1; q < 3; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-18)
                    {
                        continue;
                    }

                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt((theta * theta) + 1));
                    double c = 1 / Math.Sqrt((t * t) + 1), s = t * c;
                    for (int k = 0; k < 3; k++)
                    {
                        double akp = a[k, p], akq = a[k, q];
                        a[k, p] = (c * akp) - (s * akq);
                        a[k, q] = (s * akp) + (c * akq);
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        double apk = a[p, k], aqk = a[q, k];
                        a[p, k] = (c * apk) - (s * aqk);
                        a[q, k] = (s * apk) + (c * aqk);
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        double vkp = v[k, p], vkq = v[k, q];
                        v[k, p] = (c * vkp) - (s * vkq);
                        v[k, q] = (s * vkp) + (c * vkq);
                    }
                }
            }
        }

        int min = 0;
        for (int i = 1; i < 3; i++)
        {
            if (a[i, i] < a[min, min])
            {
                min = i;
            }
        }

        return ViewCamera.Normalize(new Point3(v[0, min], v[1, min], v[2, min]));
    }

    /// <summary>Möller–Trumbore, dos dois lados; distância ao longo do raio ou −1.</summary>
    internal static double RayTriangle(Point3 o, Point3 d, Point3 a, Point3 b, Point3 c)
    {
        Point3 e1 = b - a, e2 = c - a;
        Point3 p = ViewCamera.Cross(d, e2);
        double det = Dot(e1, p);
        if (Math.Abs(det) < 1e-12)
        {
            return -1;
        }

        double inv = 1 / det;
        Point3 s = o - a;
        double u = Dot(s, p) * inv;
        if (u < 0 || u > 1)
        {
            return -1;
        }

        Point3 q = ViewCamera.Cross(s, e1);
        double v = Dot(d, q) * inv;
        if (v < 0 || u + v > 1)
        {
            return -1;
        }

        double t = Dot(e2, q) * inv;
        return t > 1e-9 ? t : -1;
    }

    /// <summary>Ponto do raio mais perto do segmento: distância ao longo do raio e distância entre os dois.</summary>
    private static (double T, double Distance) RaySegment(Point3 o, Point3 d, Point3 a, Point3 b)
    {
        Point3 e = b - a, w = o - a;
        double dd = Dot(d, d), de = Dot(d, e), ee = Dot(e, e), dw = Dot(d, w), ew = Dot(e, w);
        double den = (dd * ee) - (de * de);
        double s = ee < 1e-18 ? 0 : (den < 1e-12 * dd * ee ? 0 : ((dd * ew) - (de * dw)) / den);
        s = Math.Clamp(s, 0, 1);
        double t = (de * s - dw) / dd;
        if (t <= 0)
        {
            return (-1, double.MaxValue);
        }

        Point3 onRay = new(o.X + (d.X * t), o.Y + (d.Y * t), o.Z + (d.Z * t));
        Point3 onSeg = new(a.X + (e.X * s), a.Y + (e.Y * s), a.Z + (e.Z * s));
        return (t, onRay.DistanceTo(onSeg));
    }
}

internal static class Point3Math
{
    public static double Dot(this Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
