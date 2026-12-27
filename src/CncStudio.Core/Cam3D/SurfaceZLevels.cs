using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// CAM-NIVELZ-01: parâmetros do acabamento em nível Z (mm). <paramref name="StepZ"/>: a maior descida entre duas voltas;
/// <paramref name="StepOver"/>: a maior distância em planta entre elas (passou disso, entra uma volta extra).
/// </summary>
public sealed record ZLevelParams(double StepZ, double StepOver, double Tolerance);

/// <summary>
/// CAM-NIVELZ-01: acabamento 3 eixos em nível Z com fresa esférica: voltas em altura fixa sobre a altura de contato da ponta com a peça
/// inteira (<see cref="DropCutter"/>), de cima para baixo. Os níveis são escolhidos de baixo para cima: o próximo é o mais alto em que
/// nenhuma faixa fica mais larga que o passo lateral nem mais alta que o passo em Z; depois cada volta fica só nos trechos em que faz
/// falta. De uma volta para outra a ferramenta segue a superfície. Só a esfera é conferida; simule antes.
/// </summary>
internal sealed class SurfaceZLevels
{
    /// <summary>Começo dos textos que só explicam o nível Z (lembretes).</summary>
    public const string Note = "Nível Z: ";

    /// <summary>
    /// Quanto o primeiro nível fica da borda da área (mm, no máximo um quarto do passo em Z): junto de um fundo plano ou de um raio que
    /// morre nele, a malha facetada partiria a volta em pedaços.
    /// </summary>
    private const double EdgeGap = 0.05;

    /// <summary>Menor subida entre dois níveis (mm): numa área quase plana o passo lateral não é alcançado por níveis.</summary>
    private const double MinRise = 0.002;

    private const int MaxLevels = 4000;

    /// <summary>Limite de pontos da grade; acima dele a grade fica mais aberta (as voltas continuam achadas na superfície).</summary>
    private const double MaxNodes = 1.5e6;

    /// <summary>Precisão da volta em Z (mm).</summary>
    private const double HeightTolerance = 2e-4;

    /// <summary>Subida por mm andado a partir da qual é parede em pé (uns 85°).</summary>
    private const double CliffSlope = 12;

    /// <summary>Trecho (mm) em que essa subida é conferida.</summary>
    private const double CliffRun = 1e-3;

    private readonly DropCutter _cutter;
    private readonly Func<double, double, double?> _allowed;
    private readonly ZLevelParams _p;
    private readonly double _floor, _h, _x0, _y0, _edge;
    private readonly int _nx, _ny;
    private readonly double[] _tip; // altura da ponta em cada nó (−∞ fora do modelo)
    private readonly bool[] _on; // nó na área a cortar
    private readonly bool[] _flat; // nó em área plana maior que o passo: sem nível para seguir
    private readonly int[] _part; // área separada de cada nó
    private int _cliffs;

    private SurfaceZLevels(DropCutter cutter, Func<double, double, double?> allowed, (double MinX, double MinY, double MaxX, double MaxY) area, double floor, ZLevelParams p)
    {
        (_cutter, _allowed, _floor, _p) = (cutter, allowed, floor, p);
        _edge = Math.Min(EdgeGap, p.StepZ / 4);
        double w = area.MaxX - area.MinX, d = area.MaxY - area.MinY;
        _h = Math.Max(Math.Clamp(Math.Min(p.StepOver, p.StepZ) / 2, 0.08, 0.2), Math.Sqrt(w * d / MaxNodes));
        (_x0, _y0) = (area.MinX - _h, area.MinY - _h);
        (_nx, _ny) = ((int)Math.Ceiling(w / _h) + 3, (int)Math.Ceiling(d / _h) + 3);
        _tip = new double[_nx * _ny];
        _on = new bool[_tip.Length];
        Cores.Each(_ny, j =>
        {
            for (int i = 0; i < _nx; i++)
            {
                int k = (j * _nx) + i;
                Point2 q = Node(k);
                _tip[k] = Tip(q.X, q.Y);
                _on[k] = _allowed(q.X, q.Y) is not null;
            }
        });
        _flat = LargeFlats();
        _part = Parts();
    }

