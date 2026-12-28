using System.Collections.Concurrent;
using CncStudio.Core.Cam;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>CAM-DESBASTE-ENTRADAS-01: como a fresa do desbaste 3D desce no material.</summary>
public enum RoughEntryKind
{
    /// <summary>Reto para baixo.</summary>
    Plunge,

    /// <summary>Em rampa, ao longo do percurso.</summary>
    Ramp,

    /// <summary>Em hélice; onde ela não cabe, em rampa.</summary>
    Helix,
}

/// <summary>
/// CAM-DESBASTE-ENTRADAS-01: a entrada do desbaste. <paramref name="RampAngle"/>: maior ângulo da rampa e da hélice (graus);
/// <paramref name="Stock"/>: o bruto em XY, <paramref name="HasMaterial"/>: onde há material nele (null = na caixa toda).
/// </summary>
public record RoughEntry(double RampAngle, (double MinX, double MinY, double MaxX, double MaxY)? Stock = null, Func<double, double, bool>? HasMaterial = null)
{
    public RoughEntryKind Kind { get; init; } = RoughEntryKind.Ramp;

    /// <summary>Ø do furo que a hélice abre (mm), maior que o da ferramenta.</summary>
    public double HelixDiameter { get; init; }
}

/// <summary>
/// CAM-DESBASTE-VOLTAS-01: desbaste em voltas no contorno. <paramref name="RampAngle"/>: maior ângulo da entrada em rampa (graus);
/// <paramref name="Stock"/>: o bruto em XY, <paramref name="HasMaterial"/>: onde há material nele (null = na caixa toda).
/// </summary>
public sealed record RoughLoops(double RampAngle, (double MinX, double MinY, double MaxX, double MaxY)? Stock = null, Func<double, double, bool>? HasMaterial = null)
    : RoughEntry(RampAngle, Stock, HasMaterial);

/// <summary>
/// CAM-DESBASTE-VOLTAS-01: em cada nível, voltas paralelas ao contorno da peça (com a sobra), da mais afastada até a parede. Lado aberto: a
/// ferramenta entra por fora do bruto. Área fechada: entra em rampa na volta de dentro e abre até a parede. O material é acompanhado numa
/// grade, e o que ficar em pé entre as voltas ganha volta extra. CAM-DESBASTE-ENTRADAS-01: também as linhas em X que entram em rampa ou hélice.
/// </summary>
internal static class SurfaceRoughLoops
{
    /// <summary>Vezes que cada nível é conferido: as voltas e, depois, o que ficou em pé entre elas.</summary>
    private const int Rounds = 3;

    public static (List<ToolMove> Moves, int Levels, List<string> Warnings) Run(ITipCutter cutter, ToolProfile profile, CamTool tool, CamLevels levels, RoughParams p,
        (double MinX, double MinY, double MaxX, double MaxY) box, IReadOnlyList<Point2>? region, Func<double, IEnumerable<(Point2 A, Point2 B)>>? lines = null)
    {
        RoughEntry entry = p.Loops ?? p.LineEntry!;
        (double x0, double y0, double x1, double y1) = entry.Stock ?? box;
        var map = HeightMap.CreateForStock(Stock.Block(x0, x1, y0, y1, Math.Min(levels.BottomZ, levels.TopZ) - 1, levels.TopZ));
        if (entry.HasMaterial is { } has)
        {
            map.SetMaterialShape(has);
        }

        var field = new Field(cutter, profile, tool.Radius, levels, p, map, region, grid: lines is null);
        var path = new LoopPath(field, map, tool, levels, p.StepOver)
        {
            Straight = entry.Kind == RoughEntryKind.Plunge,
            RampLimit = entry.Kind == RoughEntryKind.Plunge ? null : entry.RampAngle,
            HelixDiameter = entry.Kind == RoughEntryKind.Helix ? entry.HelixDiameter : null,
        };
        int passes = 0;
        foreach (double level in levels.Depths())
        {
            bool cut = lines is not null && path.CutLines(lines(level), level);
            for (int round = 0; lines is null && round < Rounds; round++)
            {
                field.Extra = round > 0;
                bool[] mask = field.Mask(level);
                if (!mask.Contains(true) || !path.Cut(field.Loops(mask, level), level))
                {
                    break;
                }

                cut = true;
            }

            passes += cut ? 1 : 0;
        }

        string where = lines is null ? "volta" : "linha";
        static string Points(int n) => $"{n} {(n == 1 ? "ponto" : "pontos")}";
        var warnings = new List<string>();
        if (path.Helices > 0)
        {
            warnings.Add($"Entrada em hélice de Ø{entry.HelixDiameter:0.##} mm em {Points(path.Helices)}, com rampa de até {path.HelixAngle:0.#}°.");
        }

        if (path.HelixMisses > 0)
        {
            warnings.Add($"Entrada em hélice não coube em {Points(path.HelixMisses)}: ali entra em rampa ao longo da {where}, com o mesmo ângulo.");
        }

        if (path.RampAngle > 0)
        {
            warnings.Add($"Entrada em rampa de até {path.RampAngle:0.#}° ao longo da {where}.");
        }

        if (path.Straights > 0)
        {
            warnings.Add($"Entrada a prumo em {Points(path.Straights)}, escolhida na operação. Confira se a fresa corta no centro.");
        }

        if (path.Plunges > 0)
        {
            warnings.Add($"Entrada a prumo em {Points(path.Plunges)}: a {where} é curta demais para rampa. Confira se a fresa corta no centro.");
        }

        return (path.Moves, passes, warnings);
    }

