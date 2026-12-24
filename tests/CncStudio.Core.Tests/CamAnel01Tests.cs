using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ANEL-01: o bolsão em anéis limpa o fundo até o centro também com canto arredondado.</summary>
public class CamAnel01Tests
{
    private static readonly CamTool D6 = new(1, 6, 8000, 1000, 300, "Topo D6");
    private static readonly CamLevels Levels = new(50, 2, 0, -5, 5);

    private static CamOperation Make(Contour c, double stepOver = 60, PocketStrategy strategy = PocketStrategy.Rings)
    {
        OperationResult r = CamOperations.Pocket(c, D6, Levels, new PocketParams(stepOver, 0, 1)
        {
            Strategy = strategy, Entry = strategy == PocketStrategy.Rings ? PocketEntry.Default : PocketEntry.Plunge,
        });
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    private static Segment2 Path(ToolMove a, ToolMove b) =>
        b.IsArc ? Segment2.Arc(a.XY, b.XY, b.Center, b.Kind == MoveKind.ArcCcw) : Segment2.Line(a.XY, b.XY);

    /// <summary>Trechos cortados no fundo, pelo percurso (independente da conta do gerador).</summary>
    private static List<Segment2> Floor(CamOperation op)
    {
        var list = new List<Segment2>();
        for (int i = 1; i < op.Moves.Count; i++)
        {
            ToolMove a = op.Moves[i - 1], b = op.Moves[i];
            if (b.Kind != MoveKind.Rapid && Math.Abs(a.Z + 5) < 1e-6 && Math.Abs(b.Z + 5) < 1e-6 && (b.IsArc || a.XY.DistanceTo(b.XY) > 1e-9))
            {
                list.Add(Path(a, b));
            }
        }

        return list;
    }

    /// <summary>Maior distância (mm) do fundo ao corte: pontos da área que a fresa alcança, menos o raio dela.</summary>
    private static double Uncut(CamOperation op, Contour wall)
    {
        List<Segment2> floor = Floor(op);
        List<Point2> region = wall.Sample();
        (double x0, double y0, double x1, double y1) = wall.BoundsXY();
        double worst = 0;
        for (double x = x0 + 0.2; x < x1; x += 0.5)
        {
            for (double y = y0 + 0.2; y < y1; y += 0.5)
            {
                var p = new Point2(x, y);
                if (CamOperations.PointInside(region, p) && wall.ClosestPoint(p).Point.DistanceTo(p) >= 3)
                {
                    worst = Math.Max(worst, floor.Min(s => Contour.ClosestOnSegment(s, p).DistanceTo(p)) - 3);
                }
            }
        }

        return worst;
    }

    /// <summary>O centro da fresa nunca chega a menos do raio da parede, em nenhuma altura abaixo do topo.</summary>
    private static void NoGouge(CamOperation op, Contour wall)
    {
        List<Point2> region = wall.Sample(0.001);
        for (int i = 1; i < op.Moves.Count; i++)
        {
            ToolMove a = op.Moves[i - 1], b = op.Moves[i];
            if (Math.Max(a.Z, b.Z) > 1e-6 || a.XY.DistanceTo(b.XY) < 1e-9)
            {
                continue;
            }

            Segment2 s = Path(a, b);
            foreach (Point2 p in s.IsArc ? s.Sample(0.01) : Enumerable.Range(0, 21).Select(k => s.Start + ((s.End - s.Start) * (k / 20.0))))
            {
                Assert.True(CamOperations.PointInside(region, p) && wall.ClosestPoint(p).Point.DistanceTo(p) > 3 - 0.01, $"fresa na parede em X{p.X:0.###} Y{p.Y:0.###}");
            }
        }
    }

    private static Contour Facets(Contour c) => Contour.FromPoints([.. c.Sample(0.01).SkipLast(1)]);

    [Theory]
    [InlineData(20, 15, 4, false)]
    [InlineData(100, 60, 5, false)]
    [InlineData(100, 60, 10, false)]
    [InlineData(100, 60, 10, true)]
    public void Canto_arredondado_limpa_ate_o_centro(double w, double h, double r, bool facets)
    {
        Contour wall = F1Part.Rounded(0, 0, w, h, r);
        wall = facets ? Facets(wall) : wall;
        foreach (double step in new[] { 20.0, 60 })
        {
            CamOperation op = Make(wall, step);
            Assert.InRange(Uncut(op, wall), 0, 0.05);
            NoGouge(op, wall);
        }
    }

    [Theory]
    [InlineData(PocketStrategy.Parallel)]
    [InlineData(PocketStrategy.Spiral)]
    public void De_dentro_para_fora_tambem_limpa_o_centro(PocketStrategy strategy)
    {
        Contour wall = F1Part.Rounded(0, 0, 100, 60, 10);
        CamOperation op = Make(wall, 60, strategy);
        Assert.InRange(Uncut(op, wall), 0, 0.05);
        NoGouge(op, wall);
    }

    [Fact]
    public void Passo_digitado_e_respeitado_entre_os_aneis()
    {
        // no meio do lado comprido, longe dos cantos: um anel a cada 3,6 mm (60% de 6), sem os passos pela metade de antes
        double[] y = [.. Floor(Make(F1Part.Rounded(0, 0, 100, 60, 10))).Where(s => !s.IsArc && Math.Abs(s.Start.Y - s.End.Y) < 1e-9 && s.Start.Y < 30 && s.Length > 15)
            .Select(s => Math.Round(s.Start.Y, 3)).Distinct().Order()];
        Assert.Equal([3, 6.6, 10.2, 13.8, 17.4, 21, 24.6, 28.2], y.Take(8));
    }

    [Fact]
    public void Bolsao_que_ja_saia_limpo_usa_os_mesmos_aneis()
    {
        List<Contour> rings = [Contour.Rectangle(3, 3, 54, 34), Contour.Rectangle(6, 6, 48, 28), Contour.Rectangle(9, 9, 42, 22), Contour.Rectangle(12, 12, 36, 16), Contour.Rectangle(15, 15, 30, 10), Contour.Rectangle(18, 18, 24, 4)];
        Assert.Same(rings, PocketRings.Complete(rings, 3, 3));
    }
}
