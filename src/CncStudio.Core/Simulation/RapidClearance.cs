using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// FLANGE-AVISOS-01: confere se um G00 abaixo de Z0 passa só por onde os cortes anteriores já tiraram o material. Usado para tirar o aviso
/// "possível colisão" falso; na dúvida a linha fica de fora e o aviso continua. O material tirado conta só pelos movimentos de corte
/// (G00 que bate não abre caminho para o próximo) e só com ferramenta de forma e Ø conhecidos. A grade cobre apenas a vizinhança dos G00
/// conferidos, para não simular a peça inteira a cada análise.
/// </summary>
internal static class RapidClearance
{
    /// <summary>Célula da grade (mm); região grande demais para ela usa uma maior, até <see cref="MaxCell"/>.</summary>
    private const double Cell = 0.2;

    private const double MaxCell = 0.5;

    private const int MaxCellsPerSide = 1000;

    private const double ArcTolerance = 0.02;

    /// <summary>Folga no raio do G00 (mm): voltar rente à parede que a mesma ferramenta acabou de cortar não é bater.</summary>
    private const double Graze = 0.05;

    private const double Scallop = 0.02;

    /// <summary>Teto de contas por análise (células visitadas): acima dele o que falta conferir continua avisando.</summary>
    private const long MaxWork = 150_000_000;

    private sealed class Region(Bounds3 box)
    {
        public Bounds3 Box { get; set; } = box;

        public List<int> Moves { get; init; } = [];
    }

    /// <summary>
    /// Linhas de <paramref name="lines"/> em que nenhum G00 encosta no material. <paramref name="profileOf"/>: forma da ferramenta, null
    /// quando não é conhecida. O programa não pode girar a peça (quem chama confere).
    /// </summary>
    public static HashSet<int> ClearLines(ToolPath path, SetupStock stock, IReadOnlySet<int> lines, Func<int, ToolProfile?> profileOf,
        CancellationToken cancellationToken)
    {
        Bounds3 box = stock.Extent;
        var blocked = new HashSet<int>();
        List<Region> regions = Regions(path, lines, box, profileOf, blocked);
        long work = 0;
        foreach (Region region in regions)
        {
            if (region.Moves.All(i => blocked.Contains(path.Moves[i].LineNumber)))
            {
                continue;
            }

            if (Grid(region.Box, box, stock) is not { } map || !Check(path, region, map, profileOf, blocked, ref work, cancellationToken))
            {
                blocked.UnionWith(region.Moves.Select(i => path.Moves[i].LineNumber));
            }
        }

        return [.. lines.Except(blocked)];
    }

    // G00 a conferir agrupados por vizinhança: passes repetidos no mesmo lugar usam uma grade só
    private static List<Region> Regions(ToolPath path, IReadOnlySet<int> lines, Bounds3 stock, Func<int, ToolProfile?> profileOf, HashSet<int> blocked)
    {
        var regions = new List<Region>();
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Move m = path.Moves[i];
            if (!m.IsRapid || !lines.Contains(m.LineNumber) || Math.Min(m.Start.Z, m.End.Z) >= stock.Max.Z)
            {
                continue;
            }

            if (profileOf(m.Tool) is not { } profile)
            {
                blocked.Add(m.LineNumber);
                continue;
            }

            var reach = new Point3(profile.Radius, profile.Radius, 0);
            Bounds3 area = Bounds3.Empty.Include(m.Start - reach).Include(m.Start + reach).Include(m.End - reach).Include(m.End + reach);
            if (!Overlap(area, stock))
            {
                continue; // fora do bruto
            }

            var region = new Region(area) { Moves = [i] };
            for (int k = regions.Count - 1; k >= 0; k--)
            {
                if (Overlap(regions[k].Box, region.Box))
                {
                    region.Box = region.Box.Include(regions[k].Box.Min).Include(regions[k].Box.Max);
                    region.Moves.AddRange(regions[k].Moves);
                    regions.RemoveAt(k);
                }
            }

            regions.Add(region);
        }

