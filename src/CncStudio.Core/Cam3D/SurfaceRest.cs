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
    public const double WallGap = 0.01;

    /// <summary>Erro das retas em XY e em Z (mm).</summary>
    private const double ChordError = 0.005;

    /// <summary>Quanto o percurso sobe onde segue a superfície (mm), para a reta com erro não entrar na peça.</summary>
    private const double Lift = 3 * ChordError;

    /// <summary>Menor trecho (mm) ao dividir uma reta; abaixo dele é degrau, e o percurso vai a prumo.</summary>
    private const double MinSplit = 0.03;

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
        var path = new PathBuilder(field, map, tool, levels, stepOver);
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
    private sealed class Field
    {
        private readonly RestArea3D _area;
        private readonly HeightMap _map;
        private readonly ITipCutter _cutter;
        private readonly double _x0, _y0, _step, _radius, _tolerance;
        private readonly int _columns, _rows;
        private readonly double[] _height; // NaN = não alcança a sobra
        private readonly CancellationToken _cancel;

        public Field(TriangleMesh mesh, RestArea3D area, RestCutter cutter, HeightMap map, double minRest, CancellationToken cancel)
        {
            _area = area;
            _map = map;
            _cancel = cancel;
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
            _step = Math.Max(Math.Min(cell, _radius / 8), Math.Sqrt(width * length / MaxNodes));
            // a grade passa uma linha da borda para toda volta fechar
            _x0 = map.CellCenterX(c0) - _radius - (1.5 * _step);
            _y0 = map.CellCenterY(r0) - _radius - (1.5 * _step);
            _columns = (int)Math.Ceiling(width / _step) + 4;
            _rows = (int)Math.Ceiling(length / _step) + 4;
            _height = new double[_columns * _rows];
            Each(_rows, cancel, row =>
            {
                for (int column = 0; column < _columns; column++)
                {
                    int k = (row * _columns) + column;
                    Point2 p = At(k);
                    _height[k] = Reaches(p) ? Height(p) : double.NaN;
                }
            });
            Any = _height.Any(h => !double.IsNaN(h));
        }

        public bool Any { get; }

        /// <summary>Resto mais fino que isto (mm) não entra na máscara.</summary>
        public double MinRest { get; set; }

        public ToolProfile Profile { get; }

        public double Step => _step;

        public Point2 At(int node) => new(_x0 + (node % _columns * _step), _y0 + (node / _columns * _step));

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
            Each(_rows, _cancel, row =>
            {
                for (int column = 0; column < _columns; column++)
                {
                    int k = (row * _columns) + column;
                    mask[k] = !double.IsNaN(_height[k]) && Gains(At(k), Math.Max(_height[k], level));
                }
            });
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
            double[] distance = Distance(mask, edges);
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

        /// <summary>A borda afastada <see cref="WallGap"/> para dentro da máscara, para a reta com erro não entrar na parede.</summary>
        private static List<Point2> Inward(List<Point2> loop)
        {
            var moved = new List<Point2>(loop.Count);
            for (int i = 0; i < loop.Count; i++)
            {
                Point2 a = loop[(i + loop.Count - 1) % loop.Count], b = loop[(i + 1) % loop.Count];
                double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt((dx * dx) + (dy * dy));
                moved.Add(length < 1e-9 ? loop[i] : new Point2(loop[i].X - (dy / length * WallGap), loop[i].Y + (dx / length * WallGap)));
            }

            return moved;
        }

        /// <summary>Distância de cada nó à borda: o trecho mais perto passa de vizinho em vizinho, em varreduras de ida e volta.</summary>
        private double[] Distance(bool[] mask, List<List<Point2>> edges)
        {
            var distance = new double[mask.Length];
            Array.Fill(distance, double.PositiveInfinity);
            var nearest = new int[mask.Length];
            Array.Fill(nearest, -1);
            var pieces = new List<(Point2 A, Point2 B)>();
            foreach (List<Point2> e in edges)
            {
                for (int i = 0; i < e.Count; i++)
                {
                    pieces.Add((e[i], e[(i + 1) % e.Count]));
                    int column = (int)Math.Floor((e[i].X - _x0) / _step), row = (int)Math.Floor((e[i].Y - _y0) / _step);
                    for (int r = row; r <= row + 1; r++)
                    {
                        for (int c = column; c <= column + 1; c++)
                        {
                            Try(c, r, pieces.Count - 1);
                        }
                    }
                }
            }

            for (int sweep = 0; sweep < 2; sweep++)
            {
                for (int r = 0; r < _rows; r++)
                {
                    for (int c = 0; c < _columns; c++)
                    {
                        From(c, r, c - 1, r);
                        From(c, r, c - 1, r - 1);
                        From(c, r, c, r - 1);
                        From(c, r, c + 1, r - 1);
                    }

                    for (int c = _columns - 2; c >= 0; c--)
                    {
                        From(c, r, c + 1, r);
                    }
                }

                for (int r = _rows - 1; r >= 0; r--)
                {
                    for (int c = _columns - 1; c >= 0; c--)
                    {
                        From(c, r, c + 1, r);
                        From(c, r, c + 1, r + 1);
                        From(c, r, c, r + 1);
                        From(c, r, c - 1, r + 1);
                    }

                    for (int c = 1; c < _columns; c++)
                    {
                        From(c, r, c - 1, r);
                    }
                }
            }

            return distance;

            void From(int c, int r, int c2, int r2)
            {
                if (c2 >= 0 && r2 >= 0 && c2 < _columns && r2 < _rows && nearest[(r2 * _columns) + c2] is >= 0 and int piece)
                {
                    Try(c, r, piece);
                }
            }

            void Try(int c, int r, int piece)
            {
                if (c < 0 || r < 0 || c >= _columns || r >= _rows)
                {
                    return;
                }

                int k = (r * _columns) + c;
                (Point2 a, Point2 b) = pieces[piece];
                double d = ToSegment(At(k), a, b);
                if (d < distance[k])
                {
                    distance[k] = d;
                    nearest[k] = piece;
                }
            }
        }

        private static double ToSegment(Point2 p, Point2 a, Point2 b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = (dx * dx) + (dy * dy);
            double t = l2 < 1e-18 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2, 0, 1);
            double ex = p.X - a.X - (t * dx), ey = p.Y - a.Y - (t * dy);
            return Math.Sqrt((ex * ex) + (ey * ey));
        }

        /// <summary>
        /// Contornos fechados entre nós de dentro e de fora (quadrados marchantes), com o lado de dentro à esquerda. <paramref name="cross"/>
        /// dá o ponto entre um nó de dentro e o vizinho de fora. Nós de dentro só na diagonal não se ligam.
        /// </summary>
        private List<List<Point2>> Trace(Func<int, bool> inside, Func<int, int, Point2> cross)
        {
            // cada aresta da grade cortada: 2·nó = para a direita, 2·nó + 1 = para cima
            var next = new Dictionary<int, int>();
            for (int r = 0; r < _rows - 1; r++)
            {
                for (int c = 0; c < _columns - 1; c++)
                {
                    int k = (r * _columns) + c;
                    bool a = inside(k), b = inside(k + 1), d = inside(k + _columns), e = inside(k + _columns + 1);
                    int bottom = 2 * k, left = bottom + 1, right = (2 * (k + 1)) + 1, top = 2 * (k + _columns);
                    switch ((a ? 1 : 0) | (b ? 2 : 0) | (e ? 4 : 0) | (d ? 8 : 0))
                    {
                        case 1: next[bottom] = left; break;
                        case 2: next[right] = bottom; break;
                        case 3: next[right] = left; break;
                        case 4: next[top] = right; break;
                        case 5: next[bottom] = left; next[top] = right; break;
                        case 6: next[top] = bottom; break;
                        case 7: next[top] = left; break;
                        case 8: next[left] = top; break;
                        case 9: next[bottom] = top; break;
                        case 10: next[right] = bottom; next[left] = top; break;
                        case 11: next[right] = top; break;
                        case 12: next[left] = right; break;
                        case 13: next[bottom] = right; break;
                        case 14: next[left] = bottom; break;
                    }
                }
            }

            int[] edges = [.. next.Keys];
            var points = new Point2[edges.Length];
            Each(edges.Length, _cancel, i =>
            {
                int a = edges[i] / 2, b = edges[i] % 2 == 0 ? a + 1 : a + _columns;
                points[i] = inside(a) ? cross(a, b) : cross(b, a);
            });
            var at = new Dictionary<int, Point2>(edges.Length);
            for (int i = 0; i < edges.Length; i++)
            {
                at[edges[i]] = points[i];
            }

            var loops = new List<List<Point2>>();
            foreach (int first in edges)
            {
                if (!next.ContainsKey(first))
                {
                    continue;
                }

                var loop = new List<Point2>();
                int edge = first;
                while (next.Remove(edge, out int following))
                {
                    if (loop.Count == 0 || Apart(loop[^1], at[edge]) > 1e-6)
                    {
                        loop.Add(at[edge]);
                    }

                    edge = following;
                }

                if (loop.Count > 1 && Apart(loop[0], loop[^1]) <= 1e-6)
                {
                    loop.RemoveAt(loop.Count - 1);
                }

                if (loop.Count >= 3)
                {
                    loops.Add(loop);
                }
            }

            return loops;
        }
    }

    /// <summary>Em paralelo; na web (um fio só), em ordem. O resultado é o mesmo.</summary>
    private static void Each(int count, CancellationToken cancel, Action<int> body)
    {
        if (!OperatingSystem.IsBrowser())
        {
            Parallel.For(0, count, new ParallelOptions { CancellationToken = cancel }, body);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            body(i);
        }
    }

    private static double Apart(Point2 a, Point2 b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    /// <summary>Transforma as voltas em movimentos e tira o material delas, para o passe seguinte ver o que ficou.</summary>
    private sealed class PathBuilder(Field field, HeightMap map, CamTool tool, CamLevels levels, double stepOver)
    {
        /// <summary>Distância entre os pontos em que a altura é conferida, antes de dividir (mm).</summary>
        private const double Sample = 0.5;

        public List<ToolMove> Moves { get; } = [];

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

            if (start > 0)
            {
                List<Point3> turned = [.. path.Skip(start), .. path.Skip(1).Take(start)];
                path.Clear();
                path.AddRange(turned);
            }

            Point3 first = path[0];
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
            double drop = lowest > map.CellSize / 4 ? Math.Min(lowest + (map.CellSize / 2), levels.ClearanceZ - first.Z) : 0;
            double length = path.Zip(path.Skip(1)).Sum(p => p.First.DistanceTo(p.Second));
            if (drop > 0 && length < tool.Diameter)
            {
                Plunges++;
                drop = 0;
            }

            Moves.Add(new ToolMove(MoveKind.Feed, first.X, first.Y, first.Z + drop, Feed: tool.FeedZ));
            if (drop <= 0)
            {
                return;
            }

            RampAngle = Math.Max(RampAngle, Math.Atan(drop / length) * 180 / Math.PI);
            var ramp = new List<Point3>();
            double walked = 0;
            for (int i = 0; i < path.Count; i++)
            {
                walked += i == 0 ? 0 : path[i - 1].DistanceTo(path[i]);
                ramp.Add(new Point3(path[i].X, path[i].Y, path[i].Z + (drop * Math.Max(0, 1 - (walked / length)))));
            }

            Feed(ramp);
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

                // na descida, a velocidade em Z não passa do avanço em Z da ferramenta
                double feed = down > 1e-9 ? Math.Max(1, Math.Min(tool.FeedXY, Math.Floor(tool.FeedZ * length / down))) : tool.FeedXY;
                Moves.Add(new ToolMove(MoveKind.Feed, p.X, p.Y, p.Z, Feed: feed));
                int n = Math.Max(1, (int)Math.Ceiling(length / (map.CellSize / 2)));
                for (int i = 1; i <= n; i++)
                {
                    Point3 q = Point3.Lerp(from, p, (double)i / n);
                    map.CutProfile(q.X, q.Y, field.Profile, q.Z);
                }
            }
        }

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
                        for (double aside = WallGap; aside <= length / 2; aside += WallGap)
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
    }
}
