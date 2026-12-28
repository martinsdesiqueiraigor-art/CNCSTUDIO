using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>Transforma as voltas em movimentos e tira o material delas, para o passe seguinte ver o que ficou.</summary>
internal sealed partial class LoopPath(ILoopField field, HeightMap map, CamTool tool, CamLevels levels, double stepOver)
{
    /// <summary>Erro das retas em XY e em Z (mm).</summary>
    private const double ChordError = 0.005;

    /// <summary>Quanto o percurso sobe onde segue a superfície (mm), para a reta com erro não entrar na peça.</summary>
    private const double Lift = 3 * ChordError;

    /// <summary>Menor trecho (mm) ao dividir uma reta; abaixo dele é degrau, e o percurso vai a prumo.</summary>
    private const double MinSplit = 0.03;

    /// <summary>Distância entre os pontos em que a altura é conferida, antes de dividir (mm).</summary>
    private const double Sample = 0.5;

    public List<ToolMove> Moves { get; } = [];

    /// <summary>Maior ângulo da rampa (graus): a entrada dá quantas voltas precisar. Null = a descida toda em uma volta, no ângulo que der.</summary>
    public double? RampLimit { get; init; }

    public double RampAngle { get; private set; }

    public int Plunges { get; private set; }

    /// <summary>Corta as voltas que ainda tiram material; false = nenhuma tirou.</summary>
    public bool Cut(List<List<Point2>> loops, double level)
    {
        bool any = false;
        var waiting = new List<List<Point2>>(loops);
        while (waiting.Count > 0)
        {
            // a volta ligada à que acabou de ser cortada; sem nenhuma, a próxima da lista (de dentro para a borda)
            int pick = 0, start = -1;
            if (any)
            {
                double best = (1.5 * stepOver) + (2 * field.Step);
                for (int i = 0; i < waiting.Count; i++)
                {
                    for (int j = 0; j < waiting[i].Count; j++)
                    {
                        if (Apart(Here, waiting[i][j]) is var d && d < best)
                        {
                            (best, pick, start) = (d, i, j);
                        }
                    }
                }
            }

            if (start < 0 && RampLimit is not null)
            {
                pick = Rampable(waiting, level);
            }

            List<Point2> loop = waiting[pick];
            waiting.RemoveAt(pick);
            List<Point3> path = Follow(Simplify(loop, start), level);
            if (!path.Any(p => field.Gains(new Point2(p.X, p.Y), p.Z)))
            {
                continue;
            }

            List<Point3>? link = start < 0 ? null : Link(path[0], level);
            if (link is null)
            {
                Enter(path);
            }
            else
            {
                Feed(link);
            }

            Feed(path);
            any = true;
        }

        return any;
    }

    /// <summary>
    /// A volta em que entrar: a primeira da lista, ou a vizinha dela se a primeira é curta demais para rampa e não há por onde descer fora do
    /// material (a curta fica para depois).
    /// </summary>
    private int Rampable(List<List<Point2>> waiting, double level)
    {
        double near = (1.5 * stepOver) + (2 * field.Step);
        int pick = 0;
        while (Around(waiting[pick]) < tool.Diameter && !waiting[pick].Exists(p => map.HighestIn(p.X, p.Y, 0, tool.Radius) <= level + (map.CellSize / 4)))
        {
            List<Point2> small = waiting[pick];
            int next = waiting.FindIndex(pick + 1, l => Around(l) > Around(small) && l.Exists(p => Apart(p, small[0]) <= near));
            if (next < 0)
            {
                return 0;
            }

            pick = next;
        }

        return pick;
    }

    private static double Around(List<Point2> loop) => loop.Select((p, i) => Apart(p, loop[(i + 1) % loop.Count])).Sum();

    public void Finish() => Moves.Add(new ToolMove(MoveKind.Rapid, Moves[^1].X, Moves[^1].Y, levels.SafeZ));