    /// <param name="allowed">Altura da ponta em (x, y) onde pode cortar; null fora da área.</param>
    /// <param name="edges">Alturas da ponta nas bordas de cada face escolhida: também viram nível. Null = sem escolha de faces.</param>
    public static (List<ToolMove> Moves, List<string> Warnings, string? Error) Run(DropCutter cutter, Func<double, double, double?> allowed,
        (double MinX, double MinY, double MaxX, double MaxY) area, IEnumerable<double>? edges, CamTool tool, CamLevels levels, ZLevelParams p)
    {
        // nas faces escolhidas o fundo é o do contato, já visto em allowed: a ponta pode ficar abaixo dele
        var z = new SurfaceZLevels(cutter, allowed, area, edges is null ? levels.BottomZ : double.NegativeInfinity, p);
        List<double>? heights = z.Levels(edges ?? []);
        if (heights is null)
        {
            return ([], [], "Nível Z: níveis demais para esta área. Aumente o passo em Z ou o passo lateral máximo.");
        }

        List<Lap> laps = z.Laps(heights);
        if (laps.Count == 0)
        {
            return ([], [], z.FlatArea() > 0 ? "Nível Z: a área escolhida é plana e não tem nível para seguir. Use a Varredura em X." : null);
        }

        int count = laps.Count, extra = laps.Count(l => l.Extra);
        List<ToolMove> moves = z.Path(laps, tool, levels);
        int descents = moves.Zip(moves.Skip(1)).Count(m => m.First.Kind == MoveKind.Rapid && m.Second.Kind == MoveKind.Feed);
        var warnings = new List<string>
        {
            $"{Note}{count} {(count == 1 ? "volta" : "voltas")} ({extra} {(extra == 1 ? "extra" : "extras")} nas partes rasas) · {descents} {(descents == 1 ? "descida" : "descidas")}.",
        };
        if (z._cliffs > 0)
        {
            warnings.Add(Note + "parede em pé não é cortada. Use Contorno.");
        }

        if (z.FlatArea() is > 0 and var flat)
        {
            warnings.Add(string.Create(CultureInfo.GetCultureInfo("pt-BR"), $"Área plana sem corte no nível Z: {flat:0.#} mm². Use a Varredura em X nela."));
        }

        return (moves, warnings, null);
    }

    private Point2 Node(int k) => new(_x0 + (k % _nx * _h), _y0 + (k / _nx * _h));

    private double Tip(double x, double y) => _cutter.TipHeight(x, y) is { } t ? Math.Max(t, _floor) : double.NegativeInfinity;

    /// <summary>Os oito vizinhos, primeiro os quatro de lado.</summary>
    private int[] Around() => [1, -1, _nx, -_nx, _nx + 1, _nx - 1, 1 - _nx, -_nx - 1];

    private bool Inner(int k) => k % _nx is var i && i > 0 && i < _nx - 1 && k / _nx is var j && j > 0 && j < _ny - 1;

    // ------------------------------------------------------------- área

    private bool[] LargeFlats()
    {
        int[] around = Around();
        var flat = new bool[_tip.Length];
        for (int k = 0; k < flat.Length; k++)
        {
            flat[k] = _on[k] && Inner(k) && around.Take(4).All(a => _on[k + a] && Math.Abs(_tip[k + a] - _tip[k]) < 2e-5);
        }

        // distância (em nós) até sair do plano; só fica o plano em que cabe um círculo do tamanho do passo
        var deep = new int[flat.Length];
        for (int k = 0; k < flat.Length; k++)
        {
            deep[k] = flat[k] ? 1 + Math.Min(Math.Min(deep[k - 1], deep[k - _nx]), Math.Min(deep[k - _nx - 1], deep[k - _nx + 1])) : 0;
        }

        for (int k = flat.Length - 1; k >= 0; k--)
        {
            if (flat[k])
            {
                deep[k] = Math.Min(deep[k], 1 + Math.Min(Math.Min(deep[k + 1], deep[k + _nx]), Math.Min(deep[k + _nx + 1], deep[k + _nx - 1])));
            }
        }

        double wide = _p.StepOver / _h;
        var large = new bool[flat.Length];
        var next = new Stack<int>(Enumerable.Range(0, flat.Length).Where(k => deep[k] > wide));
        while (next.TryPop(out int k))
        {
            if (large[k])
            {
                continue;
            }

            large[k] = true;
            foreach (int a in around.Take(4).Where(a => flat[k + a] && !large[k + a]))
            {
                next.Push(k + a);
            }
        }

        return large;
    }

    private double FlatArea() => _flat.Count(f => f) * _h * _h;

    /// <summary>Número da área separada de cada nó (0 = fora).</summary>
    private int[] Parts()
    {
        int[] around = Around();
        var part = new int[_on.Length];
        int last = 0;
        var next = new Stack<int>();
        for (int s = 0; s < part.Length; s++)
        {
            if (!_on[s] || part[s] != 0)
            {
                continue;
            }

            part[s] = ++last;
            next.Push(s);
            while (next.TryPop(out int k))
            {
                foreach (int a in around)
                {
                    if (Inner(k) && _on[k + a] && part[k + a] == 0)
                    {
                        part[k + a] = last;
                        next.Push(k + a);
                    }
                }
            }
        }

        return part;
    }

    // ------------------------------------------------------------- níveis

