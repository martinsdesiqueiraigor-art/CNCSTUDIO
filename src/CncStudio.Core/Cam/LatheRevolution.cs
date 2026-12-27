using System.Globalization;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>Eixo de giro da peça no modelo 3D.</summary>
public enum RevolutionAxis { X, Y, Z }

/// <summary>Resultado da leitura 3D: os contornos (como os do DXF), o eixo usado e a meia seção já em retas e arcos.</summary>
public sealed record LatheRevolutionResult(LatheContourSet? Contours, string? Error, RevolutionAxis Axis, IReadOnlyList<Segment2> Chain)
{
    public bool Ok => Contours is not null;

    /// <summary>CAM-GEOM-01: a malha na posição do 3D do torno (X da cena = Z do desenho, frente em 0), para escolher as faces nela.</summary>
    public TriangleMesh? Placed { get; init; }
}

/// <summary>
/// TORNO-3D-01: perfil do torno a partir da malha de uma peça de revolução (STL, ou STEP já em malha). Acha o eixo, corta a malha
/// pelo meio plano do eixo num meridiano da malha (sem a flecha das facetas), junta as retinhas em retas e arcos e entrega a meia
/// seção ao <see cref="LatheContours.FromChains"/>, que separa fora, face e furo como no DXF. Frente da peça em Z0, peça para Z negativo.
/// </summary>
public static class LatheRevolution
{
    /// <summary>Tolerância das retas e arcos (mm).</summary>
    public const double FitTolerance = 0.01;

    // facetas com a normal mais torta que isto (seno) não são de revolução: rasgo, furo transversal, sextavado
    private const double TwistLimit = 0.2;