    private Point2 Here => new(Moves[^1].X, Moves[^1].Y);

    /// <summary>Liga duas voltas do mesmo passe pelo material, em avanço de corte; null se no caminho há parede ou material alto de fora.</summary>
    private List<Point3>? Link(Point3 to, double level)
    {
        var from = new Point3(Moves[^1].X, Moves[^1].Y, Moves[^1].Z);
        List<Point3> path = Heights([new Point2(from.X, from.Y), new Point2(to.X, to.Y)], level, closed: false);
        double limit = Math.Max(from.Z, to.Z) + (levels.StepDown / 2);
        return path.All(p => p.Z <= limit && field.Clear(new Point2(p.X, p.Y), p.Z)) ? path : null;
    }

    /// <summary>Entrada: desce em avanço até o material e, dele, em rampa ao longo da volta inteira.</summary>
    private void Enter(List<Point3> path)
    {
        // começa onde o material está mais baixo
        int start = 0;
        double lowest = double.PositiveInfinity;
        for (int i = 0; i < path.Count - 1; i++)
        {
            double over = map.HighestIn(path[i].X, path[i].Y, 0, tool.Radius) - path[i].Z;
            if (over < lowest - 1e-6)
            {
                (lowest, start) = (over, i);
            }
        }

        // volta toda no material: antes da rampa, procura ao lado dela um lugar livre para descer
        (int At, Point3 From)? free = Chosen && lowest > map.CellSize / 4 ? Beside(path) : null;
        start = free?.At ?? start;
        if (start > 0)
        {
            List<Point3> turned = [.. path.Skip(start), .. path.Skip(1).Take(start)];
            path.Clear();
            path.AddRange(turned);
        }

        Point3 first = free?.From ?? path[0];
        lowest = free is null ? lowest : 0;
        double drop = lowest > map.CellSize / 4 ? Math.Min(lowest + (map.CellSize / 2), levels.ClearanceZ - first.Z) : 0;
        double length = path.Zip(path.Skip(1)).Sum(p => p.First.DistanceTo(p.Second));
        if (drop > 0 && Straight)
        {
            Straights++;
            drop = 0;
        }

        if (drop > 0 && HelixDiameter is { } diameter)
        {
            if (HelixPlace(path, diameter) is { } place)
            {
                Helix(place.On, place.Center);
                List<Point3> turned = [place.On, .. path.Skip(place.At + 1), .. path.Skip(1).Take(place.At), place.On];
                path.Clear();
                path.AddRange(turned);
                return;
            }

            HelixMisses += length < tool.Diameter ? 0 : 1;
        }

        if (drop > 0 && length < tool.Diameter)
        {
            Plunges++;
            drop = 0;
        }

        Descend(first with { Z = first.Z + drop });
        if (drop <= 0)
        {
            return;
        }

        // voltas inteiras de rampa, para a descida acabar onde a volta começa
        int turns = RampLimit is { } limit ? (int)Math.Max(1, Math.Ceiling((drop / (length * Math.Tan(limit * Math.PI / 180))) - 1e-9)) : 1;
        length *= turns;
        RampAngle = Math.Max(RampAngle, Math.Atan(drop / length) * 180 / Math.PI);
        var ramp = new List<Point3>();
        double walked = 0;
        for (int turn = 0; turn < turns; turn++)
        {
            for (int i = turn == 0 ? 0 : 1; i < path.Count; i++)
            {
                walked += i == 0 ? 0 : path[i - 1].DistanceTo(path[i]);
                ramp.Add(new Point3(path[i].X, path[i].Y, path[i].Z + (drop * Math.Max(0, 1 - (walked / length)))));
            }
        }

        Feed(ramp);
    }