    /// <summary>As alturas das voltas, de baixo para cima; null se passarem do limite.</summary>
    private List<double>? Levels(IEnumerable<double> edges)
    {
        int[] order = [.. Enumerable.Range(0, _tip.Length).Where(k => _on[k]).OrderBy(k => _tip[k])];
        double[] sorted = [.. order.Select(k => _tip[k])];
        var stops = new List<double>();
        foreach (IGrouping<int, int> g in order.GroupBy(k => _part[k]))
        {
            // a borda de baixo de cada área; a de cima só quando não é um pico
            stops.Add(g.Min(k => _tip[k]) + _edge);
            int top = g.MaxBy(k => _tip[k]);
            if (!Inner(top) || Around().Any(a => !_on[top + a]))
            {
                stops.Add(_tip[top] - _edge);
            }
        }

        stops.AddRange(edges.Where(e => Contours(e).Exists(c => c.Spots.Exists(q => q.Ok))));
        stops.Sort();
        stops.RemoveAll(s => s < stops[^1] && s <= stops[0] + _edge && stops.Exists(o => o > s && o <= s + _edge)); // bordas quase juntas: fica a de cima
        if (stops.Count == 0)
        {
            return [];
        }

        double end = Math.Max(sorted.Length > 0 ? sorted[^1] : stops[^1], stops[^1]);
        var reach = new Reach(this, order, sorted);
        double z = stops[0];
        var levels = new List<double> { z };
        while (true)
        {
            double to = Math.Min(z + _p.StepZ, end);
            int stop = stops.FindIndex(s => s > z + (2 * _edge));
            if (stop >= 0)
            {
                to = Math.Min(to, stops[stop]);
            }

            if (!reach.Close(z, to))
            {
                (double low, double high) = (z, to);
                for (int i = 0; i < 12; i++)
                {
                    double middle = (low + high) / 2;
                    (low, high) = reach.Close(z, middle) ? (middle, high) : (low, middle);
                }

                to = Math.Min(to, Math.Max(low, z + MinRise));
            }

            if (to >= end - 1e-6 && (stop < 0 || stops[stop] < end - 1e-6 || to > stops[stop]))
            {
                return levels;
            }

            levels.Add(to);
            if (levels.Count > MaxLevels)
            {
                return null;
            }

            z = to;
        }
    }

    /// <summary>Diz se a faixa entre dois níveis é estreita o bastante: distância em planta de cada nó até a volta de baixo e até a de cima.</summary>
    private sealed class Reach
    {
        private readonly SurfaceZLevels _s;
        private readonly int[] _order;
        private readonly double[] _sorted;
        private readonly int[] _around;
        private readonly Point2[] _low, _high; // ponto mais perto da volta de baixo e da de cima
        private readonly double[] _toLow, _toHigh;

        public Reach(SurfaceZLevels s, int[] order, double[] sorted)
        {
            (_s, _order, _sorted, _around) = (s, order, sorted, s.Around());
            (_low, _high) = (new Point2[s._tip.Length], new Point2[s._tip.Length]);
            (_toLow, _toHigh) = (new double[s._tip.Length], new double[s._tip.Length]);
        }

        public bool Close(double from, double to)
        {
            int a = After(from), b = After(to);
            ReadOnlySpan<int> band = _order.AsSpan(a, b - a);
            Fill(band, from, to, _toLow, _low, from, below: true);
            Fill(band, from, to, _toHigh, _high, to, below: false);
            double wide = _s._p.StepOver;
            foreach (int k in band)
            {
                if (_s._flat[k])
                {
                    continue;
                }

                double low = _toLow[k], high = _toHigh[k], near = Math.Min(low, high);
                if (double.IsInfinity(near))
                {
                    continue; // pedaço solto inteiro entre os dois níveis: as bordas dele é que viram nível
                }

                if (near > wide / 2 || (near > (wide - _s._h) / 2 && !double.IsInfinity(low + high) && low + high > wide))
                {
                    return false;
                }
            }

            return true;
        }

        private int After(double z)
        {
            int lo = 0, hi = _sorted.Length;
            while (lo < hi)
            {
                int m = (lo + hi) / 2;
                (lo, hi) = _sorted[m] <= z ? (m + 1, hi) : (lo, m);
            }

            return lo;
        }

