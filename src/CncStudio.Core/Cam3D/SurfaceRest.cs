using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// CAM-RESTO3D-01: a sobra de uma operação 3D, no referencial do trabalho: o material como está, até onde ele deveria ter saído e as
/// células que são sobra. Vem da simulação (<see cref="CamLeftover"/>): verificação, nunca garantia.
/// </summary>
public sealed class RestArea3D
{
    /// <summary>Células em volta da sobra que a fresa pode encostar: junto da parede a comparação não acusa a primeira célula.</summary>
    private const int Margin = 2;

    private readonly float[] _heights;
    private readonly bool[]? _empty;
    private readonly HeightMap _shape;

    private RestArea3D(HeightMap shape, float[] heights, bool[]? empty, bool[] target, float[] low, double wall, double floor, double bottomZ)
    {
        _shape = shape;
        _heights = heights;
        _empty = empty;
        Target = target;
        Low = low;
        Wall = wall;
        Floor = floor;
        BottomZ = bottomZ;
        Near = Grow(target, shape.Columns, shape.Rows, Margin + (int)Math.Ceiling(wall / shape.CellSize));
    }

    /// <summary>Células com sobra.</summary>
    internal bool[] Target { get; }

    /// <summary>A sobra e as células vizinhas: fora daqui a fresa não tira material alto.</summary>
    internal bool[] Near { get; }

    /// <summary>Até onde o material deveria ter saído (só vale nas células com sobra).</summary>
    internal float[] Low { get; }

    /// <summary>Sobremetal digitado na operação de origem (desbaste): o resto também o deixa.</summary>
    public double Wall { get; }

    public double Floor { get; }

    /// <summary>Fundo digitado na operação de origem.</summary>
    public double BottomZ { get; }

    public double CellSize => _shape.CellSize;

    public bool IsEmpty => !Target.Contains(true);

    /// <summary>CAM-DESEMPENHO-01: a mesma sobra no mesmo material, valor a valor (sem tolerância).</summary>
    internal bool SameAs(RestArea3D other) => ReferenceEquals(this, other)
        || (Wall.Equals(other.Wall) && Floor.Equals(other.Floor) && BottomZ.Equals(other.BottomZ)
            && _shape.OriginX.Equals(other._shape.OriginX) && _shape.OriginY.Equals(other._shape.OriginY) && _shape.CellSize.Equals(other._shape.CellSize)
            && _shape.Columns == other._shape.Columns && _shape.Rows == other._shape.Rows && _shape.TopZ.Equals(other._shape.TopZ) && _shape.BottomZ.Equals(other._shape.BottomZ)
            && _heights.AsSpan().SequenceEqual(other._heights) && Target.AsSpan().SequenceEqual(other.Target) && Low.AsSpan().SequenceEqual(other.Low)
            && (_empty is null ? other._empty is null : other._empty is not null && _empty.AsSpan().SequenceEqual(other._empty)));

    /// <summary>Cópia do material como está antes da operação de resto.</summary>
    internal HeightMap Material() => Material(_heights);

    internal HeightMap Material(float[] heights)
    {
        var map = new HeightMap(_shape.OriginX, _shape.OriginY, _shape.Columns, _shape.Rows, _shape.CellSize, _shape.TopZ, _shape.BottomZ);
        map.Load(heights, _empty);
        return map;
    }

    /// <summary>
    /// Sobra (mm³) e a maior altura com o material <paramref name="heights"/>, <paramref name="offset"/> acima dele. A camada mais fina que
    /// uma célula também conta (o Validar não a acusa): sem isso uma fresa grande demais pareceria limpar o canto.
    /// </summary>
    internal (double Volume, double Height) Left(ReadOnlySpan<float> heights, double offset = 0)
    {
        double sum = 0, highest = 0;
        for (int k = 0; k < Target.Length; k++)
        {
            double left = Target[k] ? heights[k] + offset - Low[k] - Floor : 0;
            if (left > 0)
            {
                sum += left;
                highest = Math.Max(highest, left);
            }
        }

        return (sum * CellSize * CellSize, highest);
    }