    /// <summary>Grade das posições do centro da fresa, com a altura mais baixa que a ponta pode ter em cada uma (∞ = fora do limite).</summary>
    private sealed class Field : LoopGrid, ILoopField
    {
        private const double MaxNodes = 1e6;

        private readonly ITipCutter _cutter;
        private readonly HeightMap _map;
        private readonly IReadOnlyList<Point2>? _region;
        private readonly double[] _height;
        private readonly double _radius, _stepOver, _stock, _floor;

        public Field(ITipCutter cutter, ToolProfile profile, double radius, CamLevels levels, RoughParams p, HeightMap map, IReadOnlyList<Point2>? region, bool grid)
        {
            (_cutter, _map, _region, Profile, _radius) = (cutter, map, region, profile, radius);
            (_stepOver, _stock, _floor) = (p.StepOver, p.AxialStock, levels.BottomZ);
            double x0 = map.OriginX - radius, y0 = map.OriginY - radius, x1 = map.OriginX + map.Width + radius, y1 = map.OriginY + map.Height + radius;
            if (region is not null)
            {
                (x0, y0) = (Math.Max(x0, region.Min(q => q.X)), Math.Max(y0, region.Min(q => q.Y)));
                (x1, y1) = (Math.Min(x1, region.Max(q => q.X)), Math.Min(y1, region.Max(q => q.Y)));
            }

            double width = Math.Max(0, x1 - x0), length = Math.Max(0, y1 - y0);
            Step = Math.Max(Math.Clamp(Math.Min(radius / 8, p.StepOver / 4), 0.1, 0.5), Math.Sqrt(width * length / MaxNodes));
            // a grade passa uma linha da borda para toda volta fechar
            (X0, Y0) = (x0 - (1.5 * Step), y0 - (1.5 * Step));
            (Columns, Rows) = ((int)Math.Ceiling(width / Step) + 4, (int)Math.Ceiling(length / Step) + 4);
            _height = new double[grid ? Columns * Rows : 0];
            if (!grid)
            {
                return; // as linhas têm as posições delas
            }

            Cores.Each(Rows, row =>
            {
                for (int k = row * Columns; k < (row + 1) * Columns; k++)
                {
                    _height[k] = Allowed(At(k)) ? Height(At(k)) : double.PositiveInfinity;
                }
            });
        }

        public ToolProfile Profile { get; }

        /// <summary>Procura só o que ficou em pé: a fresa conta um pouco mais fina e a marca normal entre duas voltas não conta.</summary>
        public bool Extra { get; set; }

        public double Height(Point2 p) => _cutter.TipHeight(p.X, p.Y) is { } z ? Math.Max(z + _stock, _floor) : _floor;

        private bool Allowed(Point2 p) => _region is null || CamOperations.PointInside(_region, p);

        public bool Clear(Point2 p, double z) => Allowed(p);