        /// <summary>Distância até a volta em <paramref name="z"/>: começa nos nós encostados nela e passa de vizinho em vizinho, só dentro da faixa.</summary>
        private void Fill(ReadOnlySpan<int> band, double from, double to, double[] distance, Point2[] source, double z, bool below)
        {
            double[] tip = _s._tip;
            var next = new Queue<int>();
            foreach (int k in band)
            {
                distance[k] = double.PositiveInfinity;
                if (_s._flat[k] || !_s.Inner(k))
                {
                    continue;
                }

                Point2 p = _s.Node(k);
                foreach (int a in _around)
                {
                    int n = k + a;
                    if (!_s._on[n] || (below ? tip[n] > z : tip[n] <= z))
                    {
                        continue;
                    }

                    double t = Math.Clamp((z - tip[k]) / (tip[n] - tip[k]), 0, 1);
                    Point2 q = _s.Node(n), cross = new(p.X + ((q.X - p.X) * t), p.Y + ((q.Y - p.Y) * t));
                    if (Apart(p, cross) < distance[k])
                    {
                        (distance[k], source[k]) = (Apart(p, cross), cross);
                    }
                }

                if (!double.IsInfinity(distance[k]))
                {
                    next.Enqueue(k);
                }
            }

            while (next.TryDequeue(out int k))
            {
                foreach (int a in _around)
                {
                    int n = k + a;
                    if (!_s._on[n] || _s._flat[n] || tip[n] <= from || tip[n] > to || !_s.Inner(n))
                    {
                        continue;
                    }

                    double d = Apart(_s.Node(n), source[k]);
                    if (d < distance[n] - 1e-9)
                    {
                        (distance[n], source[n]) = (d, source[k]);
                        next.Enqueue(n);
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------- voltas

    /// <summary>Uma volta em altura fixa. Fechada: o último ponto repete o primeiro. A peça fica à direita (concordante, fuso horário).</summary>
    private sealed record Lap(double Z, List<Point2> Points, bool Closed, bool Extra, int Part)
    {
        public (double MinX, double MinY, double MaxX, double MaxY) Box { get; } =
            (Points.Min(q => q.X), Points.Min(q => q.Y), Points.Max(q => q.X), Points.Max(q => q.Y));
    }

    private readonly record struct Spot(Point2 At, bool Ok, bool Cliff = false);

    private List<Lap> Laps(List<double> heights)
    {
        var lines = new List<(List<Point2> Points, bool Closed)>[heights.Count];
        Cores.Each(heights.Count, i => lines[i] = [.. Contours(heights[i]).SelectMany(c => Inside(c.Spots, c.Closed, heights[i]))]);

        double far = 2.5 * Math.Max(_p.StepOver, _h);
        var kept = new Near(far);
        var laps = new List<Lap>();
        for (int i = 0; i < heights.Count; i++)
        {
            double height = heights[i];
            var above = new Near(far);
            if (i + 1 < heights.Count)
            {
                foreach ((List<Point2> points, _) in lines[i + 1])
                {
                    above.Add(points, heights[i + 1]);
                }
            }

            int first = laps.Count;
            foreach ((List<Point2> points, bool closed) in lines[i])
            {
                bool[] needed = new bool[points.Count];
                bool[] extra = new bool[points.Count];
                Cores.Each(needed.Length, k =>
                {
                    (Point2 At, double Z)? low = kept.Closest(points[k]), high = above.Closest(points[k]);
                    needed[k] = low is not { } l || high is not { } u || Apart(l.At, u.At) > _p.StepOver * 1.02 || u.Z - l.Z > _p.StepZ + 1e-6;
                    extra[k] = low is { } q && height - q.Z < _p.StepZ * 0.98;
                });

                foreach ((List<Point2> piece, bool whole, int at) in Needed(points, closed, needed))
                {
                    if (piece.Count < points.Count && Length(piece) < 2 * _p.StepOver && kept.Closest(piece[piece.Count / 2]) is { } beside && Apart(beside.At, piece[piece.Count / 2]) <= _p.StepOver)
                    {
                        continue; // retalho entre duas voltas: não vale uma descida
                    }

                    int half = Enumerable.Range(at, piece.Count).Count(k => extra[k % extra.Length]);
                    laps.Add(new Lap(height, piece, whole, half * 2 > piece.Count, PartAt(piece[piece.Count / 2])));
                }
            }

            foreach (Lap lap in laps.Skip(first))
            {
                kept.Add(lap.Points, lap.Z);
            }
        }

        return laps;
    }

    private int PartAt(Point2 q)
    {
        int k = ((int)Math.Round((q.Y - _y0) / _h) * _nx) + (int)Math.Round((q.X - _x0) / _h);
        return k >= 0 && k < _part.Length && Inner(k) ? _part[k] != 0 ? _part[k] : Around().Select(a => _part[k + a]).Max() : 0;
    }

    /// <summary>Contornos da altura da ponta em <paramref name="z"/> (quadrados marchantes), com cada ponto levado à superfície.</summary>
    private List<(List<Spot> Spots, bool Closed)> Contours(double z)
    {
        var next = new Dictionary<int, int>(); // aresta da grade (nó × 2, +1 na vertical) → a seguinte
        var spots = new Dictionary<int, Spot>();
        Span<int> enter = stackalloc int[2], leave = stackalloc int[2];
        for (int j = 0; j + 1 < _ny; j++)
        {
            for (int i = 0; i + 1 < _nx; i++)
            {
                int k = (j * _nx) + i;
                bool a = High(k, z), b = High(k + 1, z), c = High(k + _nx + 1, z), d = High(k + _nx, z);
                if (a == b && b == c && c == d)
                {
                    continue;
                }

                int ins = 0, outs = 0;
                Side(a, b, k * 2, ref enter, ref leave, ref ins, ref outs);
                Side(b, c, ((k + 1) * 2) + 1, ref enter, ref leave, ref ins, ref outs);
                Side(c, d, (k + _nx) * 2, ref enter, ref leave, ref ins, ref outs);
                Side(d, a, (k * 2) + 1, ref enter, ref leave, ref ins, ref outs);
                for (int q = 0; q < ins; q++)
                {
                    next[enter[q]] = leave[q];
                    spots.TryAdd(enter[q], default);
                    spots.TryAdd(leave[q], default);
                }
            }
        }

        foreach (int e in spots.Keys.ToList())
        {
            int k = e / 2, n = k + (e % 2 == 0 ? 1 : _nx);
            spots[e] = High(k, z) ? OnSurface(k, n, z) : OnSurface(n, k, z);
        }

        var found = new List<(List<Spot>, bool)>();
        var ends = next.Values.ToHashSet();
        foreach (int start in next.Keys.OrderBy(ends.Contains).ThenBy(k => k).ToList())
        {
            if (!next.ContainsKey(start))
            {
                continue;
            }

            var line = new List<Spot> { spots[start] };
            int at = start;
            while (next.Remove(at, out int to))
            {
                line.Add(spots[to]);
                at = to;
            }

            found.Add((line, at == start));
        }

        return found;

        static void Side(bool from, bool to, int edge, ref Span<int> enter, ref Span<int> leave, ref int ins, ref int outs)
        {
            if (!from && to)
            {
                enter[ins++] = edge;
            }
            else if (from && !to)
            {
                leave[outs++] = edge;
            }
        }
    }

    /// <summary>
    /// Nó acima do nível. O de fora da área, encostado num alto de dentro, conta como baixo: entre os dois pode haver um vale mais estreito
    /// que a grade (a calota e a parede em volta dela), e a volta passa por ele.
    /// </summary>
    private bool High(int k, double z)
    {
        bool Up(int n) => _on[n] && _tip[n] > z;
        return _tip[k] > z && (_on[k] || !Inner(k) || !(Up(k + 1) || Up(k - 1) || Up(k + _nx) || Up(k - _nx) || Up(k + _nx + 1) || Up(k + _nx - 1) || Up(k - _nx + 1) || Up(k - _nx - 1)));
    }

    /// <summary>Ponto entre um nó alto e um baixo em que a ponta encosta na altura <paramref name="z"/>, pelo lado que não entra na peça.</summary>
    private Spot OnSurface(int high, int low, double z)
    {
        Point2 a = Node(high), b = Node(low);
        double up = 0, down = 1, upZ = _tip[high], downZ = _tip[low];
        bool half = false, border = downZ > z;
        while ((border || z - downZ > HeightTolerance) && (down - up) * _h > 1e-4)
        {
            // alterna a reta entre os dois lados com o meio, para não parar perto de um degrau
            double part = half || border || double.IsInfinity(downZ) ? 0.5 : Math.Min(((upZ - z) / (upZ - downZ)) + 1e-3, 0.999), t = up + ((down - up) * part);
            double x = a.X + ((b.X - a.X) * t), y = a.Y + ((b.Y - a.Y) * t), tip = Tip(x, y);
            if (tip > z && (!border || _allowed(x, y) is not null))
            {
                (up, upZ) = (t, tip);
            }
            else
            {
                (down, downZ) = (t, tip);
                border = tip > z;
            }

            half = !half;
        }

        if (border)
        {
            return new Spot(new Point2(a.X + ((b.X - a.X) * up), a.Y + ((b.Y - a.Y) * up)), false); // a área acaba antes de chegar no nível
        }

        var at = new Point2(a.X + ((b.X - a.X) * down), a.Y + ((b.Y - a.Y) * down));
        double run = down - (CliffRun / _h);
        if (Tip(a.X + ((b.X - a.X) * run), a.Y + ((b.Y - a.Y) * run)) - z > CliffSlope * CliffRun)
        {
            if (_on[high] && _on[low])
            {
                Interlocked.Increment(ref _cliffs);
            }

            return new Spot(at, false, true);
        }

        return new Spot(at, _allowed(at.X, at.Y) is not null);
    }

    /// <summary>Os trechos do contorno dentro da área, cada ponta levada até a borda dela.</summary>
    private IEnumerable<(List<Point2>, bool)> Inside(List<Spot> spots, bool closed, double z)
    {
        Bridge(spots, closed, z);
        if (spots.TrueForAll(s => s.Ok) && !spots.Zip(spots.Skip(1)).Any(p => Tip((p.First.At.X + p.Second.At.X) / 2, (p.First.At.Y + p.Second.At.Y) / 2) > z + _p.Tolerance))
        {
            return [([.. spots.Select(s => s.At)], closed)];
        }

        if (closed && spots.TrueForAll(s => s.Ok))
        {
            var ring = new List<Point2> { spots[0].At };
            if (spots.Skip(1).All(s =>
            {
                bool fits = GoAround(ring, s.At, z, 0);
                ring.Add(s.At);
                return fits;
            }))
            {
                return [(ring, true)];
            }
        }

        if (closed)
        {
            // começa fora da área, para nenhum trecho ficar partido no começo da lista
            int off = Math.Max(0, spots.FindIndex(s => !s.Ok));
            spots = [.. spots.Skip(off), .. spots.Skip(1).Take(off)];
        }

        var found = new List<(List<Point2>, bool)>();
        List<Point2>? run = null;
        bool cliff = false; // o trecho começou numa parede em pé
        for (int i = 0; i < spots.Count; i++)
        {
            if (spots[i].Ok)
            {
                if (run is null)
                {
                    run = [];
                    cliff = i > 0 && spots[i - 1].Cliff;
                    if (i > 0)
                    {
                        run.Add(Border(spots[i].At, spots[i - 1].At, z));
                    }
                }
                else if (!GoAround(run, spots[i].At, z, 0))
                {
                    // a reta entre os dois pontos passaria por um canto da peça
                    found.Add((run, false));
                    run = [];
                }

                run.Add(spots[i].At);
            }
            else if (run is not null)
            {
                run.Add(Border(run[^1], spots[i].At, z));
                if (!(cliff || spots[i].Cliff) || Length(run) > _p.StepOver)
                {
                    found.Add((run, false)); // pedaço curto encostado na parede em pé é ruído dela
                }

                run = null;
            }
        }

        if (run is not null)
        {
            found.Add((run, false));
        }

        // sem escolha de faces, pedaço curto solto na borda da área também é ruído (a quina da parede em volta)
        double least = double.IsInfinity(_floor) ? _h / 2 : 3 * _p.StepOver;
        return found.Where(r => Length(r.Item1) > least);
    }

    /// <summary>
    /// Falha curta no meio da volta (até dois passos) em que a ponta não entra na peça é o contato que pulou para a face vizinha, num canto
    /// ou no facetado da malha: a volta segue.
    /// </summary>
    private void Bridge(List<Spot> spots, bool closed, double z)
    {
        int n = closed ? spots.Count - 1 : spots.Count, first = spots.FindIndex(s => s.Ok);
        if (first < 0)
        {
            return;
        }

        for (int i = first; i < first + n;)
        {
            int count = 0;
            double length = 0;
            bool blocked = false;
            while (count < n && (closed || i + count < n) && spots[(i + count) % n] is { Ok: false } s)
            {
                length += Apart(s.At, spots[(i + count + n - 1) % n].At);
                blocked |= s.Cliff || Tip(s.At.X, s.At.Y) > z + _p.Tolerance;
                count++;
            }

            if (count > 0 && !blocked && length <= 2 * _p.StepOver && (closed || i + count < n))
            {
                for (int k = i; k < i + count; k++)
                {
                    spots[k % n] = spots[k % n] with { Ok = true };
                }
            }

            i += Math.Max(count, 1);
        }

        if (closed)
        {
            spots[^1] = spots[0];
        }
    }

    /// <summary>
    /// Onde a reta até <paramref name="to"/> entraria na peça, põe na volta pontos afastados dela (para a esquerda, o lado de fora);
    /// false se não acha lugar perto.
    /// </summary>
    private bool GoAround(List<Point2> run, Point2 to, double z, int depth)
    {
        Point2 from = run[^1];
        double x = (from.X + to.X) / 2, y = (from.Y + to.Y) / 2, length = Apart(from, to);
        if (Tip(x, y) <= z + _p.Tolerance)
        {
            return true;
        }

        if (depth > 4 || length < 1e-3)
        {
            return false;
        }

        double nx = (from.Y - to.Y) / length, ny = (to.X - from.X) / length, inside = 0, free = length / 64;
        while (Tip(x + (nx * free), y + (ny * free)) > z)
        {
            (inside, free) = (free, free * 2);
            if (free > length)
            {
                return false;
            }
        }

        while (free - inside > 1e-4)
        {
            double middle = (inside + free) / 2;
            (inside, free) = Tip(x + (nx * middle), y + (ny * middle)) > z ? (middle, free) : (inside, middle);
        }

        var at = new Point2(x + (nx * free), y + (ny * free));
        if (_allowed(at.X, at.Y) is null || !GoAround(run, at, z, depth + 1))
        {
            return false;
        }

        run.Add(at);
        return GoAround(run, to, z, depth + 1);
    }

    private Point2 Border(Point2 inside, Point2 outside, double z)
    {
        for (int i = 0; i < 8; i++)
        {
            var middle = new Point2((inside.X + outside.X) / 2, (inside.Y + outside.Y) / 2);
            bool serves = _allowed(middle.X, middle.Y) is { } tip && Math.Abs(tip - z) <= 10 * HeightTolerance;
            (inside, outside) = serves ? (middle, outside) : (inside, middle);
        }

        return inside;
    }

    /// <summary>Trechos da volta que fazem falta: falha curta entre dois é preenchida e cada ponta passa um pouco, para não ficar marca na emenda.</summary>
    private IEnumerable<(List<Point2> Points, bool Closed, int At)> Needed(List<Point2> points, bool closed, bool[] needed)
    {
        if (!needed.Contains(true))
        {
            return [];
        }

        if (!needed.Contains(false))
        {
            return [(points, closed, 0)];
        }

        int n = closed ? points.Count - 1 : points.Count;
        int start = closed ? Array.IndexOf(needed, true) : 0;
        int Next(int i) => closed ? (i + 1) % n : i + 1;
        var gaps = new List<(int From, int Count)>(); // trechos que sobram
        for (int i = 0; i < n;)
        {
            int k = (start + i) % n, count = 0;
            double length = 0;
            while (i + count < n && !needed[(k + count) % n])
            {
                int at = (k + count) % n;
                length += Next(at) < points.Count ? Apart(points[at], points[Next(at)]) : 0;
                count++;
            }

            if (count > 0 && length > 3 * _p.StepOver)
            {
                gaps.Add((i, count));
            }

            i += Math.Max(count, 1);
        }

        if (gaps.Count == 0)
        {
            return [(points, closed, 0)];
        }

        int over = (int)Math.Ceiling(_p.StepOver / 2 / _h);
        var used = new bool[n + 1];
        Array.Fill(used, true, 0, n);
        foreach ((int from, int count) in gaps)
        {
            bool open = !closed && from == 0, last = !closed && from + count == n;
            for (int i = open ? from : from + over; i < (last ? from + count : from + count - over); i++)
            {
                used[i] = false;
            }
        }

        var found = new List<(List<Point2>, bool, int)>();
        int began = -1;
        for (int i = 0; i <= n; i++)
        {
            if (used[i] && began < 0)
            {
                began = i;
            }
            else if (!used[i] && began >= 0)
            {
                if (i - began > 1)
                {
                    int from = (start + began) % n;
                    found.Add(([.. Enumerable.Range(began, i - began).Select(q => points[(start + q) % n])], false, from));
                }

                began = -1;
            }
        }

        return found;
    }

    /// <summary>Pontos das voltas em células, para achar o mais perto até uma distância.</summary>
    private sealed class Near(double far)
    {
        private readonly Dictionary<(int, int), List<(Point2 At, double Z)>> _cells = [];

        private const int Rings = 5;

        private readonly double _size = far / Rings;

        private (int, int) Cell(Point2 q) => ((int)Math.Floor(q.X / _size), (int)Math.Floor(q.Y / _size));

        public void Add(List<Point2> points, double z)
        {
            foreach (Point2 q in points)
            {
                if (!_cells.TryGetValue(Cell(q), out List<(Point2, double)>? cell))
                {
                    _cells[Cell(q)] = cell = [];
                }

                cell.Add((q, z));
            }
        }

        public (Point2 At, double Z)? Closest(Point2 q)
        {
            (int cx, int cy) = Cell(q);
            double best = far;
            (Point2, double)? found = null;
            for (int ring = 0; ring <= Rings && (found is null || best > (ring - 1) * _size); ring++)
            {
                for (int x = cx - ring; x <= cx + ring; x++)
                {
                    int step = Math.Abs(x - cx) == ring || ring == 0 ? 1 : 2 * ring;
                    for (int y = cy - ring; y <= cy + ring; y += step)
                    {
                        if (!_cells.TryGetValue((x, y), out List<(Point2 At, double Z)>? cell))
                        {
                            continue;
                        }

                        foreach ((Point2 at, double z) in cell)
                        {
                            // na parede inclinada as voltas quase se cobrem em planta: empate fica com a mais alta
                            if (Apart(at, q) is var d && d <= best)
                            {
                                (best, found) = (d, (at, z));
                            }
                        }
                    }
                }
            }

            return found;
        }
    }

    // ------------------------------------------------------------- percurso

    private List<ToolMove> Path(List<Lap> laps, CamTool tool, CamLevels levels)
    {
        var moves = new List<ToolMove>();
        var left = new List<Lap>(laps);
        Lap? lap = null;
        Point2 at = default;
        while (left.Count > 0)
        {
            (List<Point2> Points, List<Point3> Link, Lap Lap)? next = lap is null ? null : Linked(left, at, lap.Z);
            if (next is { } n)
            {
                foreach (Point3 q in n.Link)
                {
                    Cut(q);
                }
            }
            else
            {
                // sem ligação pela superfície: termina a área em que está antes de ir para outra
                List<Lap> same = lap is null ? [] : left.FindAll(l => l.Part == lap.Part);
                List<Lap> from = same.Count > 0 ? same : left;
                double top = from.Max(l => l.Z);
                Lap to = from.Where(l => l.Z >= top - 1e-9).MinBy(l => lap is null ? 0 : StartOf(l, at).Distance)!;
                List<Point2> points = StartOf(to, lap is null ? to.Points[0] : at).Points;
                next = (points, [], to);
                if (moves.Count > 0)
                {
                    moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.ClearanceZ));
                }

                moves.Add(new ToolMove(MoveKind.Rapid, points[0].X, points[0].Y, moves.Count == 0 ? levels.SafeZ : levels.ClearanceZ));
                moves.Add(new ToolMove(MoveKind.Rapid, points[0].X, points[0].Y, levels.ClearanceZ));
                moves.Add(new ToolMove(MoveKind.Feed, points[0].X, points[0].Y, to.Z, Feed: tool.FeedZ));
            }

            lap = next.Value.Lap;
            left.Remove(lap);
            foreach (Point2 q in Simplify(next.Value.Points, _p.Tolerance).Skip(1))
            {
                Cut(new Point3(q.X, q.Y, lap.Z));
            }

            at = next.Value.Points[^1];
        }

        return moves;

        void Cut(Point3 q)
        {
            ToolMove from = moves[^1];
            double dx = q.X - from.X, dy = q.Y - from.Y, down = from.Z - q.Z, length = Math.Sqrt((dx * dx) + (dy * dy) + (down * down));
            if (length < 1e-6)
            {
                return;
            }

            // descendo a superfície, a parte em Z não passa do avanço em Z
            double feed = down > 1e-9 ? Math.Min(tool.FeedXY, Math.Max(1, Math.Floor(tool.FeedZ * length / down))) : tool.FeedXY;
            moves.Add(new ToolMove(MoveKind.Feed, q.X, q.Y, q.Z, Feed: feed));
        }
    }

    /// <summary>A volta mais alta que dá para alcançar daqui seguindo a superfície.</summary>
    private (List<Point2> Points, List<Point3> Link, Lap Lap)? Linked(List<Lap> left, Point2 at, double z)
    {
        double far = 3 * Math.Max(_p.StepOver, _h);
        var near = left.Where(l => l.Box.MinX - far <= at.X && l.Box.MaxX + far >= at.X && l.Box.MinY - far <= at.Y && l.Box.MaxY + far >= at.Y)
            .Select(l => (Lap: l, Start: StartOf(l, at))).Where(c => c.Start.Distance <= far)
            .OrderByDescending(c => c.Lap.Z).ThenBy(c => c.Start.Distance);
        foreach ((Lap lap, (List<Point2> points, _)) in near)
        {
            if (Link(at, z, points[0], lap.Z) is { } link)
            {
                return (points, link, lap);
            }
        }

        return null;
    }

    /// <summary>Os pontos da volta começando perto de <paramref name="at"/>: a fechada em qualquer ponto, a aberta numa das pontas.</summary>
    private static (List<Point2> Points, double Distance) StartOf(Lap lap, Point2 at)
    {
        List<Point2> p = lap.Points;
        if (!lap.Closed)
        {
            double head = Apart(p[0], at), tail = Apart(p[^1], at);
            return head <= tail ? (p, head) : ([.. Enumerable.Reverse(p)], tail);
        }

        int first = 0;
        for (int i = 1; i < p.Count - 1; i++)
        {
            first = Apart(p[i], at) < Apart(p[first], at) ? i : first;
        }

        return ([.. p.Skip(first), .. p.Skip(1).Take(first)], Apart(p[first], at));
    }

    /// <summary>Caminho em linha reta na planta seguindo a superfície; null se ele sai da área ou passa por um degrau.</summary>
    private List<Point3>? Link(Point2 from, double fromZ, Point2 to, double toZ)
    {
        int parts = Math.Max(1, (int)Math.Ceiling(Apart(from, to) / Math.Min(_h, 0.1)));
        var link = new List<Point3>();
        var before = new Point3(from.X, from.Y, fromZ);
        for (int i = 1; i <= parts; i++)
        {
            double x = from.X + ((to.X - from.X) * i / parts), y = from.Y + ((to.Y - from.Y) * i / parts);
            double? z = i == parts ? toZ : _allowed(x, y);
            if (z is null || !Follow(link, before, new Point3(x, y, z.Value)))
            {
                return null;
            }

            before = link[^1];
        }

        return link;
    }

    /// <summary>Põe no caminho o trecho até <paramref name="b"/>, dividido onde a reta entraria na peça; false = degrau.</summary>
    private bool Follow(List<Point3> path, Point3 a, Point3 b)
    {
        double x = (a.X + b.X) / 2, y = (a.Y + b.Y) / 2, length = Apart(new Point2(a.X, a.Y), new Point2(b.X, b.Y));
        // subida forte: divide até ver se é rampa ou degrau
        double rise = Math.Abs(a.Z - b.Z);
        bool cliff = rise > (length > 0.02 ? 0.1 : Math.Max(HeightTolerance, CliffSlope * length));
        if (length > 1e-6 && Tip(x, y) is var z && (cliff || z > ((a.Z + b.Z) / 2) + (_p.Tolerance / 2)))
        {
            return length > 4 * CliffRun && Follow(path, a, new Point3(x, y, z)) && Follow(path, path[^1], b);
        }

        path.Add(b);
        return true;
    }

    private static double Length(List<Point2> p) => p.Zip(p.Skip(1), Apart).Sum();

    private static double Apart(Point2 a, Point2 b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>Tira os pontos a menos de <paramref name="tolerance"/> do segmento entre os mantidos. A volta fechada parte no ponto mais longe do começo.</summary>
    private static List<Point2> Simplify(List<Point2> p, double tolerance)
    {
        if (p.Count <= 2)
        {
            return p;
        }

        var keep = new bool[p.Count];
        keep[0] = keep[^1] = true;
        var spans = new Stack<(int, int)>();
        spans.Push((0, p.Count - 1));
        while (spans.TryPop(out (int From, int To) s))
        {
            double dx = p[s.To].X - p[s.From].X, dy = p[s.To].Y - p[s.From].Y, size = (dx * dx) + (dy * dy), worst = 0;
            int at = -1;
            for (int i = s.From + 1; i < s.To; i++)
            {
                double t = size < 1e-12 ? 0 : Math.Clamp((((p[i].X - p[s.From].X) * dx) + ((p[i].Y - p[s.From].Y) * dy)) / size, 0, 1);
                double off = Apart(p[i], new Point2(p[s.From].X + (dx * t), p[s.From].Y + (dy * t)));
                (worst, at) = off > worst ? (off, i) : (worst, at);
            }

            if (worst > tolerance)
            {
                keep[at] = true;
                spans.Push((s.From, at));
                spans.Push((at, s.To));
            }
        }

        return [.. p.Where((_, i) => keep[i])];
    }
}