    /// <summary>
    /// A sobra da operação <paramref name="operation"/> em <paramref name="result"/>. <paramref name="grid"/> é o material do mesmo passo,
    /// e <paramref name="zero"/> o zero que leva a grade ao referencial do trabalho. <paramref name="previous"/>: a área do resto anterior
    /// da mesma origem; o que ele deixou continua sendo sobra, mesmo mais fino que uma célula.
    /// </summary>
    internal static RestArea3D From(HeightMap grid, CamLeftoverResult result, int operation, CamOperationSpec source, Point3 zero, RestArea3D? previous = null)
    {
        int count = grid.Columns * grid.Rows;
        var heights = new float[count];
        var low = new float[count];
        var target = new bool[count];
        bool[]? empty = grid.HasEmptyCells ? new bool[count] : null;
        for (int k = 0; k < count; k++)
        {
            heights[k] = (float)(grid.Heights[k] + zero.Z);
            low[k] = (float)(result.Floor[k] + zero.Z);
            target[k] = result.Cells[k] == LeftoverCell.Leftover && result.Owner[k] == operation;
            if (!target[k] && previous?.Target[k] == true && heights[k] > previous.Low[k] + 1e-3f)
            {
                (target[k], low[k]) = (true, previous.Low[k]);
            }

            if (empty is not null)
            {
                empty[k] = grid.IsEmptyCell(k % grid.Columns, k / grid.Columns);
            }
        }

        var shape = new HeightMap(grid.OriginX + zero.X, grid.OriginY + zero.Y, grid.Columns, grid.Rows, grid.CellSize, grid.TopZ + zero.Z, grid.BottomZ + zero.Z);
        bool rough = source.Kind == JobOpKind.Rough3D;
        return new RestArea3D(shape, heights, empty, target, low, rough ? source.Surface3D!.WallStock : 0, rough ? source.Surface3D!.FloorStock : 0, source.Levels.BottomZ);
    }

    private static bool[] Grow(bool[] cells, int columns, int rows, int reach)
    {
        var grown = new bool[cells.Length];
        for (int k = 0; k < cells.Length; k++)
        {
            if (!cells[k])
            {
                continue;
            }

            int row = k / columns, column = k % columns;
            for (int r = Math.Max(0, row - reach); r <= Math.Min(rows - 1, row + reach); r++)
            {
                for (int c = Math.Max(0, column - reach); c <= Math.Min(columns - 1, column + reach); c++)
                {
                    grown[(r * columns) + c] = true;
                }
            }
        }

        return grown;
    }
}

/// <summary>CAM-RESTO3D-01: forma de uma fresa para o resto 3D.</summary>
public sealed record RestCutter(CutterShape Shape, double Diameter, double CornerRadius = 0)
{
    public double Radius => Diameter / 2;

    internal ToolProfile Profile => new(Shape switch { CutterShape.Flat => ToolTipShape.Flat, CutterShape.Ball => ToolTipShape.Ball, _ => ToolTipShape.BullNose }, Radius, CornerRadius);

    /// <summary>Forma pelo código do banco; null = tipo que não serve, sem Ø ou toroidal sem raio de canto.</summary>
    public static RestCutter? Of(string? type, double diameter, double cornerRadius) =>
        !(diameter > 0) || CamSurface3D.ShapeOf(JobOpKind.Rough3D, type) is not { } shape ? null
        : shape != CutterShape.BullNose ? new RestCutter(shape, diameter)
        : cornerRadius > 0 && cornerRadius < diameter / 2 ? new RestCutter(shape, diameter, cornerRadius) : null;
}

