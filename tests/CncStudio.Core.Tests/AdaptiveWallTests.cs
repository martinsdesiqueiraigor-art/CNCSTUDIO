using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-PAREDE-01: a volta na parede do desbaste adaptativo quando o canto tem o raio da fresa, e o aviso quando ela não sai.</summary>
public class AdaptiveWallTests
{
    /// <summary>Retângulo 50 × 40 de cantos em 8 facetas, como a malha do STEP entrega.</summary>
    private static Contour Faceted(double r)
    {
        List<Point2> v = [];
        (double X, double Y, double From)[] centers = [(50 - r, r, -90), (50 - r, 40 - r, 0), (r, 40 - r, 90), (r, r, 180)];
        foreach ((double x, double y, double from) in centers)
        {
            v.AddRange(Enumerable.Range(0, 9).Select(k => (from + (k * 11.25)) * Math.PI / 180).Select(a => new Point2(x + (r * Math.Cos(a)), y + (r * Math.Sin(a)))));
        }

        return new Contour([.. v.Select((p, i) => Segment2.Line(p, v[(i + 1) % v.Count]))]);
    }

    private static CamOperation Run(Contour pocket, double diameter, double allowance = 0)
    {
        var p = new PocketParams(60, allowance, 2)
        {
            Strategy = PocketStrategy.Adaptive, Entry = PocketEntry.Helix, HelixDiameter = diameter * 1.25, HelixPitch = 1, OptimalLoad = diameter * 0.3,
        };
        OperationResult r = CamOperations.Pocket(pocket, new CamTool(1, diameter, 8000, 1000, 300), new CamLevels(50, 2, 0, -6, 6), p);
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    /// <summary>O centro da fresa anda encostado na parede de baixo (Y = raio) quase de canto a canto.</summary>
    private static bool FollowsWall(CamOperation op, double radius) =>
        op.Moves.Zip(op.Moves.Skip(1)).Any(m => m.Second.Kind == MoveKind.Feed && Math.Abs(m.First.Y - radius) < 0.02 && Math.Abs(m.Second.Y - radius) < 0.02
            && Math.Abs(m.Second.X - m.First.X) > 50 - (4 * radius));

    [Fact]
    public void Fresa_maior_que_o_canto_avisa_que_a_volta_nao_saiu()
    {
        CamOperation op = Run(Faceted(3), 10);
        Assert.False(FollowsWall(op, 5));
        Assert.Contains("fresa Ø10 não entra", Assert.Single(op.Warnings, w => w.StartsWith("Sem volta na parede", StringComparison.Ordinal)));
    }

    [Fact]
    public void Fresa_menor_que_o_canto_faz_a_volta_sem_aviso()
    {
        CamOperation op = Run(Faceted(4), 6);
        Assert.True(FollowsWall(op, 3));
        Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Sem volta", StringComparison.Ordinal));
    }
}
