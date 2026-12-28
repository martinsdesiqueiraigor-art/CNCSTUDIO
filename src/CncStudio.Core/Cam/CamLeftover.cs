using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>O que a vista "Ver sobra" pinta em cada célula (CAM-SOBRA-01).</summary>
public enum LeftoverCell : byte
{
    /// <summary>Nada a mostrar: peça pronta, dentro da medida da simulação, ou região que nenhuma operação usina.</summary>
    None = 0,

    /// <summary>Sobremetal digitado na operação que usina ali.</summary>
    Programmed = 1,

    /// <summary>Material que a operação deveria ter tirado e ficou.</summary>
    Leftover = 2,

    /// <summary>Corte além da peça.</summary>
    Gouge = 3,
}

/// <summary>Sobra de uma operação, no referencial do programa: volume (mm³), maior altura (mm) e a caixa.</summary>
public sealed record LeftoverRegion(int Operation, double Volume, double Height, double MinX, double MinY, double MaxX, double MaxY, double MinZ, double MaxZ);

/// <summary>Sobra depois de uma operação. Verificação, nunca garantia.</summary>
public sealed class CamLeftoverResult
{
    internal CamLeftoverResult(HeightMap grid, LeftoverCell[] cells, float[] floor, int[] owner, IReadOnlyList<LeftoverRegion> operations, IReadOnlyList<int> clean, double outside, CamStockCompareResult compared)
    {
        Columns = grid.Columns;
        Rows = grid.Rows;
        CellSize = grid.CellSize;
        OriginX = grid.OriginX;
        OriginY = grid.OriginY;
        Heights = grid.Heights.ToArray();
        Cells = cells;
        Floor = floor;
        Owner = owner;
        Operations = operations;
        OutsideVolume = outside;
        Clean = clean;
        Compared = compared;
    }

    public int Columns { get; }

    public int Rows { get; }

    /// <summary>Tamanho da célula (mm): sobra mais fina que isto não aparece.</summary>
    public double CellSize { get; }

    public double OriginX { get; }

    public double OriginY { get; }

    /// <summary>Topo do material em cada célula, linha por linha.</summary>
    public IReadOnlyList<float> Heights { get; }

    /// <summary>Até onde o material deveria ter saído em cada célula (só vale onde <see cref="Cells"/> não é None).</summary>
    public IReadOnlyList<float> Floor { get; }

    public IReadOnlyList<LeftoverCell> Cells { get; }

    /// <summary>Operação dona de cada célula; −1 = nenhuma.</summary>
    internal int[] Owner { get; }

    /// <summary>Uma entrada por operação com sobra, na ordem do trabalho.</summary>
    public IReadOnlyList<LeftoverRegion> Operations { get; }

    public double Volume => Operations.Sum(o => o.Volume);

    public double Height => Operations.Select(o => o.Height).DefaultIfEmpty(0).Max();

    /// <summary>Material acima da peça que nenhuma operação usina, ou abaixo do fundo digitado (mm³): só informação.</summary>
    public double OutsideVolume { get; }

    /// <summary>Operações conferidas e sem sobra medida (as que são donas de alguma célula).</summary>
    public IReadOnlyList<int> Clean { get; }

    /// <summary>A comparação peça × bruto do mesmo passo.</summary>
    public CamStockCompareResult Compared { get; }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: o que cada desbaste 3D não alcançou, medido logo depois dele (outra operação pode ter tirado).</summary>
    public IReadOnlyList<LeftoverRegion> Unreached { get; init; } = [];

    public double GougeVolume => Compared.GougeVolume;
}

/// <summary>
/// CAM-SOBRA-01: material que uma operação deveria ter tirado e ficou. Conta o que está acima da peça, dentro da área da operação
/// e acima do fundo digitado nela. Área: o contorno do bolsão, do faceamento ou do limite do 3D (sem limite, a peça toda; com faces escolhidas, só elas) e, em todas,
/// onde a ferramenta cortou. Furação não conta (o cone da broca é normal) e face girada também não (a comparação é vista de cima).
/// A tolerância é a do <see cref="CamStockCompare"/>: uma célula em altura e de lado. Não é thread-safe, como o <see cref="CamStockTimeline"/>.
/// </summary>
public sealed partial class CamLeftover
{
    private const float CutTolerance = 1e-3f;

    private readonly CamStockTimeline _timeline;
    private readonly CamStockCompare _compare;
    private readonly CamJob _job;
    private readonly bool[]?[] _areas;