/// <summary>Previsão do resto com uma ou mais fresas: sobra (mm³), maior altura (mm) e o material que ficaria.</summary>
public sealed record RestForecast(double Volume, double Height)
{
    internal float[] Heights { get; init; } = [];
}

/// <summary>
/// CAM-RESTO3D-01: previsão por ferramenta e percurso do resto 3D. A altura vem do contato da fresa com a peça inteira
/// (<see cref="SurfaceCutters"/>). Em cada passe em Z, a máscara é onde a fresa tira mais que o resto mínimo da sobra; o percurso são voltas
/// paralelas à borda dela, com a borda achada entre os pontos da grade para a volta encostar na parede.
/// </summary>
public static class SurfaceRest
{
    /// <summary>Distância que a volta guarda da parede (mm), maior que o erro das retas.</summary>
    public const double WallGap = LoopGrid.WallGap;

    /// <summary>Voltas de novo no mesmo passe, para o que ficou entre elas.</summary>
    private const int Rounds = 3;

    private const int MaxNodes = 1_500_000;

    /// <summary>O menor resto possível com esta fresa: ela em toda posição que alcança a sobra, na altura em que encosta na peça.</summary>
    public static RestForecast Predict(TriangleMesh mesh, RestArea3D area, RestCutter cutter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(cutter);
        HeightMap map = area.Material();
        var field = new Field(mesh, area, cutter, map, 0, cancellationToken);
        if (field.Any)
        {
            bool[] mask = field.Mask(double.NegativeInfinity);
            List<List<Point2>> edges = field.Edges(mask, double.NegativeInfinity);
            for (int k = 0; k < mask.Length; k++)
            {
                if (mask[k])
                {
                    Point2 p = field.At(k);
                    map.CutProfile(p.X, p.Y, field.Profile, field.Height(k));
                }
            }

            foreach (Point2 p in edges.SelectMany(e => e))
            {
                map.CutProfile(p.X, p.Y, field.Profile, field.Height(p));
            }
        }

        return Forecast(area, map.Heights.ToArray());
    }

    /// <summary>A sobra como está, sem cortar nada.</summary>
    public static RestForecast Now(RestArea3D area)
    {
        ArgumentNullException.ThrowIfNull(area);
        return Forecast(area, area.Material().Heights.ToArray());
    }

    /// <summary>Previsão somada: em cada célula, o que a melhor das fresas deixa.</summary>
    public static RestForecast Together(RestArea3D area, IEnumerable<RestForecast> forecasts)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(forecasts);
        float[] heights = area.Material().Heights.ToArray();
        foreach (RestForecast f in forecasts)
        {
            for (int k = 0; k < heights.Length; k++)
            {
                heights[k] = Math.Min(heights[k], f.Heights[k]);
            }
        }

