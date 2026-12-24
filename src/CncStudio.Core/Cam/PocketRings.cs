namespace CncStudio.Core.Cam;

/// <summary>
/// Um anel do bolsão. <paramref name="Reenter"/>: ponto de um anel já cortado neste nível por onde a ferramenta volta (sobe, anda por cima e
/// desce sem cortar) antes deste anel; null = segue direto do anel anterior.
/// </summary>
internal sealed record RingStep(Contour Ring, Point2? Reenter);

/// <summary>Material que o bolsão em anéis deixa no fundo: quantos lugares e o maior deles (centro e medidas, em mm do desenho).</summary>
internal sealed record PocketLeftover(int Places, Point2 At, double Width, double Height, PocketStrategy Strategy)
{
    public const string Prefix = "O bolsão em anéis deixa material no fundo";

    /// <summary>Aviso da operação. <paramref name="zero"/>: zero da peça, para a posição sair como no programa; null (face girada) = sem posição.</summary>
    public string Text(Point2? zero)
    {
        static string N(double v) => (Math.Round(v, 1) + 0.0).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        string where = zero is { } z ? $" perto de X{N(At.X - z.X)} Y{N(At.Y - z.Y)}" : "";
        string size = $"{N(Width)} × {N(Height)} mm";
        return Prefix + (Places > 1 ? $" em {Places} lugares; o maior{(where.Length > 0 ? " fica" + where : " tem")}{(where.Length > 0 ? $" ({size})" : " " + size)}. "
                : $"{(where.Length > 0 ? "," + where : "")} ({size}). ")
            + (Strategy == PocketStrategy.Rings ? "Diminua o passo ou use Zigue-zague." : "Use Anéis de fora para dentro ou Zigue-zague.");
    }

    /// <summary>A operação com o texto do aviso trocado para a posição pedida.</summary>
    public static CamOperation Placed(CamOperation op, Point2? zero) => op.Leftover is { } left
        ? op with { Warnings = [.. op.Warnings.Select(w => w.StartsWith(Prefix, StringComparison.Ordinal) ? left.Text(zero) : w)] } : op;
}

/// <summary>
/// CAM-ANEL-01: anéis do bolsão até o centro. O deslocamento exato (<see cref="Contour.OffsetOutside"/>) recusa o contorno quando o raio de um
/// canto acaba; aqui o canto que acaba some e as retas vizinhas passam a se encontrar em canto vivo.
/// </summary>
internal static class PocketRings
{
    /// <summary>Folga (mm) para contar um ponto do fundo como não cortado.</summary>
    private const double Tolerance = 0.05;

    /// <summary>
    /// Os mesmos <paramref name="rings"/> quando eles já limpam o fundo; senão, os anéis refeitos a partir do primeiro, no passo digitado, se
    /// deixarem menos sobra. <paramref name="radius"/>: raio da ferramenta. <paramref name="divided"/>: aceita bolsão que se divide.
    /// </summary>
    public static List<RingStep> Complete(List<Contour> rings, double step, double radius, bool divided)
    {
        List<RingStep> usual = [.. rings.Select(r => new RingStep(r, null))];
        double before = UncutArea(rings[0], rings.SelectMany(c => c.Segments), radius);
        if (before <= 0)
        {
            return usual;
        }

        List<RingStep> full = Build(rings[0], step);
        return (!divided && full.Any(r => r.Reenter is not null)) || UncutArea(rings[0], full.SelectMany(r => r.Ring.Segments), radius) >= before ? usual : full;
    }