    // aresta que abre menos que 40° em volta do eixo é faceta de círculo; acima disso é face plana de verdade (sextavado)
    private const double ChordCos = 0.766;
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static LatheRevolutionResult FromMesh(TriangleMesh mesh, RevolutionAxis? axis = null, bool flip = false)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.TriangleCount == 0)
        {
            return new LatheRevolutionResult(null, "O modelo não tem triângulos.", axis ?? RevolutionAxis.Z, []);
        }

        Point3 center = new((mesh.Bounds.Min.X + mesh.Bounds.Max.X) / 2, (mesh.Bounds.Min.Y + mesh.Bounds.Max.Y) / 2, (mesh.Bounds.Min.Z + mesh.Bounds.Max.Z) / 2);
        RevolutionAxis chosen = axis ?? BestAxis(mesh, center);
        Frame frame = Frame.Of(chosen, RingCenter(mesh, chosen, center), flip);
        double scale = Math.Max(mesh.Size.X, Math.Max(mesh.Size.Y, mesh.Size.Z));
        if (Twist(mesh, frame, out _) > 0.15)
        {
            return new LatheRevolutionResult(null, $"O modelo não parece de revolução em torno do eixo {chosen}. Troque o eixo.", chosen, []);
        }

        // triângulos que não são de revolução: viram aviso e o corte foge deles
        var twisted = new List<int>();
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            if (TriangleTwist(mesh.Triangle(i), frame) is { } t && t > TwistLimit)
            {
                twisted.Add(i);
            }
        }

        // corta em alguns meridianos espalhados, longe dos detalhes que não são de revolução, e fica com o corte que a maioria dá
        // (rasgo ou ressalto num lado só fica de fora). Corte partido em pedaços (passou por um furo) só vale se não houver inteiro.
        List<Point2>? polyline = null;
        int best = -1;
        var cuts = CutAngles(mesh, frame, twisted, scale * 1e-5)
            .Select(a => (Line: Chain(Section(mesh, frame, a, scale * 1e-6), scale * 1e-5, out bool whole), Whole: whole))
            .Where(c => c.Line is { Count: >= 2 })
            .Select(c => (Line: c.Line!, c.Whole, Key: Math.Round(PathLength(c.Line!) / (scale * 1e-4))))
            .ToList();
        if (cuts.Any(c => c.Whole))
        {
            cuts.RemoveAll(c => !c.Whole);
        }

        foreach (var group in cuts.GroupBy(c => c.Key))
        {
            if (group.Count() > best)
            {
                best = group.Count();
                polyline = group.First().Line;
            }
        }

        if (polyline is null)
        {
            return new LatheRevolutionResult(null, "Não deu para cortar o modelo pelo eixo (malha aberta ou com furos).", chosen, []);
        }

        // frente em Z0
        double zMax = polyline.Max(p => p.X);
        polyline = [.. polyline.Select(p => new Point2(p.X - zMax, Math.Max(0, p.Y)))];
        polyline = DropBackFace(polyline, scale * 1e-5);
        List<Segment2> chain = [.. Fit(polyline, FitTolerance).Select(Rounded)];
        var byLayer = new Dictionary<string, IReadOnlyList<IReadOnlyList<Segment2>>> { ["0"] = [chain] };
        LatheContourSet? set = LatheContours.FromChains(byLayer, false, out string? error);
        if (set is null)
        {
            return new LatheRevolutionResult(null, error?.Replace("O DXF", "O modelo", StringComparison.Ordinal), chosen, chain);
        }

        var warnings = set.Warnings.ToList();
        if (twisted.Count > 0)
        {
            double z0 = double.MaxValue, z1 = double.MinValue;
            foreach (int i in twisted)
            {
                var (a, b, c) = mesh.Triangle(i);
                foreach (Point3 p in new[] { a, b, c })
                {
                    double z = frame.Axial(p) - zMax;
                    z0 = Math.Min(z0, z);
                    z1 = Math.Max(z1, z);
                }
            }

            warnings.Add($"Não é de revolução entre Z{F(z0)} e Z{F(z1)} (rasgo, furo fora do eixo ou faces planas): o perfil usa o corte que foge desse detalhe.");
        }

        return new LatheRevolutionResult(set with { Warnings = warnings }, null, chosen, chain) { Placed = Place(mesh, frame, zMax) };
    }

    /// <summary>Gira a malha para o eixo do torno (sem espelhar, mesmo virada) e leva a frente ao Z0.</summary>
    private static TriangleMesh Place(TriangleMesh mesh, Frame frame, double zMax)
    {
        Point3 To(Point3 p)
        {
            (double u, double v) = frame.Radial(p);
            return Scene.SceneMeshes.LatheToWorld(new Point3(u, frame.Flip ? -v : v, frame.Axial(p) - zMax));
        }

        return new TriangleMesh(Enumerable.Range(0, mesh.TriangleCount).Select(i =>
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(i);
            return (To(a), To(b), To(c));
        }));
    }

    /// <summary>Eixo com as facetas mais "de revolução" (normal no plano do eixo).</summary>
    private static RevolutionAxis BestAxis(TriangleMesh mesh, Point3 center) =>
        new[] { RevolutionAxis.X, RevolutionAxis.Y, RevolutionAxis.Z }
            .OrderBy(a => Twist(mesh, Frame.Of(a, RingCenter(mesh, a, center), false), out _))
            .ThenBy(a => Frame.Of(a, center, false).Roundness(mesh))
            .First();

    /// <summary>
    /// Centro do eixo pelos anéis de vértices: numa peça de revolução, os vértices de cada Z formam anéis completos, cuja média cai no
    /// eixo. Mediana das médias dos Z com 6 vértices ou mais (ressalto ou rasgo num lado não puxa o centro, como puxaria a caixa).
    /// </summary>
    private static Point3 RingCenter(TriangleMesh mesh, RevolutionAxis axis, Point3 boxCenter)
    {
        var box = Frame.Of(axis, boxCenter, false);
        double tol = Math.Max(mesh.Size.X, Math.Max(mesh.Size.Y, mesh.Size.Z)) * 1e-5;
        var rings = new Dictionary<long, HashSet<(long, long)>>();
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            var (a, b, c) = mesh.Triangle(i);
            foreach (Point3 p in new[] { a, b, c })
            {
                (double u, double v) = box.Radial(p);
                long z = (long)Math.Round(box.Axial(p) / tol);
                (rings.TryGetValue(z, out var set) ? set : rings[z] = []).Add(((long)Math.Round(u / tol), (long)Math.Round(v / tol)));
            }
        }

        var means = rings.Values.Where(r => r.Count >= 6)
            .Select(r => (U: r.Average(q => q.Item1 * tol), V: r.Average(q => q.Item2 * tol)))
            .ToList();
        if (means.Count == 0)
        {
            return boxCenter;
        }

        double mu = Median(means.Select(m => m.U)), mv = Median(means.Select(m => m.V));
        return axis switch
        {
            RevolutionAxis.X => new Point3(boxCenter.X, boxCenter.Y + mu, boxCenter.Z + mv),
            RevolutionAxis.Y => new Point3(boxCenter.X + mv, boxCenter.Y, boxCenter.Z + mu),
            _ => new Point3(boxCenter.X + mu, boxCenter.Y + mv, boxCenter.Z),
        };
    }

    private static double Median(IEnumerable<double> values)
    {
        var list = values.OrderBy(x => x).ToList();
        return list.Count % 2 == 1 ? list[list.Count / 2] : (list[(list.Count / 2) - 1] + list[list.Count / 2]) / 2;
    }

    /// <summary>Média (pela área) do quanto a normal das facetas sai do plano do eixo: 0 = peça de revolução.</summary>
    private static double Twist(TriangleMesh mesh, Frame frame, out double area)
    {
        double sum = 0;
        area = 0;
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            var tri = mesh.Triangle(i);
            if (TriangleTwist(tri, frame) is { } t)
            {
                double a = Area(tri);
                sum += t * a;
                area += a;
            }
        }

        return area > 0 ? sum / area : 1;
    }

    private static double? TriangleTwist((Point3 A, Point3 B, Point3 C) tri, Frame frame)
    {
        Point3 n = Cross(tri.B - tri.A, tri.C - tri.A);
        double nl = Len(n);
        Point3 g = new((tri.A.X + tri.B.X + tri.C.X) / 3, (tri.A.Y + tri.B.Y + tri.C.Y) / 3, (tri.A.Z + tri.B.Z + tri.C.Z) / 3);
        (double u, double v) = frame.Radial(g);
        double r = Math.Sqrt((u * u) + (v * v));
        if (nl < 1e-12 || r < 1e-9)
        {
            return null;
        }

        // direção tangente (em volta do eixo) no centro do triângulo
        Point3 t = frame.Tangent(u / r, v / r);
        return Math.Abs(Dot(n, t)) / nl;
    }

    /// <summary>
    /// Ângulos do corte: meridianos da malha que passam por mais anéis de vértices, para os raios saírem exatos, espalhados (20° ou
    /// mais entre eles), até 8. Os que cruzam um detalhe que não é de revolução (furo fora do eixo, rasgo) só entram se não houver outro.
    /// </summary>
    private static List<double> CutAngles(TriangleMesh mesh, Frame frame, IReadOnlyList<int> twisted, double tol)
    {
        double rMax = 0;
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            var (a, b, c) = mesh.Triangle(i);
            foreach (Point3 p in new[] { a, b, c })
            {
                (double u, double v) = frame.Radial(p);
                rMax = Math.Max(rMax, Math.Sqrt((u * u) + (v * v)));
            }
        }

        // anéis (Z, raio) que têm vértice em cada ângulo
        var rings = new Dictionary<long, HashSet<(long, long)>>();
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            var (a, b, c) = mesh.Triangle(i);
            foreach (Point3 p in new[] { a, b, c })
            {
                (double u, double v) = frame.Radial(p);
                double r = Math.Sqrt((u * u) + (v * v));
                if (r > rMax * 0.05)
                {
                    long key = AngleKey(Math.Atan2(v, u));
                    (rings.TryGetValue(key, out var set) ? set : rings[key] = []).Add(((long)Math.Round(frame.Axial(p) / tol), (long)Math.Round(r / tol)));
                }
            }
        }

        bool[] detail = DetailAngles(mesh, frame, twisted);
        List<long> ordered = [.. rings.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => Math.Abs(kv.Key)).Select(kv => kv.Key)];
        List<long> clean = [.. ordered.Where(k => !detail[Slot(k)])];
        var chosen = new List<long>();
        foreach (long key in clean.Count > 0 ? clean : ordered)
        {
            if (chosen.All(k => AngleGap(k, key) >= 2000))
            {
                chosen.Add(key);
                if (chosen.Count == 8)
                {
                    break;
                }
            }
        }

        return chosen.Count == 0 ? [0.0] : [.. chosen.Select(k => k / 100.0 * Math.PI / 180)];
    }

    /// <summary>Ângulo em centésimos de grau, de -17999 a 18000.</summary>
    private static long AngleKey(double radians)
    {
        long key = (long)Math.Round(radians * 180 / Math.PI * 100);
        return key == -18000 ? 18000 : key;
    }

    /// <summary>Casa de 0,1° (0 a 3599) de um ângulo em centésimos de grau.</summary>
    private static int Slot(long key) => (int)((((key + 36000) % 36000) / 10) % 3600);

    /// <summary>
    /// Casas de 0,1° cobertas pelos triângulos que não são de revolução. Vão de até 5° entre duas cobertas também conta: a parede de um
    /// furo paralelo ao eixo fica de frente para o eixo no meio dele, e ali parece de revolução.
    /// </summary>
    private static bool[] DetailAngles(TriangleMesh mesh, Frame frame, IReadOnlyList<int> twisted)
    {
        const int slots = 3600, gapLimit = 50;
        bool[] hit = new bool[slots];
        foreach (int i in twisted)
        {
            var (a, b, c) = mesh.Triangle(i);
            double[] deg = [.. new[] { a, b, c }.Select(p =>
            {
                (double u, double v) = frame.Radial(p);
                return Math.Atan2(v, u) * 180 / Math.PI;
            })];

            // os três ângulos perto do primeiro (sem a volta de ±180°)
            double lo = deg[0], hi = deg[0];
            foreach (double d in deg.Skip(1))
            {
                double near = deg[0] + Math.IEEERemainder(d - deg[0], 360);
                lo = Math.Min(lo, near);
                hi = Math.Max(hi, near);
            }

            for (int k = (int)Math.Floor(lo * 10) - 1; k <= (int)Math.Ceiling(hi * 10) + 1; k++)
            {
                hit[((k % slots) + slots) % slots] = true;
            }
        }

        int first = Array.IndexOf(hit, true);
        if (first < 0)
        {
            return hit;
        }

        int last = first;
        for (int k = first + 1; k <= first + slots; k++)
        {
            if (!hit[k % slots])
            {
                continue;
            }

            if (k - last <= gapLimit)
            {
                for (int j = last + 1; j < k; j++)
                {
                    hit[j % slots] = true;
                }
            }

            last = k;
        }

        return hit;
    }

    private static long AngleGap(long a, long b)
    {
        long d = Math.Abs(a - b) % 36000;
        return Math.Min(d, 36000 - d);
    }

    private static double PathLength(List<Point2> line)
    {
        double sum = 0;
        for (int i = 1; i < line.Count; i++)
        {
            sum += line[i].DistanceTo(line[i - 1]);
        }

        return sum;
    }

    private static double Side(Frame f, Point3 p, double cu, double cv)
    {
        (double u, double v) = f.Radial(p);
        return (-cv * u) + (cu * v);
    }

    /// <summary>Corta a malha pelo meio plano do eixo no ângulo dado: pedaços em (Z, raio), raio ≥ 0.</summary>
    private static List<(Point2 A, Point2 B)> Section(TriangleMesh mesh, Frame frame, double angle, double eps)
    {
        double cu = Math.Cos(angle), cv = Math.Sin(angle);
        Point2 ToZr(Point3 q)
        {
            (double u, double v) = frame.Radial(q);
            return new Point2(frame.Axial(q), (cu * u) + (cv * v));
        }

        // Aresta curta entre dois meridianos: o ponto do meio fica na corda, abaixo do raio verdadeiro. Na mesma roda de vértices, ou na
        // parede de um cilindro ou cone, o raio certo é o das pontas (Ø44 saía 43,996 quando o meridiano do corte não era o do cilindro).
        Point2 OnEdge(Point3 a, Point3 b, double t)
        {
            Point2 cut = ToZr(Point3.Lerp(a, b, t));
            (double au, double av) = frame.Radial(a);
            (double bu, double bv) = frame.Radial(b);
            double ra = Math.Sqrt((au * au) + (av * av)), rb = Math.Sqrt((bu * bu) + (bv * bv));
            bool ring = Math.Abs(ra - rb) < eps, wall = Math.Abs(frame.Axial(a) - frame.Axial(b)) > eps;
            bool near = ((au * bu) + (av * bv)) > ra * rb * ChordCos;
            return cut.Y > 0 && near && (ring || wall) ? new Point2(cut.X, ra + ((rb - ra) * t)) : cut;
        }

        var result = new List<(Point2, Point2)>();
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            var (a, b, c) = mesh.Triangle(i);
            Point3[] p = [a, b, c];
            double[] d = [.. p.Select(q => Side(frame, q, cu, cv))];
            for (int k = 0; k < 3; k++)
            {
                if (Math.Abs(d[k]) < eps)
                {
                    d[k] = 0;
                }
            }

            var hits = new List<Point2>();
            for (int k = 0; k < 3; k++)
            {
                int j = (k + 1) % 3;
                if (d[k] == 0)
                {
                    hits.Add(ToZr(p[k]));
                }

                if ((d[k] < 0 && d[j] > 0) || (d[k] > 0 && d[j] < 0))
                {
                    hits.Add(OnEdge(p[k], p[j], d[k] / (d[k] - d[j])));
                }
            }

            if (hits.Count != 2 || d.All(x => x == 0))
            {
                continue;
            }

            Point2 s = hits[0], e = hits[1];
            if (s.Y < 0 && e.Y < 0)
            {
                continue;
            }

            // corta no eixo (face que atravessa o eixo)
            if (s.Y < 0 || e.Y < 0)
            {
                double t = s.Y / (s.Y - e.Y);
                Point2 onAxis = new(s.X + ((e.X - s.X) * t), 0);
                (s, e) = s.Y < 0 ? (onAxis, e) : (s, onAxis);
            }

            if (s.DistanceTo(e) > eps)
            {
                result.Add((s, e));
            }
        }

        return result;
    }

    /// <summary>Encadeia os pedaços (sem repetidos) numa linha só: começa numa ponta solta; sem ponta (laço), começa em qualquer nó.</summary>
    /// <remarks><paramref name="whole"/>: a linha usou todos os pedaços (corte inteiro, sem parte solta).</remarks>
    private static List<Point2>? Chain(List<(Point2 A, Point2 B)> pieces, double tol, out bool whole)
    {
        whole = false;
        // nós iguais dentro da tolerância (procura nas casas vizinhas da grade)
        var grid = new Dictionary<(long, long), List<int>>();
        var nodes = new List<Point2>();
        int Id(Point2 p)
        {
            long gx = (long)Math.Floor(p.X / tol), gy = (long)Math.Floor(p.Y / tol);
            for (long dx = -1; dx <= 1; dx++)
            {
                for (long dy = -1; dy <= 1; dy++)
                {
                    if (grid.TryGetValue((gx + dx, gy + dy), out var cell))
                    {
                        foreach (int k in cell)
                        {
                            if (nodes[k].DistanceTo(p) <= tol)
                            {
                                return k;
                            }
                        }
                    }
                }
            }

            int id = nodes.Count;
            nodes.Add(p);
            (grid.TryGetValue((gx, gy), out var list) ? list : grid[(gx, gy)] = []).Add(id);
            return id;
        }

        var edges = new HashSet<(int, int)>();
        foreach (var (a, b) in pieces)
        {
            int i = Id(a), j = Id(b);
            if (i != j)
            {
                edges.Add(i < j ? (i, j) : (j, i));
            }
        }

        if (edges.Count == 0)
        {
            return null;
        }

        var adj = new Dictionary<int, List<int>>();
        foreach (var (i, j) in edges)
        {
            (adj.TryGetValue(i, out var li) ? li : adj[i] = []).Add(j);
            (adj.TryGetValue(j, out var lj) ? lj : adj[j] = []).Add(i);
        }

        // ponta solta mais perto do eixo (meia seção de peça maciça começa no eixo)
        int start = adj.Where(kv => kv.Value.Count == 1).Select(kv => kv.Key).OrderBy(k => nodes[k].Y).ThenByDescending(k => nodes[k].X).DefaultIfEmpty(-1).First();
        if (start < 0)
        {
            start = adj.Keys.OrderBy(k => nodes[k].X).ThenBy(k => nodes[k].Y).First();
        }

        var used = new HashSet<(int, int)>();
        var path = new List<int> { start };
        int cur = start;
        while (true)
        {
            int next = -1;
            foreach (int n in adj[cur])
            {
                var key = cur < n ? (cur, n) : (n, cur);
                if (!used.Contains(key))
                {
                    next = n;
                    used.Add(key);
                    break;
                }
            }

            if (next < 0)
            {
                break;
            }

            path.Add(next);
            cur = next;
        }

        whole = used.Count == edges.Count;
        return [.. path.Select(i => nodes[i])];
    }

    /// <summary>
    /// Tira a face de trás (retas radiais no Z mínimo, numa ponta da linha) e, num laço (furo passante), abre o laço nela; a peça
    /// acaba no Z mínimo, como no DXF. O que fica é a meia seção de frente: fora, face, furo.
    /// </summary>
    private static List<Point2> DropBackFace(List<Point2> line, double tol)
    {
        double zMin = line.Min(p => p.X);
        bool AtBack(Point2 p) => Math.Abs(p.X - zMin) < tol;
        bool closed = line.Count > 2 && line[0].DistanceTo(line[^1]) < tol;
        if (closed)
        {
            line.RemoveAt(line.Count - 1);
            int n = line.Count;
            // começa logo depois do trecho de trás: gira o laço até o ponto i estar atrás e o i+1 não
            int k = Enumerable.Range(0, n).FirstOrDefault(i => AtBack(line[i]) && !AtBack(line[(i + 1) % n]), -1);
            if (k < 0)
            {
                return line;
            }

            var rotated = Enumerable.Range(0, n).Select(i => line[(k + i) % n]).ToList();
            while (rotated.Count > 2 && AtBack(rotated[^1]) && AtBack(rotated[^2]))
            {
                rotated.RemoveAt(rotated.Count - 1);
            }

            return rotated;
        }

        while (line.Count > 2 && AtBack(line[0]) && AtBack(line[1]))
        {
            line.RemoveAt(0);
        }

        while (line.Count > 2 && AtBack(line[^1]) && AtBack(line[^2]))
        {
            line.RemoveAt(line.Count - 1);
        }

        return line;
    }

    /// <summary>Junta a linha de pontos em retas e arcos com a tolerância dada (pontos sobre o perfil verdadeiro).</summary>
    public static List<Segment2> Fit(IReadOnlyList<Point2> pts, double tol)
    {
        var points = new List<Point2> { pts[0] };
        foreach (Point2 p in pts.Skip(1))
        {
            if (p.DistanceTo(points[^1]) > tol * 1e-3)
            {
                points.Add(p);
            }
        }

        var result = new List<Segment2>();
        int i = 0;
        while (i < points.Count - 1)
        {
            // a reta mais longa a partir de i
            int line = i + 1;
            while (line + 1 < points.Count && FitsLine(points, i, line + 1, tol / 10))
            {
                line++;
            }

            // o arco mais longo (3 pontos ou mais, sem virar reta)
            int arc = i;
            Point2 arcCenter = default;
            for (int j = i + 2; j < points.Count; j++)
            {
                if (ArcThrough(points, i, j, tol) is { } c)
                {
                    arc = j;
                    arcCenter = c;
                }
                else if (j - i > 3)
                {
                    break;
                }
            }

            if (arc > line && arc - i >= 3)
            {
                Point2 s = points[i], e = points[arc], m = points[(i + arc) / 2];
                bool ccw = Cross2(m - s, e - m) > 0;
                result.Add(Segment2.Arc(s, e, arcCenter, ccw));
                i = arc;
            }
            else
            {
                result.Add(Segment2.Line(points[i], points[line]));
                i = line;
            }
        }

        return result;
    }

    private static bool FitsLine(List<Point2> p, int i, int j, double tol)
    {
        Point2 a = p[i], d = p[j] - a;
        double len = d.Length;
        if (len < 1e-12)
        {
            return false;
        }

        for (int k = i + 1; k < j; k++)
        {
            Point2 w = p[k] - a;
            double t = w.Dot(d) / (len * len);
            if (t < 0 || t > 1 || Math.Abs(Cross2(d, w)) / len > tol)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Centro do arco pelo primeiro, do meio e último ponto, se todos os pontos de i a j cabem nele e andam num sentido só.</summary>
    private static Point2? ArcThrough(List<Point2> p, int i, int j, double tol)
    {
        Point2 a = p[i], b = p[(i + j) / 2], c = p[j];
        double d = 2 * Cross2(b - a, c - a);
        if (Math.Abs(d) < 1e-12)
        {
            return null;
        }

        double a2 = a.Dot(a), b2 = b.Dot(b), c2 = c.Dot(c);
        Point2 center = new(((a2 * (b.Y - c.Y)) + (b2 * (c.Y - a.Y)) + (c2 * (a.Y - b.Y))) / d, ((a2 * (c.X - b.X)) + (b2 * (a.X - c.X)) + (c2 * (b.X - a.X))) / d);
        double r = center.DistanceTo(a);
        if (r > 1e4)
        {
            return null;
        }

        double sign = Math.Sign(Cross2(b - a, c - b));
        double minStep = double.MaxValue, maxStep = 0;
        for (int k = i; k < j; k++)
        {
            double step = Math.Abs(Math.Atan2(Cross2(p[k] - center, p[k + 1] - center), (p[k] - center).Dot(p[k + 1] - center)));
            minStep = Math.Min(minStep, step);
            maxStep = Math.Max(maxStep, step);

            if (Math.Abs(center.DistanceTo(p[k + 1]) - r) > tol)
            {
                return null;
            }

            // sempre no mesmo sentido; retinha de mais de 30° não é faceta de arco
            Point2 da = p[k] - center, db = p[k + 1] - center;
            if (Math.Sign(Cross2(da, db)) != sign || da.Dot(db) < r * r * Math.Cos(Math.PI / 6))
            {
                return null;
            }
        }

        // facetas de arco têm passos parecidos; reta comprida seguida do começo de um arco, não
        if (maxStep > 3 * minStep)
        {
            return null;
        }

        // arco de mais de meia volta não existe num perfil de torno
        return Math.Abs(Cross2(a - center, c - center)) < 1e-12 && (a - center).Dot(c - center) < 0 ? null : center;
    }

    /// <summary>Medidas em décimo de mícron: tira o ruído do float do STL (face da frente em Z0 exato, retas radiais retas).</summary>
    private static Segment2 Rounded(Segment2 s)
    {
        static Point2 R(Point2 p) => new(Math.Round(p.X, 4) + 0.0, Math.Round(p.Y, 4) + 0.0);
        return s with { Start = R(s.Start), End = R(s.End), Center = s.IsArc ? R(s.Center) : s.Center };
    }

    private static double Cross2(Point2 a, Point2 b) => (a.X * b.Y) - (a.Y * b.X);

    private static Point3 Cross(Point3 a, Point3 b) => new((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static double Len(Point3 a) => Math.Sqrt(Dot(a, a));

    private static double Area((Point3 A, Point3 B, Point3 C) t) => Len(Cross(t.B - t.A, t.C - t.A)) / 2;

    private static string F(double v) => v.ToString("0.##", Br);

    /// <summary>Eixo e as duas direções radiais (u, v), com o centro da caixa no eixo.</summary>
    private readonly record struct Frame(RevolutionAxis Axis, Point3 Center, bool Flip)
    {
        public static Frame Of(RevolutionAxis axis, Point3 center, bool flip) => new(axis, center, flip);

        public double Axial(Point3 p)
        {
            double z = Axis switch { RevolutionAxis.X => p.X - Center.X, RevolutionAxis.Y => p.Y - Center.Y, _ => p.Z - Center.Z };
            return Flip ? -z : z;
        }

        public (double U, double V) Radial(Point3 p)
        {
            Point3 d = p - Center;
            return Axis switch { RevolutionAxis.X => (d.Y, d.Z), RevolutionAxis.Y => (d.Z, d.X), _ => (d.X, d.Y) };
        }

        /// <summary>Tangente (em volta do eixo) na direção radial (cu, cv), no espaço do modelo.</summary>
        public Point3 Tangent(double cu, double cv) => Axis switch
        {
            RevolutionAxis.X => new Point3(0, -cv, cu),
            RevolutionAxis.Y => new Point3(cu, 0, -cv),
            _ => new Point3(-cv, cu, 0),
        };

        /// <summary>Diferença entre as duas medidas radiais da caixa (0 = redondo).</summary>
        public double Roundness(TriangleMesh mesh)
        {
            Point3 s = mesh.Size;
            return Axis switch { RevolutionAxis.X => Math.Abs(s.Y - s.Z), RevolutionAxis.Y => Math.Abs(s.Z - s.X), _ => Math.Abs(s.X - s.Y) };
        }
    }
}

/// <summary>TORNO-3D-01: perfil lido de um modelo 3D: nome do arquivo (sem a pasta), eixo de giro e se a peça foi virada.</summary>
public sealed record LatheModelSource(string FileName, RevolutionAxis Axis, bool Flipped);
