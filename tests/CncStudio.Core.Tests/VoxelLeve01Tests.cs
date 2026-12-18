using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>
/// VOXEL-LEVE-01: corte do voxel pelo volume varrido de uma vez (antes: um carimbo da ferramenta a cada meio voxel).
/// O material é o do carimbo fino, a menos de voxels de borda; cortar por pedaços dá o mesmo que cortar de uma vez.
/// </summary>
public class VoxelLeve01Tests
{
    private const double Voxel = 0.25, ToolLength = 25;

    private static VoxelStock Block() => new(new Bounds3(new Point3(-20, -20, -15), new Point3(20, 20, 0)), Voxel);

    private static long Solid(VoxelStock v) => v.TakeSnapshot().Sum(w => (long)System.Numerics.BitOperations.PopCount(w));

    /// <summary>Referência: carimbos a cada 1/8 de voxel no trecho.</summary>
    private static void FineStamps(VoxelStock v, Point3 from, Point3 to, Point3 dir, ToolProfile profile)
    {
        double length = from.DistanceTo(to);
        int count = Math.Max(1, (int)Math.Ceiling(length / (Voxel / 8)));
        for (int k = 0; k <= count; k++)
        {
            v.Carve(Point3.Lerp(from, to, (double)k / count), dir, profile, ToolLength);
        }
    }

    public static TheoryData<string, double, double, double, double, double, double, double, double, double> Cases() => new()
    {
        // ferramenta, de (x, y, z), para (x, y, z), eixo (x, y, z)
        { "topo", -15, -3, -4, 15, 5, -4, 0, 0, 1 },          // de lado, ferramenta em pé
        { "topo", -15, -3, -2, 12, 6, -6, 0, 0, 1 },          // rampa (inclinado), fundo plano
        { "toroidal", -15, 2, -5, 15, -4, -5, 0, 0, 1 },      // de lado com raio de canto
        { "esferica", -12, -8, -6, 14, 9, -6, 0, 0, 1 },      // de lado, ponta esférica
        { "esferica", 3, 2, 2, 3, 2, -7, 0, 0, 1 },           // mergulho ao longo do eixo
        { "topo", -6, -25, -5, 8, -25, -5, 0, 1, 0 },         // ferramenta deitada (mesa em 90°), entrando pelo lado
        { "esferica", -6, -25, -6, 8, -25, -9, 0, 1, 0 },     // deitada, perpendicular ao eixo
    };

    private static ToolProfile Profile(string kind) => kind switch
    {
        "toroidal" => new ToolProfile(ToolTipShape.BullNose, 5, 1.5),
        "esferica" => new ToolProfile(ToolTipShape.Ball, 4),
        _ => ToolProfile.Flat(10),
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Sweep_matches_fine_stamps_except_border_voxels(string kind, double ax, double ay, double az, double bx, double by, double bz, double ux, double uy, double uz)
    {
        Point3 from = new(ax, ay, az), to = new(bx, by, bz), dir = new(ux, uy, uz);
        ToolProfile profile = Profile(kind);
        VoxelStock stamped = Block(), swept = Block();
        long start = Solid(stamped);

        FineStamps(stamped, from, to, dir, profile);
        Assert.True(swept.TrySweep(from, to, dir, profile, ToolLength, 0, out bool removed));
        Assert.True(removed);

        ulong[] s = stamped.TakeSnapshot(), w = swept.TakeSnapshot();
        long onlyStamped = 0, onlySwept = 0;
        for (int i = 0; i < s.Length; i++)
        {
            onlyStamped += System.Numerics.BitOperations.PopCount(w[i] & ~s[i]); // carimbo tirou, varrido não
            onlySwept += System.Numerics.BitOperations.PopCount(s[i] & ~w[i]);
        }

        long cut = start - Solid(stamped);
        Assert.True(cut > 100);
        Assert.Equal(0, onlyStamped); // o varrido contém todos os carimbos
        Assert.True(onlySwept <= cut * 0.005, $"{onlySwept} de {cut}");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void Sweeping_in_pieces_gives_identical_bits(int pieces)
    {
        Point3 from = new(-15, -3, -2), to = new(12, 6, -6), dir = new(0, 0, 1);
        ToolProfile profile = ToolProfile.Flat(10);
        VoxelStock once = Block(), split = Block();
        once.TrySweep(from, to, dir, profile, ToolLength, 0, out _);
        for (int k = 0; k < pieces; k++)
        {
            split.TrySweep(Point3.Lerp(from, to, (double)k / pieces), Point3.Lerp(from, to, (double)(k + 1) / pieces), dir, profile, ToolLength, 0, out _);
        }

        Assert.Equal(once.TakeSnapshot(), split.TakeSnapshot());
    }

    [Fact]
    public void Inclined_round_tip_is_left_to_the_stamps()
    {
        VoxelStock v = Block();
        ulong[] before = v.TakeSnapshot();
        int version = v.TileVersion(0);

        Assert.False(v.TrySweep(new Point3(-10, 0, -2), new Point3(10, 0, -6), new Point3(0, 0, 1), new ToolProfile(ToolTipShape.Ball, 4), ToolLength, 0, out bool removed));
        Assert.False(removed);
        Assert.Equal(before, v.TakeSnapshot());
        Assert.Equal(version, v.TileVersion(0));
    }
}