    /// <summary>
    /// Anéis de fora para dentro. Onde o bolsão se divide, uma parte é limpa até o centro antes da outra: cada anel vem logo depois do que o
    /// envolve ou volta a ele por cima (<see cref="RingStep.Reenter"/>).
    /// </summary>
    private static List<RingStep> Build(Contour first, double step)
    {
        List<Point2> region = first.Sample();
        var levels = new Dictionary<double, List<Contour>>();
        List<Contour> At(double level) => levels.TryGetValue(level, out List<Contour>? known) ? known : levels[level] = Inward(first, level * step);

        var steps = new List<RingStep> { new(first, null) };
        Point2 here = first.Segments[0].Start;
        Contour last = first;
        void Visit(Contour outer, int level)
        {
            List<Point2> area = outer.Sample();
            List<Contour> next = level >= 500 ? [] : [.. At(level + 1).Where(c => CamOperations.PointInside(area, c.Segments[0].Start))];
            // parte mais estreita que o passo: um anel no meio dela limpa o centro
            List<Contour> narrow = [.. At(level + 0.5).Where(h => CamOperations.PointInside(area, h.Segments[0].Start) && h.Sample() is var inside
                && !next.Any(c => CamOperations.PointInside(inside, c.Segments[0].Start)))];
            foreach (Contour ring in next.Concat(narrow))
            {
                Point2? reenter = null;
                Point2 entry = ring.ClosestPoint(here).Point;
                if (!ReferenceEquals(outer, last) || entry.DistanceTo(here) > 2 * step || !StaysInside(region, here, entry))
                {
                    reenter = NearestTo(outer, ring);
                    here = reenter.Value;
                }

                steps.Add(new RingStep(ring, reenter));
                here = ring.ClosestPoint(here).Point;
                last = ring;
                if (!narrow.Contains(ring))
                {
                    Visit(ring, level + 1);
                }
            }
        }

        Visit(first, 0);
        return steps;
    }

    /// <summary>Ponto de <paramref name="outer"/> mais perto de <paramref name="inner"/>: dali a passagem de um para o outro é a mais curta.</summary>
    private static Point2 NearestTo(Contour outer, Contour inner) =>
        inner.Segments.SelectMany(s => new[] { s.Start, Middle(s) }).Select(q => (P: outer.ClosestPoint(q).Point, Q: q))
            .Concat(outer.Segments.SelectMany(s => new[] { s.Start, Middle(s) }).Select(p => (P: p, Q: inner.ClosestPoint(p).Point)))
            .MinBy(x => x.P.DistanceTo(x.Q)).P;

    /// <summary>A reta entre os dois pontos fica onde o centro da ferramenta pode andar.</summary>
    private static bool StaysInside(List<Point2> region, Point2 a, Point2 b) =>
        Enumerable.Range(1, 15).All(i => CamOperations.PointInside(region, a + ((b - a) * (i / 16.0))));

    // ---------------------------------------------------------------- deslocamento que aceita canto que acaba

    /// <summary>
    /// Laços a <paramref name="d"/> mm para dentro de <paramref name="c"/> (anti-horário): nenhum, um ou mais (o bolsão se divide). Cada trecho é
    /// deslocado sozinho, cortado onde cruza os outros, e só ficam os pedaços a <paramref name="d"/> ou mais do contorno.
    /// </summary>
    internal static List<Contour> Inward(Contour c, double d)
    {
        List<Segment2> raw = Offsets(c, d);
        Box[] boxes = [.. raw.Select(Box.Of)];
        Box[] walls = [.. c.Segments.Select(Box.Of)];
        var kept = new List<Segment2>();
        for (int i = 0; i < raw.Count; i++)
        {
            Segment2 s = raw[i];
            bool circle = s.IsArc && s.Start.DistanceTo(s.End) < 1e-9;
            var cuts = new List<(double T, Point2 P)> { (0, s.Start), (1, s.End) };
            for (int j = 0; j < raw.Count; j++)
            {
                if (i != j && boxes[i].Touches(boxes[j]))
                {
                    cuts.AddRange(Crossings(s, raw[j]).Select(p => (Position(s, p), p)));
                }
            }

            cuts.Sort((x, y) => x.T.CompareTo(y.T));
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                Point2 a = cuts[k].P, b = cuts[k + 1].P;
                if (a.DistanceTo(b) < 1e-6 && !(circle && cuts.Count == 2))
                {
                    continue;
                }

                Segment2 piece = s.IsArc ? Segment2.Arc(a, b, s.Center, s.Ccw) : Segment2.Line(a, b);
                if (IsClear(c, walls, Middle(piece), d - 1e-6))
                {
                    kept.Add(piece);
                }
            }
        }

