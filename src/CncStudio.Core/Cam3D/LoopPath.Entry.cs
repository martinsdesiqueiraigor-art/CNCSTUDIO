using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// CAM-DESBASTE-ENTRADAS-01: a entrada em hélice e o desbaste em linhas que entra como o de voltas. A entrada escolhida só é usada onde a
/// fresa desceria no material; com lado aberto ou já cortado, desce no ar e entra de lado.
/// </summary>
internal sealed partial class LoopPath
{
    /// <summary>Distância (mm) entre os lugares em que a hélice é experimentada.</summary>
    private const double HelixTry = 1;

    /// <summary>Entrada a prumo escolhida na operação: desce reto onde não há por onde entrar de lado.</summary>
    public bool Straight { get; init; }

    /// <summary>Ø do furo que a hélice abre (mm); null = sem hélice.</summary>
    public double? HelixDiameter { get; init; }

    /// <summary>Entradas em hélice.</summary>
    public int Helices { get; private set; }

    public double HelixAngle { get; private set; }

    /// <summary>Entradas em que a hélice não coube e foram em rampa.</summary>
    public int HelixMisses { get; private set; }

    /// <summary>Entradas a prumo escolhidas na operação.</summary>
    public int Straights { get; private set; }

    /// <summary>A escolha da entrada vale (desbaste); no "Usinar resto" ela não existe.</summary>
    private bool Chosen => Straight || RampLimit is not null;

    private double Slope => Math.Tan(RampLimit!.Value * Math.PI / 180);

    /// <summary>Sobe do lugar atual e desce até <paramref name="first"/>, em avanço Z da aproximação para baixo.</summary>
    private void Descend(Point3 first)
    {
        if (Moves.Count == 0)
        {
            Moves.Add(new ToolMove(MoveKind.Rapid, first.X, first.Y, levels.SafeZ));
        }
        else
        {
            Moves.Add(new ToolMove(MoveKind.Rapid, Moves[^1].X, Moves[^1].Y, levels.ClearanceZ));
            Moves.Add(new ToolMove(MoveKind.Rapid, first.X, first.Y, levels.ClearanceZ));
        }

        Moves.Add(new ToolMove(MoveKind.Rapid, first.X, first.Y, levels.ClearanceZ));
        Moves.Add(new ToolMove(MoveKind.Feed, first.X, first.Y, first.Z, Feed: tool.FeedZ));
    }

    // ---------------------------------------------------------------- hélice

    /// <summary>O primeiro lugar do caminho em que a hélice cabe, encostada nele; null = não cabe em nenhum.</summary>
    private (int At, Point3 On, Point2 Center)? HelixPlace(List<Point3> path, double diameter)
    {
        double r = (diameter - tool.Diameter) / 2;
        for (int i = 0; i < path.Count - 1; i++)
        {
            Point3 a = path[i], b = path[i + 1];
            double length = Apart(new Point2(a.X, a.Y), new Point2(b.X, b.Y));
            if (length < 1e-6 || Math.Abs(a.Z - b.Z) > 1e-9)
            {
                continue;
            }

            double nx = -(b.Y - a.Y) / length, ny = (b.X - a.X) / length;
            int n = Math.Max(1, (int)Math.Ceiling(length / HelixTry));
            for (int k = 0; k < n; k++)
            {
                Point3 on = Point3.Lerp(a, b, (double)k / n);
                foreach (double side in new[] { r, -r })
                {
                    var center = new Point2(on.X + (nx * side), on.Y + (ny * side));
                    if (Fits(center, r, on.Z))
                    {
                        return (i, on, center);
                    }
                }
            }
        }

        return null;
    }

    private bool Fits(Point2 center, double r, double z)
    {
        // os quatro lados primeiro: quase sempre um deles já diz que não cabe
        int n = 4 * Math.Max(4, (int)Math.Ceiling(2 * Math.PI * r / 0.1 / 4));
        return Enumerable.Range(0, 4).All(k => On(k * n / 4)) && Enumerable.Range(0, n).All(On);

        bool On(int k)
        {
            (double sin, double cos) = Math.SinCos(2 * Math.PI * k / n);
            var q = new Point2(center.X + (r * cos), center.Y + (r * sin));
            return field.Clear(q, z) && field.Height(q) <= z + 1e-6;
        }
    }

