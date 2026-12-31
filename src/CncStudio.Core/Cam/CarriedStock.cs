using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-FIXACOES-02: a forma de verdade do que sobrou da fixação anterior (bolsões e furos), já na posição da peça nesta fixação. É o mesmo
/// bloco do começo ao fim: um ponto tem material se tinha antes e se nenhuma fixação tirou. As contas da fixação seguinte continuam na grade
/// de alturas, com o que uma ferramenta vinda de cima encontra; o que ficou de lado aparece no 3D em cubinhos. Não vai para o arquivo.
/// </summary>
public sealed class CarriedStock
{
    private readonly Func<Point3, bool> _has;

    private CarriedStock(Func<Point3, bool> has, string key, IReadOnlyList<LeftoverWall> walls)
    {
        _has = has;
        Walls = walls;
        Key = key;
    }

    /// <summary>Muda quando a forma muda.</summary>
    public string Key { get; }

    /// <summary>As paredes que os contornos já deixaram, na posição desta fixação.</summary>
    internal IReadOnlyList<LeftoverWall> Walls { get; }

    /// <summary>Tem material neste ponto (coordenadas do trabalho desta fixação)?</summary>
    public bool Has(double x, double y, double z) => _has(new Point3(x, y, z));

    /// <summary>
    /// A sobra de <paramref name="job"/> na posição de <paramref name="next"/>. Null = é um bloco simples (só as medidas bastam) ou não foi
    /// calculada. <paramref name="low"/> e <paramref name="high"/>: medidas da sobra, nas coordenadas de <paramref name="job"/>.
    /// </summary>
    internal static CarriedStock? From(CamJob job, CamStockTimeline? timeline, Point3 low, Point3 high, IReadOnlyList<ModelTurn> turns, CamJob next)
    {
        if (CamJobStock.Check(job).Solid is not { } stock || job.PartStep?.Summary is not { } before || next.PartStep?.Summary is not { } after)
        {
            return null;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{job.Carried?.Key}|{stock}|{low}|{high}|{string.Join(',', turns)}|{before}|{after}"));
        IReadOnlyList<LeftoverWall> walls = LeftoverWall.Of(job);
        hash.AppendData(Encoding.UTF8.GetBytes(string.Join('|', walls)));
        Func<Point3, bool>? cut = null;
        double cell = 0;
        bool simple = job.Carried is null && stock.Kind == StockSolidKind.Box;
        if (job.Operations.Any(o => o.Enabled))
        {
            Point3 zero = CamJobZero.Position(job) ?? default;
            lock (timeline!)
            {
                timeline.ShowAfter(timeline.States.Count - 1);
                if (timeline.Map is { } map)
                {
                    float[] heights = map.Heights.ToArray();
                    hash.AppendData(MemoryMarshal.AsBytes<float>(heights));
                    cell = map.CellSize;
                    simple &= Flat(map, heights, low, high, zero);
                    (double ox, double oy, int columns, int rows, double bottom) = (map.OriginX + zero.X, map.OriginY + zero.Y, map.Columns, map.Rows, map.BottomZ);
                    double zeroZ = zero.Z;
                    cut = p =>
                    {
                        int c = (int)Math.Floor((p.X - ox) / map.CellSize), r = (int)Math.Floor((p.Y - oy) / map.CellSize);
                        return (uint)c < (uint)columns && (uint)r < (uint)rows && heights[(r * columns) + c] is var h && h > bottom + 1e-3 && p.Z - zeroZ <= h + 1e-4;
                    };
                }
                else
                {
                    VoxelStock voxels = timeline.Voxels!;
                    ulong[] bits = voxels.TakeSnapshot();
                    hash.AppendData(MemoryMarshal.AsBytes<ulong>(bits));
                    cell = voxels.VoxelSize;
                    simple = false; // face girada: sempre tem forma
                    cut = p => voxels.IsSolidIn(bits, (int)Math.Floor((p.X - zero.X - voxels.OriginX) / cell), (int)Math.Floor((p.Y - zero.Y - voxels.OriginY) / cell),
                        (int)Math.Floor((p.Z - zero.Z - voxels.OriginZ) / cell));
                }
            }
        }

        if (simple)
        {
            return null;
        }

        Func<Point3, bool> whole = job.Carried is { } carried ? carried._has : Solid(stock);
        // giro de 90° só troca os eixos: para onde foi cada eixo de antes, e quanto a peça andou (o meio dela é o mesmo ponto)
        Point3 ex = Turned(new Point3(1, 0, 0), turns), ey = Turned(new Point3(0, 1, 0), turns), ez = Turned(new Point3(0, 0, 1), turns);
        Point3 from = Middle(before), to = Middle(after);
        // a grade corta a casca no meio da célula: até uma célula da face vale o que há logo dentro
        double inset = Math.Min(cell * 0.51, Math.Min(high.X - low.X, Math.Min(high.Y - low.Y, high.Z - low.Z)) / 2), near = (cell * 2) + 1e-6;
        return new CarriedStock(q =>
        {
            var d = new Point3(q.X - to.X, q.Y - to.Y, q.Z - to.Z);
            var p = new Point3(Dot(d, ex) + from.X, Dot(d, ey) + from.Y, Dot(d, ez) + from.Z);
            if (p.X < low.X - near || p.X > high.X + near || p.Y < low.Y - near || p.Y > high.Y + near || p.Z < low.Z - near || p.Z > high.Z + near)
            {
                return false;
            }

            p = new Point3(Math.Clamp(p.X, low.X + inset, high.X - inset), Math.Clamp(p.Y, low.Y + inset, high.Y - inset), Math.Clamp(p.Z, low.Z + inset, high.Z - inset));
            return (cut is null || cut(p)) && whole(p);
        }, Convert.ToHexString(hash.GetHashAndReset()), [.. walls.Select(w => w.Moved(v => Turned(v, turns), from, to))]);
    }

    /// <summary>A sobra em cubinhos, nas coordenadas do trabalho menos <paramref name="zero"/>. O que já foi usinado sai com a cor de usinado.</summary>
    public VoxelStock Voxels(StockSolid box, Point3 zero = default, int maxCellsPerSide = SimulationFactory.DesktopCells)
    {
        ArgumentNullException.ThrowIfNull(box);
        Bounds3 bounds = Bounds3.Empty.Include(new Point3(box.MinX - zero.X, box.MinY - zero.Y, box.MinZ - zero.Z))
            .Include(new Point3(box.MaxX - zero.X, box.MaxY - zero.Y, box.MaxZ - zero.Z));
        (int perSide, long total) = SimulationFactory.VoxelLimits(maxCellsPerSide);
        var voxels = new VoxelStock(bounds, VoxelStock.ChooseVoxelSize(bounds, perSide, total));
        voxels.Keep((x, y, z) => Has(x + zero.X, y + zero.Y, z + zero.Z));
        return voxels;
    }

    /// <summary>
    /// Põe na grade o que uma ferramenta vinda de cima encontra: em cada coluna, o material mais alto. Coluna inteira fica no topo exato.
    /// </summary>
    internal void LoadTop(HeightMap map, Point3 zero)
    {
        double step = map.CellSize, top = map.TopZ, bottom = map.BottomZ;
        var heights = new float[map.Columns * map.Rows];
        var empty = new bool[heights.Length];
        Parallel.For(0, map.Rows, r =>
        {
            for (int c = 0; c < map.Columns; c++)
            {
                double x = map.CellCenterX(c) + zero.X, y = map.CellCenterY(r) + zero.Y, air = top, z = top;
                while (z > bottom && !_has(new Point3(x, y, z + zero.Z)))
                {
                    air = z;
                    z -= step;
                }

                int i = (r * map.Columns) + c;
                if (z <= bottom)
                {
                    empty[i] = true;
                    heights[i] = (float)bottom;
                    continue;
                }

                for (int k = 0; k < 10 && z < top; k++)
                {
                    double half = (z + air) / 2;
                    (z, air) = _has(new Point3(x, y, half + zero.Z)) ? (half, air) : (z, half);
                }

                heights[i] = (float)(z < top ? air : top); // na dúvida, o lado mais alto
            }
        });
        map.Load(heights, empty.Contains(true) ? empty : null);
    }

    /// <summary>Tudo cheio até o topo dentro das medidas da sobra: é um bloco.</summary>
    private static bool Flat(HeightMap map, float[] heights, Point3 low, Point3 high, Point3 zero)
    {
        for (int r = 0; r < map.Rows; r++)
        {
            double y = map.CellCenterY(r) + zero.Y;
            for (int c = 0; c < map.Columns; c++)
            {
                double x = map.CellCenterX(c) + zero.X;
                bool inside = x > low.X + map.CellSize && x < high.X - map.CellSize && y > low.Y + map.CellSize && y < high.Y - map.CellSize;
                if (inside && (map.IsEmptyCell(c, r) || heights[(r * map.Columns) + c] + zero.Z < high.Z - 0.01))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static Func<Point3, bool> Solid(StockSolid s)
    {
        if (s.Kind is not (StockSolidKind.Cylinder or StockSolidKind.Tube))
        {
            return _ => true; // as medidas da sobra já cortam o bloco
        }

        double cx = (s.MinX + s.MaxX) / 2, cy = (s.MinY + s.MaxY) / 2, cz = (s.MinZ + s.MaxZ) / 2, outer = s.Diameter / 2, inner = s.Kind == StockSolidKind.Tube ? s.InnerDiameter / 2 : 0;
        StockAxis axis = s.Axis;
        return p =>
        {
            (double u, double v) = axis switch { StockAxis.X => (p.Y - cy, p.Z - cz), StockAxis.Y => (p.X - cx, p.Z - cz), _ => (p.X - cx, p.Y - cy) };
            double d = Math.Sqrt((u * u) + (v * v));
            return d <= outer && d >= inner;
        };
    }

    private static Point3 Turned(Point3 v, IReadOnlyList<ModelTurn> turns) => turns.Aggregate(v, (p, t) => TriangleMesh.Turn(t, p));

    private static Point3 Middle(StepStockSummary s) => new((s.MinX + s.MaxX) / 2, (s.MinY + s.MaxY) / 2, (s.MinZ + s.MaxZ) / 2);

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