        return regions;
    }

    private static bool Overlap(Bounds3 a, Bounds3 b) =>
        a.Max.X > b.Min.X && a.Min.X < b.Max.X && a.Max.Y > b.Min.Y && a.Min.Y < b.Max.Y;

    private static HeightMap? Grid(Bounds3 region, Bounds3 box, SetupStock stock)
    {
        double x0 = Math.Max(region.Min.X, box.Min.X), x1 = Math.Min(region.Max.X, box.Max.X);
        double y0 = Math.Max(region.Min.Y, box.Min.Y), y1 = Math.Min(region.Max.Y, box.Max.Y);
        double cell = Math.Max(Cell, Math.Max(x1 - x0, y1 - y0) / MaxCellsPerSide);
        if (cell > MaxCell)
        {
            return null;
        }

        var map = new HeightMap(x0, y0, Math.Max(1, (int)Math.Ceiling((x1 - x0) / cell)), Math.Max(1, (int)Math.Ceiling((y1 - y0) / cell)), cell,
            box.Max.Z, box.Min.Z);
        if (stock.IsRound || stock.Kind == SetupStockKind.Hexagon)
        {
            SimulationFactory.ApplyRoundShape(map, stock);
        }

        return map;
    }

    /// <summary>Corta na ordem do programa e confere cada G00 da região. False = passou do teto de contas.</summary>
    private static bool Check(ToolPath path, Region region, HeightMap map, Func<int, ToolProfile?> profileOf, HashSet<int> blocked, ref long work,
        CancellationToken cancellationToken)
    {
        double maxX = map.OriginX + map.Width, maxY = map.OriginY + map.Height;
        var pending = new HashSet<int>(region.Moves);
        int last = region.Moves.Max();
        var points = new List<Point3>();
        for (int i = 0; i <= last; i++)
        {
            Move m = path.Moves[i];
            if (m.IsRapid)
            {
                if (pending.Contains(i) && !blocked.Contains(m.LineNumber) && Hits(map, m, profileOf(m.Tool)!.Radius - Graze, ref work))
                {
                    blocked.Add(m.LineNumber);
                }

                continue;
            }

            if (profileOf(m.Tool) is not { } profile)
            {
                continue; // forma desconhecida: o que ela corta não conta como tirado
            }

            double reach = profile.Radius + (m.IsArc ? m.Length : 0);
            if (Math.Max(m.Start.X, m.End.X) + reach < map.OriginX || Math.Min(m.Start.X, m.End.X) - reach > maxX
                || Math.Max(m.Start.Y, m.End.Y) + reach < map.OriginY || Math.Min(m.Start.Y, m.End.Y) - reach > maxY)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            points.Clear();
            points.Add(m.Start);
            m.AppendPolyline(points, ArcTolerance);
            double cells = Math.PI * profile.Radius * profile.Radius / (map.CellSize * map.CellSize);
            for (int p = 0; p + 1 < points.Count; p++)
            {
                int count = Steps(points[p], points[p + 1], profile.Radius);
                for (int k = 0; k <= count; k++)
                {
                    Point3 at = Point3.Lerp(points[p], points[p + 1], (double)k / count);
                    work++;
                    if (at.X + profile.Radius < map.OriginX || at.X - profile.Radius > maxX || at.Y + profile.Radius < map.OriginY || at.Y - profile.Radius > maxY)
                    {
                        continue;
                    }

                    work += (long)cells;
                    map.CutProfile(at.X, at.Y, profile, at.Z);
                }

                if (work > MaxWork)
                {
                    return false;
                }
            }
        }

        return work <= MaxWork;
    }

    // Entre duas posições seguidas a fresa deixa uma crista de s² / 8r na lateral: o passo sai dela, menor que a folga <see cref="Graze"/>
    private static int Steps(Point3 a, Point3 b, double radius) =>
        Math.Max(1, (int)Math.Ceiling(Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y))) / Math.Sqrt(8 * Math.Max(radius, 0.05) * Scallop)));

    /// <summary>
    /// O G00 encosta no material? Na diagonal confere a reta e também o caminho "quebrado" (os dois eixos na mesma velocidade e depois o que
    /// falta), que é como muitas máquinas andam no rápido.
    /// </summary>
    private static bool Hits(HeightMap map, Move m, double radius, ref long work)
    {
        if (Swept(map, m.Start, m.End, radius, ref work))
        {
            return true;
        }

        double dx = m.End.X - m.Start.X, dy = m.End.Y - m.Start.Y, both = Math.Min(Math.Abs(dx), Math.Abs(dy));
        if (both < 1e-6)
        {
            return false;
        }

        // Z no ponto mais baixo do movimento: a ordem em que a máquina termina cada eixo não é conhecida
        double z = Math.Min(m.Start.Z, m.End.Z);
        var from = new Point3(m.Start.X, m.Start.Y, z);
        var corner = new Point3(m.Start.X + (Math.Sign(dx) * both), m.Start.Y + (Math.Sign(dy) * both), z);
        return Swept(map, from, corner, radius, ref work) || Swept(map, corner, new Point3(m.End.X, m.End.Y, z), radius, ref work);
    }

    private static bool Swept(HeightMap map, Point3 a, Point3 b, double radius, ref long work)
    {
        int count = Steps(a, b, radius);
        int cells = (int)(4 * radius * radius / (map.CellSize * map.CellSize));
        for (int k = 0; k <= count; k++)
        {
            Point3 at = Point3.Lerp(a, b, (double)k / count);
            work += cells;
            if (map.TouchesDisc(at.X, at.Y, 0, radius, at.Z))
            {
                return true;
            }
        }

        return false;
    }
}