    /// <summary>Desce em hélice em volta de <paramref name="center"/> e acaba em <paramref name="on"/>, com uma volta plana no fundo.</summary>
    private void Helix(Point3 on, Point2 center)
    {
        double r = Apart(new Point2(on.X, on.Y), center);
        double top = Math.Min(map.HighestIn(center.X, center.Y, 0, r + tool.Radius) + (map.CellSize / 2), levels.ClearanceZ);
        double drop = Math.Max(0, top - on.Z);
        int halves = Math.Max(1, (int)Math.Ceiling((drop / (Math.PI * r * Slope)) - 1e-9));
        // a meia volta de número par passa por "on"
        Point2 Side(int half) => half % 2 == 0 ? new Point2(on.X, on.Y) : new Point2((2 * center.X) - on.X, (2 * center.Y) - on.Y);
        Point2 first = Side(halves);
        Descend(new Point3(first.X, first.Y, on.Z + drop));
        for (int left = halves - 1; left >= 0; left--)
        {
            Arc(Side(left), on.Z + (drop * left / halves), center, r);
        }

        Arc(Side(1), on.Z, center, r);
        Arc(Side(0), on.Z, center, r);
        Helices++;
        HelixAngle = Math.Max(HelixAngle, Math.Atan(drop / (halves * Math.PI * r)) * 180 / Math.PI);
    }

    /// <summary>Meia volta anti-horária até <paramref name="to"/>.</summary>
    private void Arc(Point2 to, double z, Point2 center, double r)
    {
        ToolMove from = Moves[^1];
        double flat = Math.PI * r, down = from.Z - z, length = Math.Sqrt((flat * flat) + (down * down));
        Moves.Add(new ToolMove(MoveKind.ArcCcw, to.X, to.Y, z, center, FeedFor(length, down)));
        double start = Math.Atan2(from.Y - center.Y, from.X - center.X);
        int n = Math.Max(4, (int)Math.Ceiling(length / (map.CellSize / 2)));
        for (int i = 1; i <= n; i++)
        {
            (double sin, double cos) = Math.SinCos(start + (Math.PI * i / n));
            map.CutProfile(center.X + (r * cos), center.Y + (r * sin), field.Profile, from.Z - (down * i / n));
        }
    }

    // ---------------------------------------------------------------- linhas

    /// <summary>
    /// Corta as linhas do nível que ainda tiram material. De uma vai para a mais perto sem subir, quando a reta entre elas é livre; senão sobe
    /// e entra de novo. False = nenhuma tirou.
    /// </summary>
    public bool CutLines(IEnumerable<(Point2 A, Point2 B)> lines, double level)
    {
        bool any = false;
        var waiting = lines.ToList();
        while (waiting.Count > 0)
        {
            (int pick, bool turned) = any ? Near(waiting, level) : (-1, false);
            bool linked = pick >= 0;
            if (!linked)
            {
                // a curta demais para rampa fica para depois: a vizinha mais comprida pode levar até ela
                pick = waiting.FindIndex(w => Apart(w.A, w.B) >= tool.Diameter || Free(w.A, w.B, level) is not null);
                pick = pick >= 0 ? pick : Enumerable.Range(0, waiting.Count).MaxBy(i => Apart(waiting[i].A, waiting[i].B));
            }

            (Point2 a, Point2 b) = waiting[pick];
            waiting.RemoveAt(pick);
            if (!Along(a, b).Any(q => field.Gains(q, level)))
            {
                continue;
            }

            if (!linked)
            {
                turned = Moves.Count > 0 && Apart(Here, b) < Apart(Here, a);
            }

            (a, b) = turned ? (b, a) : (a, b);
            if (!linked)
            {
                EnterLine(a, b, level);
            }

            Feed([new Point3(a.X, a.Y, level), new Point3(b.X, b.Y, level)]);
            any = true;
        }

        return any;
    }