    private CamLeftover(CamStockTimeline timeline, CamStockCompare compare, CamJob job, bool[]?[] areas)
    {
        _timeline = timeline;
        _compare = compare;
        _job = job;
        _areas = areas;
    }

    /// <summary>Prepara a área de cada operação. O <paramref name="job"/> é o mesmo que gerou o bruto e a comparação.</summary>
    public static CamLeftover Create(CamStockTimeline timeline, CamJob job, CamStockCompare compare)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(compare);
        var areas = new bool[]?[job.Operations.Count];
        var made = new CamLeftover(timeline, compare, job, areas);
        timeline.ShowAfter(-1);
        float[] before = timeline.TopView()!.Heights.ToArray();
        for (int i = 0; i < areas.Length && i < timeline.States.Count; i++)
        {
            if (timeline.States[i].Status != CamStockStatus.Ready || !timeline.ShowAfter(i))
            {
                continue;
            }

            HeightMap grid = timeline.TopView()!;
            float[] now = grid.Heights.ToArray();
            CamOperationSpec s = job.Operations[i];
            // CAM-RESTO3D-01: o resto 3D corta a sobra de outra operação, e ela continua a dona da área
            if (s.Face is null && s.Surface3D is not { Rest: not null })
            {
                bool[] area = s.Kind == JobOpKind.Drilling ? new bool[now.Length] : Area(grid, job, s, compare.Part);
                for (int k = 0; k < now.Length; k++)
                {
                    area[k] |= before[k] - now[k] > CutTolerance;
                }

                areas[i] = area;
                if (Unreached(grid, now, area, compare.Part, i, s) is { } far)
                {
                    made._unreached.Add(far);
                }
            }

            before = now;
        }

