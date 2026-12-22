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

    /// <summary>O mesmo bolsão com os cantos em arco de verdade.</summary>
    private static Contour Rounded(double r) => new([
        Segment2.Line(new(r, 0), new(50 - r, 0)), Segment2.Arc(new(50 - r, 0), new(50, r), new(50 - r, r), true),
        Segment2.Line(new(50, r), new(50, 40 - r)), Segment2.Arc(new(50, 40 - r), new(50 - r, 40), new(50 - r, 40 - r), true),
        Segment2.Line(new(50 - r, 40), new(r, 40)), Segment2.Arc(new(r, 40), new(0, 40 - r), new(r, 40 - r), true),
        Segment2.Line(new(0, 40 - r), new(0, r)), Segment2.Arc(new(0, r), new(r, 0), new(r, r), true)]);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Canto_com_o_raio_da_fresa_faz_a_volta_sem_aviso(bool faceted)
    {
        CamOperation op = Run(faceted ? Faceted(3) : Rounded(3), 6);
        Assert.True(FollowsWall(op, 3));
        Assert.DoesNotContain(op.Warnings, w => w.Contains("olta na parede", StringComparison.Ordinal));
        // a folga é só de cálculo: o centro nunca passa da parede reta
        Assert.All(op.Moves.Where(m => m.Z < -0.001), m => Assert.InRange(m.Y, 3 - 1e-6, 37 + 1e-6));
    }

    [Fact]
    public void Sobremetal_que_deixa_o_canto_menor_que_a_volta_avisa()
    {
        Assert.Contains(Run(Faceted(3), 6, 0.2).Warnings, w => w.StartsWith("Sem volta na parede", StringComparison.Ordinal) && w.Contains("com o sobremetal"));
    }

    [Fact]
    public void Volta_que_ja_saia_usa_o_proprio_contorno()
    {
        Contour big = Faceted(4), sharp = Contour.Rectangle(0, 0, 50, 40);
        Assert.Same(big, StepCorners.ForPass(big, 3, island: false));
        Assert.Same(sharp, StepCorners.ForPass(sharp, 3, island: false));
    }

    [Fact]
    public void Canto_desenhado_em_tres_retas_nao_vira_arco()
    {
        // três retas de 30° em 30°: a "faceta" fica longe demais do arco para ser malha
        List<Point2> v = [];
        foreach ((double x, double y, double from) in new[] { (47.0, 3.0, -90.0), (47, 37, 0), (3, 37, 90), (3, 3, 180) })
        {
            v.AddRange(new[] { 0.0, 30, 60, 90 }.Select(k => (from + k) * Math.PI / 180).Select(a => new Point2(x + (3 * Math.Cos(a)), y + (3 * Math.Sin(a)))));
        }

        Contour drawn = Contour.FromPoints(v);
        Assert.False(drawn.OffsetOutside(-3).Ok);
        Assert.Null(StepCorners.ForPass(drawn, 3, island: false));
    }

    [Fact]
    public void Reentrancia_da_ilha_com_o_raio_da_fresa_tambem_faz_a_volta()
    {
        // ilha em L com o canto interno R3 em facetas
        List<Point2> v = [new(0, 0), new(30, 0), new(30, 10)];
        v.AddRange(Enumerable.Range(0, 9).Select(k => (270 - (k * 11.25)) * Math.PI / 180).Select(a => new Point2(13 + (3 * Math.Cos(a)), 13 + (3 * Math.Sin(a)))));
        v.AddRange([new(10, 30), new(0, 30)]);
        Contour island = Contour.FromPoints(v);
        Assert.False(island.OffsetOutside(3).Ok);
        Contour? pass = StepCorners.ForPass(island, 3, island: true);
        Assert.NotNull(pass);
        Assert.True(pass.IsCounterClockwise);
        Assert.True(pass.OffsetOutside(3).Ok);
    }

    [Fact]
    public void Fresa_menor_que_o_canto_faz_a_volta_sem_aviso()
    {
        CamOperation op = Run(Faceted(4), 6);
        Assert.True(FollowsWall(op, 3));
        Assert.DoesNotContain(op.Warnings, w => w.StartsWith("Sem volta", StringComparison.Ordinal));
    }
}