        return Join(kept);
    }

    private static List<Segment2> Offsets(Contour c, double d)
    {
        var raw = new List<Segment2>();
        int n = c.Segments.Count;
        for (int i = 0; i < n; i++)
        {
            Segment2 s = c.Segments[i], next = c.Segments[(i + 1) % n];
            // arco que acaba (raio menor que o deslocamento) não deixa trecho nenhum
            Segment2? moved = Contour.OffsetSegment(s, d);
            if (moved is { } m)
            {
                raw.Add(m);
            }

            // canto para dentro do bolsão (reentrância): a volta em arco pelo canto
            if (s.EndTangent.Cross(next.StartTangent) < -1e-9 && moved is { } from && Contour.OffsetSegment(next, d) is { } to
                && from.End.DistanceTo(to.Start) > 1e-9)
            {
                raw.Add(Segment2.Arc(from.End, to.Start, s.End, ccw: false));
            }
        }

        return raw;
    }

    /// <summary>
    /// Emenda os pedaços em laços fechados. Perto de um canto que acaba sobram pedacinhos soltos: quem não leva a lugar nenhum sai do caminho,
    /// e o laço fecha assim que volta a um ponto por onde já passou.
    /// </summary>
    private static List<Contour> Join(List<Segment2> pieces)
    {
        const double gap = 1e-4;
        var loops = new List<Contour>();
        var chain = new List<Segment2>();
        while (pieces.Count > 0 || chain.Count > 0)
        {
            if (chain.Count == 0)
            {
                chain.Add(pieces[^1]);
                pieces.RemoveAt(pieces.Count - 1);
            }

            Point2 end = chain[^1].End;
            int back = chain.FindIndex(s => s.Start.DistanceTo(end) <= gap);
            if (back >= 0 && new Contour(chain[back..]) is var closed && (back == 0 || Math.Abs(closed.SignedArea) > 1e-3))
            {
                if (closed.SignedArea > 1e-3)
                {
                    loops.Add(closed);
                }

                chain.RemoveRange(back, chain.Count - back);
                continue;
            }

            int best = -1;
            for (int i = 0; i < pieces.Count; i++)
            {
                double distance = pieces[i].Start.DistanceTo(end);
                if (distance <= gap && (best < 0 || distance < pieces[best].Start.DistanceTo(end)))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                chain.RemoveAt(chain.Count - 1);
                continue;
            }

            chain.Add(pieces[best]);
            pieces.RemoveAt(best);
        }

        return loops;
    }

    private static IEnumerable<Point2> Crossings(Segment2 a, Segment2 b)
    {
        List<Point2> all = !a.IsArc && !b.IsArc ? Contour.LineLine(a, b)
            : a.IsArc && b.IsArc ? Contour.CircleCircle(a.Center, a.Radius, b.Center, b.Radius)
            : a.IsArc ? Contour.LineCircle(b, a.Center, a.Radius) : Contour.LineCircle(a, b.Center, b.Radius);
        return all.Where(p => Contour.ClosestOnSegment(a, p).DistanceTo(p) < 1e-6 && Contour.ClosestOnSegment(b, p).DistanceTo(p) < 1e-6);
    }

    /// <summary>Onde o ponto cai no trecho, de 0 (começo) a 1 (fim).</summary>
    private static double Position(Segment2 s, Point2 p)
    {
        if (!s.IsArc)
        {
            Point2 e = s.End - s.Start;
            return (p - s.Start).Dot(e) / e.Dot(e);
        }

        double from = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X), at = Math.Atan2(p.Y - s.Center.Y, p.X - s.Center.X);
        double turn = s.Ccw ? at - from : from - at;
        while (turn < 0)
        {
            turn += 2 * Math.PI;
        }

        // o cruzamento na ponta do arco pode cair um fio antes do começo ou depois do fim: vale a ponta mais perto
        double sweep = Math.Abs(s.Sweep);
        return turn <= sweep ? turn / sweep : turn - sweep < (2 * Math.PI) - turn ? 1 : 0;
    }

    private static Point2 Middle(Segment2 s)
    {
        if (!s.IsArc)
        {
            return (s.Start + s.End) * 0.5;
        }

        double a = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X) + (s.Sweep / 2);
        return s.Center + (new Point2(Math.Cos(a), Math.Sin(a)) * s.Radius);
    }

    private static bool IsClear(Contour c, Box[] walls, Point2 p, double d)
    {
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i].Near(p, d) && Contour.ClosestOnSegment(c.Segments[i], p).DistanceTo(p) < d)
            {
                return false;
            }
        }

        return true;
    }

    // ---------------------------------------------------------------- sobra no fundo

    /// <summary>Trechos do percurso, do ponto de cada movimento ao do seguinte.</summary>
    internal static IEnumerable<Segment2> Path(IReadOnlyList<ToolMove> moves)
    {
        for (int i = 1; i < moves.Count; i++)
        {
            ToolMove a = moves[i - 1], b = moves[i];
            if (b.IsArc)
            {
                yield return Segment2.Arc(a.XY, b.XY, b.Center, b.Kind == MoveKind.ArcCcw);
            }
            else if (a.XY.DistanceTo(b.XY) > 1e-9)
            {
                yield return Segment2.Line(a.XY, b.XY);
            }
        }
    }

    /// <summary>Área (mm²) do fundo, dentro do primeiro anel, por onde a ferramenta não passa.</summary>
    internal static double UncutArea(Contour region, IEnumerable<Segment2> path, double radius) =>
        UncutCells(region, path, radius) is var (cells, size) ? cells.Count * size * size : 0;

    /// <summary>Confere o fundo pelo percurso gerado (anéis, espiral e ligações na altura <paramref name="floorZ"/>); com sobra, a operação avisa.</summary>
    public static CamOperation Checked(CamOperation op, Contour region, double floorZ, PocketStrategy strategy)
    {
        IEnumerable<Segment2> floor = Enumerable.Range(1, Math.Max(0, op.Moves.Count - 1))
            .Where(i => op.Moves[i].Kind != MoveKind.Rapid && Math.Abs(op.Moves[i].Z - floorZ) < 1e-6 && Math.Abs(op.Moves[i - 1].Z - floorZ) < 1e-6)
            .SelectMany(i => Path([op.Moves[i - 1], op.Moves[i]]));
        (HashSet<(int X, int Y)> cells, double size) = UncutCells(region, floor, op.Tool.Radius);
        if (cells.Count == 0)
        {
            return op;
        }

        (double minX, double minY, _, _) = region.BoundsXY();
        int places = 0;
        var biggest = new List<(int X, int Y)>();
        while (cells.Count > 0)
        {
            var place = new List<(int X, int Y)>();
            var open = new Stack<(int X, int Y)>([cells.First()]);
            cells.Remove(open.Peek());
            while (open.Count > 0)
            {
                (int X, int Y) c = open.Pop();
                place.Add(c);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (cells.Remove((c.X + dx, c.Y + dy)))
                        {
                            open.Push((c.X + dx, c.Y + dy));
                        }
                    }
                }
            }

            places++;
            biggest = place.Count > biggest.Count ? place : biggest;
        }

        int x0 = biggest.Min(c => c.X), x1 = biggest.Max(c => c.X) + 1, y0 = biggest.Min(c => c.Y), y1 = biggest.Max(c => c.Y) + 1;
        var left = new PocketLeftover(places, new Point2(minX + ((x0 + x1) * size / 2), minY + ((y0 + y1) * size / 2)), (x1 - x0) * size, (y1 - y0) * size, strategy);
        return op with { Leftover = left, Warnings = [.. op.Warnings, left.Text(new Point2(0, 0))] };
    }

    /// <summary>Células do fundo (coluna, linha) cujo centro fica a mais de um raio de todo o percurso.</summary>
    private static (HashSet<(int X, int Y)> Cells, double Size) UncutCells(Contour region, IEnumerable<Segment2> path, double radius)
    {
        (double minX, double minY, double maxX, double maxY) = region.BoundsXY();
        double size = Math.Max(radius / 15, Math.Sqrt((maxX - minX) * (maxY - minY) / 400_000));
        int columns = (int)Math.Ceiling((maxX - minX) / size), rows = (int)Math.Ceiling((maxY - minY) / size);
        var cut = new bool[columns, rows];
        double reach = radius + Tolerance;
        foreach (Segment2 s in path)
        {
            Box b = Box.Of(s);
            int x1 = Math.Min(columns - 1, (int)((b.MaxX + reach - minX) / size)), y1 = Math.Min(rows - 1, (int)((b.MaxY + reach - minY) / size));
            for (int x = Math.Max(0, (int)((b.MinX - reach - minX) / size)); x <= x1; x++)
            {
                for (int y = Math.Max(0, (int)((b.MinY - reach - minY) / size)); y <= y1; y++)
                {
                    if (!cut[x, y])
                    {
                        var p = new Point2(minX + ((x + 0.5) * size), minY + ((y + 0.5) * size));
                        cut[x, y] = Contour.ClosestOnSegment(s, p).DistanceTo(p) <= reach;
                    }
                }
            }
        }

        List<Point2> polygon = region.Sample();
        var cells = new HashSet<(int, int)>();
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (!cut[x, y] && CamOperations.PointInside(polygon, new Point2(minX + ((x + 0.5) * size), minY + ((y + 0.5) * size))))
                {
                    cells.Add((x, y));
                }
            }
        }

        return (cells, size);
    }

    /// <summary>Retângulo que contém o trecho: só para pular contas.</summary>
    private readonly record struct Box(double MinX, double MinY, double MaxX, double MaxY)
    {
        public static Box Of(Segment2 s)
        {
            var b = new Box(Math.Min(s.Start.X, s.End.X), Math.Min(s.Start.Y, s.End.Y), Math.Max(s.Start.X, s.End.X), Math.Max(s.Start.Y, s.End.Y));
            if (!s.IsArc)
            {
                return b;
            }

            // o arco passa das pontas onde cruza os eixos do círculo
            double from = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X), low = Math.Min(from, from + s.Sweep), high = Math.Max(from, from + s.Sweep);
            for (double k = Math.Ceiling((low - 1e-9) / (Math.PI / 2)); k * Math.PI / 2 <= high + 1e-9; k++)
            {
                double x = s.Center.X + (s.Radius * Math.Cos(k * Math.PI / 2)), y = s.Center.Y + (s.Radius * Math.Sin(k * Math.PI / 2));
                b = new Box(Math.Min(b.MinX, x), Math.Min(b.MinY, y), Math.Max(b.MaxX, x), Math.Max(b.MaxY, y));
            }

            return b;
        }

        public bool Touches(Box o) => MinX <= o.MaxX + 1e-6 && o.MinX <= MaxX + 1e-6 && MinY <= o.MaxY + 1e-6 && o.MinY <= MaxY + 1e-6;

        public bool Near(Point2 p, double d) => p.X > MinX - d && p.X < MaxX + d && p.Y > MinY - d && p.Y < MaxY + d;
    }
}