    /// <summary>
    /// Ponto do lado de fora da volta (à esquerda, longe da parede), a até um passo e meio dela, em que a fresa desce sem tocar no material
    /// (fora do bruto ou onde já cortou) e de onde entra na volta de lado.
    /// </summary>
    private (int At, Point3 From)? Beside(List<Point3> path)
    {
        double reach = 1.5 * stepOver;
        (int, Point3)? best = null;
        for (int i = 0; i < path.Count - 1; i++)
        {
            Point3 a = path[i], b = path[i + 1];
            double length = Apart(new Point2(a.X, a.Y), new Point2(b.X, b.Y));
            if (length < 1e-6)
            {
                continue;
            }

            double nx = -(b.Y - a.Y) / length, ny = (b.X - a.X) / length;
            for (double d = field.Step; d < reach; d += field.Step)
            {
                var q = new Point2(a.X + (nx * d), a.Y + (ny * d));
                if (!field.Clear(q, a.Z) || field.Height(q) > a.Z)
                {
                    break;
                }

                if (map.HighestIn(q.X, q.Y, 0, tool.Radius) <= a.Z + 1e-6)
                {
                    (best, reach) = ((i, new Point3(q.X, q.Y, a.Z)), d);
                    break;
                }
            }
        }

        return best;
    }

    private void Feed(List<Point3> path)
    {
        foreach (Point3 p in path)
        {
            var from = new Point3(Moves[^1].X, Moves[^1].Y, Moves[^1].Z);
            double length = from.DistanceTo(p), down = from.Z - p.Z;
            if (length < 1e-6)
            {
                continue;
            }

            Moves.Add(new ToolMove(MoveKind.Feed, p.X, p.Y, p.Z, Feed: FeedFor(length, down)));
            int n = Math.Max(1, (int)Math.Ceiling(length / (map.CellSize / 2)));
            for (int i = 1; i <= n; i++)
            {
                Point3 q = Point3.Lerp(from, p, (double)i / n);
                map.CutProfile(q.X, q.Y, field.Profile, q.Z);
            }
        }
    }

    /// <summary>Avanço do trecho: na descida, a velocidade em Z não passa do avanço em Z da ferramenta.</summary>
    private double FeedFor(double length, double down) =>
        down > 1e-9 ? Math.Max(1, Math.Min(tool.FeedXY, Math.Floor(tool.FeedZ * length / down))) : tool.FeedXY;

    /// <summary>Volta sem os pontos que a reta entre os vizinhos já cobre, começando em <paramref name="start"/>; fecha no primeiro ponto.</summary>
    private static List<Point2> Simplify(List<Point2> loop, int start)
    {
        start = Math.Max(0, start);
        Point2[] closed = [.. loop.Skip(start), .. loop.Take(start), loop[start]];
        // o ponto mais longe do começo divide a volta em duas linhas abertas
        int far = Enumerable.Range(0, closed.Length).MaxBy(i => Apart(closed[0], closed[i]));
        var keep = new bool[closed.Length];
        keep[0] = keep[far] = keep[^1] = true;
        Thin(closed.Length, keep, 0, far, (i, a, b) => OffLine(closed[i], closed[a], closed[b]));
        Thin(closed.Length, keep, far, closed.Length - 1, (i, a, b) => OffLine(closed[i], closed[a], closed[b]));
        return [.. closed.Where((_, i) => keep[i])];
    }