        return made;
    }

    /// <summary>Sobra no fim do programa: depois da última operação com bruto calculado. Null se nenhuma tem.</summary>
    public CamLeftoverResult? End()
    {
        for (int i = _timeline.States.Count - 1; i >= 0; i--)
        {
            if (_timeline.States[i].Status == CamStockStatus.Ready)
            {
                return After(i);
            }
        }

        return null;
    }

    /// <summary>Sobra depois da operação <paramref name="index"/>, contando só as operações até ela. Null sem estado do bruto.</summary>
    public CamLeftoverResult? After(int index)
    {
        if (index < 0 || _compare.After(index) is not { } compared || _timeline.TopView() is not { } map)
        {
            return null;
        }

        int columns = map.Columns, rows = map.Rows, count = columns * rows;
        ReadOnlySpan<float> heights = map.Heights;
        float[] part = _compare.Part;
        float bottomZ = (float)map.BottomZ;
        double tolerance = compared.Tolerance, cellArea = map.CellSize * map.CellSize;

        // operação dona de cada célula: a última entre as que descem mais fundo ali; furo só tira a célula da conta
        var owner = new int[count];
        Array.Fill(owner, -1);
        var drilled = new bool[count];
        // sobremetal que vale na célula: o menor entre as operações que descem até ali (um desbaste não repõe o que outra já acabou)
        var stock = new (double Wall, double Floor)[count];
        for (int i = 0; i <= index && i < _areas.Length; i++)
        {
            if (_areas[i] is not { } area)
            {
                continue;
            }

            bool drill = _job.Operations[i].Kind == JobOpKind.Drilling;
            double bottom = _job.Operations[i].Levels.BottomZ;
            (double Wall, double Floor) left = ProgrammedStock(_job.Operations[i]);
            for (int k = 0; k < count; k++)
            {
                if (!area[k])
                {
                    continue;
                }

                if (drill)
                {
                    drilled[k] = true;
                }
                else if (owner[k] < 0 || bottom <= _job.Operations[owner[k]].Levels.BottomZ + 1e-6)
                {
                    bool deeper = owner[k] < 0 || bottom < _job.Operations[owner[k]].Levels.BottomZ - 1e-6;
                    stock[k] = deeper ? left : (Math.Min(stock[k].Wall, left.Wall), Math.Min(stock[k].Floor, left.Floor));
                    owner[k] = i;
                }
            }
        }

        var cells = new LeftoverCell[count];
        var floor = new float[count];
        var found = new Sum?[_job.Operations.Count];
        double outside = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int k = (row * columns) + column;
                CompareCell cell = compared.CellAt(column, row);
                if (cell == CompareCell.Gouge)
                {
                    cells[k] = LeftoverCell.Gouge;
                    floor[k] = heights[k];
                    continue;
                }

                if (cell == CompareCell.None)
                {
                    continue;
                }

                float target = float.IsNaN(part[k]) ? bottomZ : Math.Max(bottomZ, part[k]);
                double over = Math.Max(bottomZ, heights[k]) - target;
                if (owner[k] < 0)
                {
                    outside += cell == CompareCell.Excess && !drilled[k] ? over : 0;
                    continue;
                }

                CamOperationSpec op = _job.Operations[owner[k]];
                (double wall, double under) = stock[k];
                float low = floor[k] = Math.Max(target, (float)op.Levels.BottomZ);
                double left = heights[k] - low;
                // com sobremetal na parede, a peça vale engordada dele (a tolerância de uma célula de lado já vem da comparação)
                double allowed = wall > 0 ? Math.Max(low, Highest(part, columns, rows, column, row, (int)Math.Ceiling(wall / map.CellSize))) + under : low + under;
                if (cell == CompareCell.Excess && left > tolerance && heights[k] - allowed > tolerance)
                {
                    cells[k] = LeftoverCell.Leftover;
                    (found[owner[k]] ??= new Sum()).Add(column, row, left, low);
                    outside += over - left;
                }
                else if ((wall > 0 || under > 0) && left > Math.Min(wall > 0 ? wall : under, under > 0 ? under : wall) / 2)
                {
                    cells[k] = LeftoverCell.Programmed;
                }
                else if (cell == CompareCell.Excess && !drilled[k])
                {
                    outside += over;
                }
            }
        }

        var operations = new List<LeftoverRegion>();
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] is { } f)
            {
                operations.Add(Region(map, i, f));
            }
        }

        int[] clean = [.. owner.Where(o => o >= 0 && found[o] is null).Distinct().Order()];
        return new CamLeftoverResult(map, cells, floor, owner, operations, clean, outside * cellArea, compared) { Unreached = [.. _unreached.Where(u => u.Operation <= index)] };
    }

    /// <summary>Sobremetal que a operação deixa de propósito (parede e fundo). O bolsão comum tira o da parede no último passe.</summary>
    private static (double Wall, double Floor) ProgrammedStock(CamOperationSpec s) => s.Kind switch
    {
        JobOpKind.Rough3D when s.Surface3D is { } r => (r.WallStock, r.FloorStock),
        JobOpKind.Contour when s.ContourParams is { } c => (Math.Max(0, c.Allowance), 0),
        JobOpKind.Pocket when s.PocketParams is { Strategy: PocketStrategy.Adaptive } p => (p.FinishAllowance, p.FloorAllowance),
        _ => (0, 0),
    };

    private static double Highest(float[] part, int columns, int rows, int column, int row, int reach)
    {
        double top = double.MinValue;
        for (int r = Math.Max(0, row - reach); r <= Math.Min(rows - 1, row + reach); r++)
        {
            for (int c = Math.Max(0, column - reach); c <= Math.Min(columns - 1, column + reach); c++)
            {
                float z = part[(r * columns) + c];
                top = float.IsNaN(z) ? top : Math.Max(top, z);
            }
        }

        return top;
    }

    /// <summary>Área pedida pela operação; vazia quando só vale onde ela cortar (contorno, chanfro, texto).</summary>
    private static bool[] Area(HeightMap grid, CamJob job, CamOperationSpec s, float[] part)
    {
        var area = new bool[part.Length];
        if (s.Kind is not (JobOpKind.Pocket or JobOpKind.Facing or JobOpKind.Rough3D or JobOpKind.Finish3D))
        {
            return area;
        }

        if (CamSurface3D.FacesOnly(s))
        {
            FillFaces(grid, job, s, area); // CAM-FACE3D-01
            return area;
        }

        if (s.ContourIndex < 0 || s.ContourIndex >= job.Contours.Count)
        {
            // 3D sem limite: a peça toda
            if (s.Kind is JobOpKind.Rough3D or JobOpKind.Finish3D)
            {
                for (int k = 0; k < part.Length; k++)
                {
                    area[k] = !float.IsNaN(part[k]);
                }
            }

            return area;
        }

        Point3 zero = CamJobZero.Position(job) ?? default;
        Contour outer = job.Contours[s.ContourIndex];
        Fill(grid, outer, zero, area, true);
        if (s.Kind == JobOpKind.Pocket)
        {
            IEnumerable<Contour> islands = s.Geometry is { Owned.Count: > 1 } geometry
                ? geometry.Owned.Skip(1).Where(i => i >= 0 && i < job.Contours.Count).Select(i => job.Contours[i])
                : s.Islands ? CamOperations.FindIslands(outer, job.Contours) : [];
            foreach (Contour island in islands)
            {
                Fill(grid, island, zero, area, false);
            }
        }

        return area;
    }

    /// <summary>Marca as células com o centro debaixo das faces escolhidas (vistas de cima).</summary>
    private static void FillFaces(HeightMap grid, CamJob job, CamOperationSpec s, bool[] area)
    {
        if (job.PartMesh is not { } mesh || CamSurface3D.ChosenTriangles(mesh, s.Geometry!).Faces is not { } faces)
        {
            return;
        }

        Point3 zero = CamJobZero.Position(job) ?? default;
        for (int t = 0; t < faces.Length; t++)
        {
            if (!faces[t])
            {
                continue;
            }

            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            double Side(Point3 p, Point3 q, double x, double y) => ((q.X - p.X) * (y - p.Y)) - ((q.Y - p.Y) * (x - p.X));
            double turn = Side(a, b, c.X, c.Y);
            if (Math.Abs(turn) < 1e-12)
            {
                continue; // em pé: não aparece de cima
            }

            int Column(double x) => (int)(((x - zero.X - grid.OriginX) / grid.CellSize) - 0.5);
            int Line(double y) => (int)(((y - zero.Y - grid.OriginY) / grid.CellSize) - 0.5);
            for (int row = Math.Max(0, Line(Math.Min(a.Y, Math.Min(b.Y, c.Y)))); row <= Math.Min(grid.Rows - 1, Line(Math.Max(a.Y, Math.Max(b.Y, c.Y))) + 1); row++)
            {
                for (int column = Math.Max(0, Column(Math.Min(a.X, Math.Min(b.X, c.X)))); column <= Math.Min(grid.Columns - 1, Column(Math.Max(a.X, Math.Max(b.X, c.X))) + 1); column++)
                {
                    double x = grid.CellCenterX(column) + zero.X, y = grid.CellCenterY(row) + zero.Y;
                    area[(row * grid.Columns) + column] |= Side(a, b, x, y) * turn >= 0 && Side(b, c, x, y) * turn >= 0 && Side(c, a, x, y) * turn >= 0;
                }
            }
        }
    }

    /// <summary>Marca as células com o centro dentro do contorno, linha por linha.</summary>
    private static void Fill(HeightMap grid, Contour contour, Point3 zero, bool[] area, bool value)
    {
        IReadOnlyList<Point2> points = contour.Sample(0.05);
        var cuts = new List<double>();
        for (int row = 0; row < grid.Rows; row++)
        {
            double y = grid.CellCenterY(row) + zero.Y;
            cuts.Clear();
            for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            {
                Point2 a = points[i], b = points[j];
                if ((a.Y > y) != (b.Y > y))
                {
                    cuts.Add(((b.X - a.X) * (y - a.Y) / (b.Y - a.Y)) + a.X - zero.X);
                }
            }

            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i += 2)
            {
                int first = Math.Max(0, (int)Math.Ceiling(((cuts[i] - grid.OriginX) / grid.CellSize) - 0.5));
                int last = Math.Min(grid.Columns - 1, (int)Math.Floor(((cuts[i + 1] - grid.OriginX) / grid.CellSize) - 0.5));
                for (int column = first; column <= last; column++)
                {
                    area[(row * grid.Columns) + column] = value;
                }
            }
        }
    }

    private sealed class Sum
    {
        public double Total { get; private set; }

        public double Height { get; private set; }

        public int MinColumn { get; private set; } = int.MaxValue;

        public int MinRow { get; private set; } = int.MaxValue;

        public int MaxColumn { get; private set; } = -1;

        public int MaxRow { get; private set; } = -1;

        public double MinZ { get; private set; } = double.MaxValue;

        public double MaxZ { get; private set; } = double.MinValue;

        public void Add(int column, int row, double height, double low)
        {
            MinZ = Math.Min(MinZ, low);
            MaxZ = Math.Max(MaxZ, low + height);
            Total += height;
            Height = Math.Max(Height, height);
            MinColumn = Math.Min(MinColumn, column);
            MaxColumn = Math.Max(MaxColumn, column);
            MinRow = Math.Min(MinRow, row);
            MaxRow = Math.Max(MaxRow, row);
        }
    }
}