    /// <summary>A ponta de linha mais perto a que se chega em reta livre, a até dois Ø; −1 = nenhuma.</summary>
    private (int Pick, bool Turned) Near(List<(Point2 A, Point2 B)> waiting, double level)
    {
        foreach ((int i, bool turned, double _) in waiting.SelectMany((w, i) => new[] { (i, false, Apart(Here, w.A)), (i, true, Apart(Here, w.B)) })
            .Where(e => e.Item3 <= 2 * tool.Diameter).OrderBy(e => e.Item3))
        {
            Point2 to = turned ? waiting[i].B : waiting[i].A;
            if (Along(Here, to, map.CellSize / 2).All(q => field.Clear(q, level) && field.Height(q) <= level + ChordError))
            {
                return (i, turned);
            }
        }

        return (-1, false);
    }

    private static IEnumerable<Point2> Along(Point2 a, Point2 b, double step = Sample)
    {
        int n = Math.Max(1, (int)Math.Ceiling(Apart(a, b) / step));
        return Enumerable.Range(0, n + 1).Select(k => new Point2(a.X + ((b.X - a.X) * k / n), a.Y + ((b.Y - a.Y) * k / n)));
    }

    /// <summary>
    /// Onde a fresa desce sem tocar no material e o lugar da linha a que chega dali: na própria linha, o mais perto de uma ponta, ou ao lado
    /// dela; null = nenhum.
    /// </summary>
    private (Point2 From, Point2 On)? Free(Point2 a, Point2 b, double level)
    {
        Point2[] free = [.. Along(a, b).Where(q => map.HighestIn(q.X, q.Y, 0, tool.Radius) <= level + (map.CellSize / 4))];
        if (free.Length > 0)
        {
            Point2 on = free.MinBy(q => Math.Min(Apart(q, a), Apart(q, b)));
            return (on, on);
        }

        List<Point3> line = [.. Along(a, b).Select(q => new Point3(q.X, q.Y, level))];
        List<Point3> back = [.. Enumerable.Reverse(line)];
        (List<Point3> path, (int At, Point3 From)? beside) = Beside(line) is { } left ? (line, left) : (back, Beside(back));
        return beside is { } found ? (new Point2(found.From.X, found.From.Y), new Point2(path[found.At].X, path[found.At].Y)) : null;
    }

    /// <summary>Entra na linha e para em um lugar dela já no nível; a passada inteira, de <paramref name="a"/> a <paramref name="b"/>, vem depois.</summary>
    private void EnterLine(Point2 a, Point2 b, double level)
    {
        if (Free(a, b, level) is { } free)
        {
            Descend(new Point3(free.From.X, free.From.Y, level));
            Feed([new Point3(free.On.X, free.On.Y, level)]);
            return;
        }

        double length = Apart(a, b);
        if (Straight)
        {
            Straights++;
            Descend(new Point3(a.X, a.Y, level));
            return;
        }

        if (HelixDiameter is { } diameter && HelixPlace([new Point3(a.X, a.Y, level), new Point3(b.X, b.Y, level)], diameter) is { } place)
        {
            Helix(place.On, place.Center);
            return;
        }

        if (length < tool.Diameter)
        {
            Plunges++;
            Descend(new Point3(a.X, a.Y, level));
            return;
        }

        HelixMisses += HelixDiameter is null ? 0 : 1;
        double top = Along(a, b).Max(q => map.HighestIn(q.X, q.Y, 0, tool.Radius)) + (map.CellSize / 2);
        double drop = Math.Min(top, levels.ClearanceZ) - level, need = drop / Slope;
        // acaba em "a": numa reta só, se couber; senão em idas e voltas pela linha inteira
        int runs = (int)Math.Max(1, Math.Ceiling((need / length) - 1e-9));
        double run = Math.Min(need, length);
        Point3 At(int left) => new(left % 2 == 0 ? a.X : a.X + ((b.X - a.X) * run / length), left % 2 == 0 ? a.Y : a.Y + ((b.Y - a.Y) * run / length), level + (drop * left / runs));
        Descend(At(runs));
        Feed([.. Enumerable.Range(1, runs).Select(k => At(runs - k))]);
        RampAngle = Math.Max(RampAngle, Math.Atan(drop / (runs * run)) * 180 / Math.PI);
    }
}