    private static double OffLine(Point2 p, Point2 a, Point2 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = (dx * dx) + (dy * dy);
        double t = l2 < 1e-18 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2, 0, 1);
        return Apart(p, new Point2(a.X + (t * dx), a.Y + (t * dy)));
    }

    private static double OffLine(Point3 p, Point3 a, Point3 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, l2 = (dx * dx) + (dy * dy) + (dz * dz);
        double t = l2 < 1e-18 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy) + ((p.Z - a.Z) * dz)) / l2, 0, 1);
        return p.DistanceTo(Point3.Lerp(a, b, t));
    }

    private static void Thin(int count, bool[] keep, int from, int to, Func<int, int, int, double> off)
    {
        var work = new Stack<(int, int)>();
        work.Push((from, to));
        while (work.Count > 0)
        {
            (int a, int b) = work.Pop();
            double worst = ChordError;
            int at = -1;
            for (int i = a + 1; i < b && i < count; i++)
            {
                double d = off(i, a, b);
                if (d > worst)
                {
                    (worst, at) = (d, i);
                }
            }

            if (at >= 0)
            {
                keep[at] = true;
                work.Push((a, at));
                work.Push((at, b));
            }
        }
    }

    private List<Point3> Follow(List<Point2> loop, double level) => Heights(loop, level, closed: true);

    /// <summary>
    /// Põe a altura no caminho e a confere entre os pontos. Onde a reta entraria na parede, o ponto do meio vai para dentro da volta
    /// (à esquerda); onde a superfície muda, a reta é dividida; num degrau, sobe ou desce a prumo.
    /// </summary>
    private List<Point3> Heights(List<Point2> line, double level, bool closed)
    {
        double Z(Point2 p) => field.Height(p) is var h && h > level ? h + Lift : level;
        var path = new List<Point3> { new(line[0].X, line[0].Y, Z(line[0])) };
        for (int i = 1; i < line.Count; i++)
        {
            Point2 a = line[i - 1], b = line[i];
            int n = Math.Max(1, (int)Math.Ceiling(Apart(a, b) / Sample));
            for (int k = 1; k <= n; k++)
            {
                double t = (double)k / n;
                var q = new Point2(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
                Add(q, Z(q), 0);
            }
        }

        var keep = new bool[path.Count];
        keep[0] = keep[^1] = true;
        int half = closed ? Enumerable.Range(0, path.Count).MaxBy(i => path[0].DistanceTo(path[i])) : 0;
        keep[half] = true;
        Thin(path.Count, keep, 0, half, (i, a, b) => OffLine(path[i], path[a], path[b]));
        Thin(path.Count, keep, half, path.Count - 1, (i, a, b) => OffLine(path[i], path[a], path[b]));
        return [.. path.Where((_, i) => keep[i])];

        void Add(Point2 b, double zb, int depth)
        {
            Point3 a = path[^1];
            double length = Apart(new Point2(a.X, a.Y), b);
            double worst = 0;
            foreach (double t in new[] { 0.25, 0.5, 0.75 })
            {
                var q = new Point2(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
                worst = Math.Max(worst, Math.Abs(Z(q) - (a.Z + ((zb - a.Z) * t))));
            }

            if (worst <= ChordError)
            {
                path.Add(new Point3(b.X, b.Y, zb));
                return;
            }

            var mid = new Point2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            double zm = Z(mid);
            if (length > MinSplit && depth < 12)
            {
                // parede no meio da reta: procura o caminho livre um pouco para dentro da volta
                if (closed && zm > Math.Max(a.Z, zb) + ChordError)
                {
                    double nx = -(b.Y - a.Y) / length, ny = (b.X - a.X) / length;
                    for (double aside = LoopGrid.WallGap; aside <= length / 2; aside += LoopGrid.WallGap)
                    {
                        var moved = new Point2(mid.X + (nx * aside), mid.Y + (ny * aside));
                        if (Z(moved) is var z && z <= Math.Max(a.Z, zb) + ChordError)
                        {
                            (mid, zm) = (moved, z);
                            break;
                        }
                    }
                }

                Add(mid, zm, depth + 1);
                Add(b, zb, depth + 1);
                return;
            }

            double top = Math.Max(zm, Math.Max(a.Z, zb));
            if (top > a.Z + 1e-9)
            {
                path.Add(new Point3(a.X, a.Y, top));
            }

            if (top > zb + 1e-9)
            {
                path.Add(new Point3(b.X, b.Y, top));
            }

            path.Add(new Point3(b.X, b.Y, zb));
        }
    }

    internal static double Apart(Point2 a, Point2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}