        return Forecast(area, heights);
    }

    private static RestForecast Forecast(RestArea3D area, float[] heights)
    {
        (double volume, double height) = area.Left(heights);
        return new RestForecast(volume, height) { Heights = heights };
    }

    /// <summary>A previsão limpa o canto: fica menos de 1 mm³ ou de 2% da sobra de hoje.</summary>
    public static bool Clears(RestForecast now, RestForecast after)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(after);
        return after.Volume < Math.Max(1, 0.02 * now.Volume);
    }

    /// <summary>Maior Ø de fresa de topo que limparia a sobra, de 0,5 em 0,5 mm até <paramref name="max"/>; null se nem a Ø1 limpa.</summary>
    public static double? LargestFlat(TriangleMesh mesh, RestArea3D area, double max, CancellationToken cancellationToken = default)
    {
        RestForecast now = Now(area);
        int low = 1, high = Math.Max(2, (int)Math.Floor(max * 2)) + 1; // em meios milímetros: low limpa (ou é 0,5), high não
        while (high - low > 1)
        {
            int mid = (low + high) / 2;
            if (Clears(now, Predict(mesh, area, new RestCutter(CutterShape.Flat, mid / 2.0), cancellationToken)))
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return low >= 2 ? low / 2.0 : null;
    }

    public const string Prefix = "Resto 3D: ";

    /// <summary>Percurso do resto. <paramref name="minRest"/>: resto mais fino que isto (mm) fica.</summary>
    public static OperationResult Run(TriangleMesh mesh, RestArea3D area, CamTool tool, CamLevels levels, RestCutter cutter, double stepOver, double minRest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(cutter);
        if ((tool.Validate() ?? levels.Validate()) is { } error)
        {
            return new OperationResult(null, error);
        }

        if (!(stepOver > 0 && stepOver <= tool.Diameter))
        {
            return new OperationResult(null, "O passo lateral precisa ser maior que zero e no máximo o diâmetro da ferramenta.");
        }

        if (!(minRest > 0))
        {
            return new OperationResult(null, Prefix + "digite o resto mínimo, maior que zero.");
        }

        if (area.IsEmpty)
        {
            return new OperationResult(null, Prefix + "nada a cortar: a operação de origem não tem sobra neste ponto do programa. Se não precisar mais dela, desligue ou apague esta operação.");
        }

        HeightMap map = area.Material();
        var field = new Field(mesh, area, cutter, map, minRest, cancellationToken);
        var path = new LoopPath(field, map, tool, levels, stepOver);
        int passes = 0;
        foreach (double level in field.Any ? levels.Depths() : [])
        {
            bool cut = false;
            for (int round = 0; round < Rounds; round++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                field.MinRest = round == 0 ? minRest : Math.Max(minRest, area.CellSize);
                bool[] mask = field.Mask(level);
                if (!mask.Contains(true) || !path.Cut(field.Loops(mask, level, stepOver), level))
                {
                    break;
                }

                cut = true;
            }

            passes += cut ? 1 : 0;
        }

        if (path.Moves.Count == 0)
        {
            return new OperationResult(null, Prefix + "esta fresa não alcança a sobra (nada a cortar acima do resto mínimo). Escolha uma menor.");
        }

        path.Finish();
        var warnings = new List<string>
        {
            $"{Prefix}corta só a sobra vista na simulação do bruto (célula {area.CellSize:0.0##} mm); a primeira volta de cada passe pode cortar com a largura toda da fresa.",
            $"{passes} níveis de corte, passo em Z até {levels.StepDown:0.##} mm.",
        };
        if (path.RampAngle > 0)
        {
            warnings.Add($"Entrada em rampa de até {path.RampAngle:0.#}° ao longo da volta.");
        }

        if (path.Plunges > 0)
        {
            warnings.Add($"Entrada a prumo em {path.Plunges} {(path.Plunges == 1 ? "ponto" : "pontos")}: a volta é curta demais para rampa. Confira se a fresa corta no centro.");
        }

        return new OperationResult(new CamOperation($"RESTO 3D D{tool.Diameter:0.##}", tool, path.Moves, null, warnings), null);
    }

    /// <summary>Grade das posições do centro da fresa que alcançam a sobra, com a altura de contato de cada uma.</summary>
    private sealed class Field : LoopGrid, ILoopField
    {
        private readonly RestArea3D _area;
        private readonly HeightMap _map;
        private readonly ITipCutter _cutter;
        private readonly double _radius, _tolerance;
        private readonly double[] _height; // NaN = não alcança a sobra

        public Field(TriangleMesh mesh, RestArea3D area, RestCutter cutter, HeightMap map, double minRest, CancellationToken cancel)
        {
            _area = area;
            _map = map;
            Cancel = cancel;
            _radius = cutter.Radius;
            MinRest = minRest;
            Profile = cutter.Profile;
            // como no desbaste: a sobra da parede engrossa a ferramenta inteira
            _cutter = SurfaceCutters.Create(mesh, cutter.Shape, cutter.Radius + area.Wall, cutter.Shape == CutterShape.BullNose ? cutter.CornerRadius + area.Wall : 0);
            _tolerance = area.CellSize + area.Floor;
            int c0 = int.MaxValue, c1 = -1, r0 = int.MaxValue, r1 = -1;
            for (int k = 0; k < area.Target.Length; k++)
            {
                if (area.Target[k])
                {
                    c0 = Math.Min(c0, k % map.Columns);
                    c1 = Math.Max(c1, k % map.Columns);
                    r0 = Math.Min(r0, k / map.Columns);
                    r1 = Math.Max(r1, k / map.Columns);
                }
            }

            _height = [];
            if (c1 < 0)
            {
                return;
            }

            double cell = map.CellSize, width = ((c1 - c0) * cell) + (2 * _radius), length = ((r1 - r0) * cell) + (2 * _radius);
            Step = Math.Max(Math.Min(cell, _radius / 8), Math.Sqrt(width * length / MaxNodes));
            // a grade passa uma linha da borda para toda volta fechar
            X0 = map.CellCenterX(c0) - _radius - (1.5 * Step);
            Y0 = map.CellCenterY(r0) - _radius - (1.5 * Step);
            Columns = (int)Math.Ceiling(width / Step) + 4;
            Rows = (int)Math.Ceiling(length / Step) + 4;
            _height = new double[Columns * Rows];
            Cores.Each(Rows, row =>
            {
                for (int column = 0; column < Columns; column++)
                {
                    int k = (row * Columns) + column;
                    Point2 p = At(k);
                    _height[k] = Reaches(p) ? Height(p) : double.NaN;
                }
            }, cancel);
            Any = _height.Any(h => !double.IsNaN(h));
        }

        public bool Any { get; }

        /// <summary>Resto mais fino que isto (mm) não entra na máscara.</summary>
        public double MinRest { get; set; }

        public ToolProfile Profile { get; }

        public double Height(int node) => _height[node];

        /// <summary>Altura da ponta em que a fresa encosta na peça (com o sobremetal da origem), nunca abaixo do fundo.</summary>
        public double Height(Point2 p) => _cutter.TipHeight(p.X, p.Y) is { } z ? Math.Max(z + _area.Floor, _area.BottomZ) : _area.BottomZ;

        private (int C0, int C1, int R0, int R1) Cells(Point2 p) => (
            Math.Max(0, (int)Math.Ceiling(((p.X - _radius - _map.OriginX) / _map.CellSize) - 0.5)),
            Math.Min(_map.Columns - 1, (int)Math.Floor(((p.X + _radius - _map.OriginX) / _map.CellSize) - 0.5)),
            Math.Max(0, (int)Math.Ceiling(((p.Y - _radius - _map.OriginY) / _map.CellSize) - 0.5)),
            Math.Min(_map.Rows - 1, (int)Math.Floor(((p.Y + _radius - _map.OriginY) / _map.CellSize) - 0.5)));

        private bool Reaches(Point2 p)
        {
            (int c0, int c1, int r0, int r1) = Cells(p);
            for (int row = r0; row <= r1; row++)
            {
                double dy = _map.CellCenterY(row) - p.Y;
                for (int column = c0; column <= c1; column++)
                {
                    double dx = _map.CellCenterX(column) - p.X;
                    if (_area.Target[(row * _map.Columns) + column] && (dx * dx) + (dy * dy) <= _radius * _radius)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Com a ponta em <paramref name="z"/>, a fresa tira mais que o resto mínimo da sobra e não pega material alto fora dela.</summary>
        public bool Gains(Point2 p, double z)
        {
            (int c0, int c1, int r0, int r1) = Cells(p);
            ReadOnlySpan<float> heights = _map.Heights;
            bool gains = false;
            double r2 = _radius * _radius;
            for (int row = r0; row <= r1; row++)
            {
                double dy = _map.CellCenterY(row) - p.Y;
                for (int column = c0; column <= c1; column++)
                {
                    double dx = _map.CellCenterX(column) - p.X, d2 = (dx * dx) + (dy * dy);
                    int k = (row * _map.Columns) + column;
                    double over = heights[k] - z;
                    if (d2 > r2 || over <= MinRest || (gains && _area.Near[k]) || _map.IsEmptyCell(column, row))
                    {
                        continue;
                    }

                    over -= Profile.IsFlat ? 0 : Profile.HeightAt(Math.Sqrt(d2));
                    if (!_area.Near[k])
                    {
                        if (over > _tolerance)
                        {
                            return false;
                        }
                    }
                    else if (_area.Target[k] && over > MinRest + 1e-4)
                    {
                        gains = true;
                    }
                }
            }

            return gains;
        }

        /// <summary>Com a ponta em <paramref name="z"/>, a fresa não pega material alto fora da área da sobra.</summary>
        public bool Clear(Point2 p, double z)
        {
            (int c0, int c1, int r0, int r1) = Cells(p);
            for (int row = r0; row <= r1; row++)
            {
                double dy = _map.CellCenterY(row) - p.Y;
                for (int column = c0; column <= c1; column++)
                {
                    double dx = _map.CellCenterX(column) - p.X, d2 = (dx * dx) + (dy * dy);
                    int k = (row * _map.Columns) + column;
                    if (d2 <= _radius * _radius && !_area.Near[k] && !_map.IsEmptyCell(column, row)
                        && _map.Heights[k] - z - Profile.HeightAt(Math.Sqrt(d2)) > _tolerance)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool[] Mask(double level)
        {
            var mask = new bool[_height.Length];
            Cores.Each(Rows, row =>
            {
                for (int column = 0; column < Columns; column++)
                {
                    int k = (row * Columns) + column;
                    mask[k] = !double.IsNaN(_height[k]) && Gains(At(k), Math.Max(_height[k], level));
                }
            }, Cancel);
            return mask;
        }

        private bool Inside(Point2 p, double level) => Gains(p, Math.Max(Height(p), level));

        /// <summary>Bordas da máscara, fechadas, com ela à esquerda. O ponto entre dois nós é achado por bissecção, do lado de dentro.</summary>
        public List<List<Point2>> Edges(bool[] mask, double level) => Trace(k => mask[k], (a, b) =>
        {
            Point2 inside = At(a), outside = At(b);
            for (int i = 0; i < 9; i++)
            {
                var mid = new Point2((inside.X + outside.X) / 2, (inside.Y + outside.Y) / 2);
                if (Inside(mid, level))
                {
                    inside = mid;
                }
                else
                {
                    outside = mid;
                }
            }

            return inside;
        });

        /// <summary>Voltas da máscara: a borda e as paralelas a ela, de dentro para a borda.</summary>
        public List<List<Point2>> Loops(bool[] mask, double level, double stepOver)
        {
            List<List<Point2>> edges = Edges(mask, level);
            double[] distance = Distance(edges.SelectMany(Pieces));
            double deepest = 0;
            for (int k = 0; k < mask.Length; k++)
            {
                deepest = mask[k] ? Math.Max(deepest, distance[k]) : deepest;
            }

            var loops = new List<List<Point2>>();
            for (int n = (int)Math.Floor(deepest / stepOver); n >= 1; n--)
            {
                double d = n * stepOver;
                loops.AddRange(Trace(k => mask[k] && distance[k] > d, (a, b) =>
                {
                    double da = distance[a], db = mask[b] ? distance[b] : -distance[b];
                    double t = Math.Clamp((da - d) / Math.Max(1e-9, da - db), 0, 1);
                    Point2 p = At(a), q = At(b);
                    return new Point2(p.X + ((q.X - p.X) * t), p.Y + ((q.Y - p.Y) * t));
                }));
            }

            loops.AddRange(edges.Select(Inward));
            return loops;
        }

    }
}