        public bool Gains(Point2 p, double z)
        {
            double cell = _map.CellSize, radius = Extra ? Math.Max(_radius / 2, _radius - cell) : _radius;
            double least = Extra ? cell + Profile.HeightAt(Math.Min(_radius, 0.75 * _stepOver)) : 0.01;
            int c0 = Math.Max(0, (int)Math.Ceiling(((p.X - radius - _map.OriginX) / cell) - 0.5)), c1 = Math.Min(_map.Columns - 1, (int)Math.Floor(((p.X + radius - _map.OriginX) / cell) - 0.5));
            int r0 = Math.Max(0, (int)Math.Ceiling(((p.Y - radius - _map.OriginY) / cell) - 0.5)), r1 = Math.Min(_map.Rows - 1, (int)Math.Floor(((p.Y + radius - _map.OriginY) / cell) - 0.5));
            ReadOnlySpan<float> heights = _map.Heights;
            for (int row = r0; row <= r1; row++)
            {
                double dy = _map.CellCenterY(row) - p.Y;
                for (int column = c0; column <= c1; column++)
                {
                    double over = heights[(row * _map.Columns) + column] - z - least;
                    if (over <= 0 || _map.IsEmptyCell(column, row))
                    {
                        continue;
                    }

                    double dx = _map.CellCenterX(column) - p.X, d2 = (dx * dx) + (dy * dy);
                    if (d2 <= radius * radius && over > Profile.HeightAt(Math.Sqrt(d2)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Onde a fresa cabe neste nível e ainda tira material.</summary>
        public bool[] Mask(double level)
        {
            var mask = new bool[_height.Length];
            Cores.Each(Rows, row =>
            {
                for (int k = row * Columns; k < (row + 1) * Columns; k++)
                {
                    mask[k] = _height[k] <= level + 1e-9 && Gains(At(k), level);
                }
            });
            return mask;
        }

        /// <summary>
        /// As voltas do nível, da mais afastada da parede até ela. Sem parede (o nível passa por cima da peça), da borda do bruto para dentro.
        /// </summary>
        public List<List<Point2>> Loops(bool[] mask, double level)
        {
            var walls = new ConcurrentDictionary<Point2, bool>(); // pontos da borda que são parede; os outros são o fim do bruto
            List<List<Point2>> edges = Trace(k => mask[k], (a, b) =>
            {
                Point2 inside = At(a), outside = At(b);
                bool wall = false;
                for (int i = 0; i < 10; i++)
                {
                    var middle = new Point2((inside.X + outside.X) / 2, (inside.Y + outside.Y) / 2);
                    bool blocked = !Allowed(middle) || Height(middle) > level + 1e-9;
                    if (blocked || !Gains(middle, level))
                    {
                        (outside, wall) = (middle, blocked);
                    }
                    else
                    {
                        inside = middle;
                    }
                }

                if (wall || _height[b] > level + 1e-9)
                {
                    walls[inside] = true;
                }

                return inside;
            });

            bool toWall = !Extra && !walls.IsEmpty;
            double[] distance = Distance(edges.SelectMany(Pieces).Where(e => !toWall || (walls.ContainsKey(e.A) && walls.ContainsKey(e.B))));
            double deepest = Enumerable.Range(0, mask.Length).Where(k => mask[k] && !double.IsInfinity(distance[k])).Select(k => distance[k]).DefaultIfEmpty(0).Max();
            var loops = new List<List<Point2>>();
            for (int n = (int)Math.Floor(deepest / _stepOver); n >= 1; n--)
            {
                double d = n * _stepOver;
                var parallel = new ConcurrentDictionary<Point2, bool>();
                loops.AddRange(Trace(k => mask[k] && distance[k] > d, (a, b) =>
                {
                    Point2 p = At(a), q = At(b);
                    if (mask[b] || distance[b] <= d)
                    {
                        double t = Math.Clamp((distance[a] - d) / Math.Max(1e-9, distance[a] - (mask[b] || !toWall ? distance[b] : -distance[b])), 0, 1);
                        var at = new Point2(p.X + ((q.X - p.X) * t), p.Y + ((q.Y - p.Y) * t));
                        parallel[at] = true;
                        return at;
                    }

                    return p; // fim do bruto: a volta fecha por fora do material
                }).Where(l => l.Exists(parallel.ContainsKey)));
            }

            if (!toWall && !Extra)
            {
                loops.Reverse();
                return loops.Count > 0 ? loops : [.. edges.Select(Inward)];
            }

            loops.AddRange(edges.Where(e => Extra || e.Exists(walls.ContainsKey)).Select(Inward));
            return loops;
        }
    }
}
