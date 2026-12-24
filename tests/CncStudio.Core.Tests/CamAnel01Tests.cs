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

    [Fact]
    public void Parede_em_onda_com_reentrancias_limpa_ate_o_centro()
    {
        // cinco reentrâncias em facetas: a volta em arco por cada uma encosta nas vizinhas pelas pontas
        Contour wall = Contour.FromPoints([.. Enumerable.Range(0, 100).Select(i => (A: i * Math.PI / 50, R: 40 + (7 * Math.Sin(i * Math.PI / 10))))
            .Select(x => new Point2(x.R * Math.Cos(x.A), x.R * Math.Sin(x.A)))]);
        CamOperation op = Make(wall);
        Assert.InRange(Uncut(op, wall), 0, 0.05);
        NoGouge(op, wall);
        Assert.Null(Warning(op));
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
        Assert.Equal(rings, PocketRings.Complete(rings, 3, 3, divided: true).Select(r => r.Ring));
    }

    /// <summary>Duas salas de 30 × 30 ligadas por um corredor de 11 mm (a Ø6 passa uma vez e meia).</summary>
    private static readonly Contour Dumbbell = Contour.FromPoints(
        [new(0, 0), new(30, 0), new(30, 11), new(50, 11), new(50, 0), new(80, 0), new(80, 30), new(50, 30), new(50, 22), new(30, 22), new(30, 30), new(0, 30)]);

    /// <summary>Sala grande com um bolso ao lado que acaba antes dela.</summary>
    private static readonly Contour SmallBay = Contour.FromPoints(
        [new(0, 0), new(50, 0), new(50, 16), new(60, 16), new(60, 12), new(72, 12), new(72, 28), new(60, 28), new(60, 24), new(50, 24), new(50, 40), new(0, 40)]);

    public static TheoryData<string> DividedShapes => new() { "duas salas", "bolso ao lado", "duas salas em facetas" };

    [Theory]
    [MemberData(nameof(DividedShapes))]
    public void Bolsao_que_se_divide_limpa_todas_as_partes(string shape)
    {
        Contour wall = shape == "duas salas" ? Dumbbell : shape == "bolso ao lado" ? SmallBay : RoundedRooms();
        CamOperation op = Make(wall);
        Assert.InRange(Uncut(op, wall), 0, 0.05);
        NoGouge(op, wall);

        // voltar a uma parte: anda por cima e desce onde o fundo já foi cortado neste nível
        var cut = new List<Segment2>();
        int reentries = 0;
        for (int i = 1; i < op.Moves.Count; i++)
        {
            ToolMove a = op.Moves[i - 1], b = op.Moves[i];
            if (b.Kind == MoveKind.Rapid && a.XY.DistanceTo(b.XY) > 1e-9)
            {
                Assert.True(a.Z >= Levels.ClearanceZ - 1e-9 && b.Z >= Levels.ClearanceZ - 1e-9, "rápido de lado abaixo da aproximação");
            }
            else if (b.Kind != MoveKind.Rapid && a.XY.DistanceTo(b.XY) < 1e-9 && a.Z > 0 && Math.Abs(b.Z + 5) < 1e-6)
            {
                reentries++;
                Assert.True(cut.Min(s => Contour.ClosestOnSegment(s, b.XY).DistanceTo(b.XY)) < 1e-6, $"desce em material em X{b.X} Y{b.Y}");
            }

            if (b.Kind != MoveKind.Rapid && Math.Abs(a.Z + 5) < 1e-6 && Math.Abs(b.Z + 5) < 1e-6 && (b.IsArc || a.XY.DistanceTo(b.XY) > 1e-9))
            {
                cut.Add(Path(a, b));
            }
        }

        Assert.True(reentries > 0);
    }

    /// <summary>As duas salas com cantos de R5 em facetas, como a malha do 3D entrega.</summary>
    private static Contour RoundedRooms()
    {
        var points = new List<Point2>();
        IReadOnlyList<Segment2> s = Dumbbell.Segments;
        for (int i = 0; i < s.Count; i++)
        {
            Point2 v = s[i].End, u = (s[i].End - s[i].Start).Normalized(), w = (s[(i + 1) % s.Count].End - v).Normalized();
            if (u.Cross(w) < 0)
            {
                points.Add(v);
                continue;
            }

            Point2 a = v - (u * 5), center = a + (new Point2(-u.Y, u.X) * 5);
            points.AddRange(Segment2.Arc(a, v + (w * 5), center, true).Sample(0.01));
        }

        return Contour.FromPoints(points);
    }

    [Theory]
    [InlineData(PocketStrategy.Parallel)]
    [InlineData(PocketStrategy.Spiral)]
    public void De_dentro_para_fora_nao_atravessa_a_parede_no_bolsao_que_se_divide(PocketStrategy strategy) => NoGouge(Make(Dumbbell, 60, strategy), Dumbbell);

    private static CamJob Job(double stepOver, JobZero zero)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = zero };
        job.Contours.Add(Contour.Rectangle(0, 0, 100, 60));
        job.SetStock(new JobStock(0, 0, 100, 60, 20), null);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, D6, Levels) { ContourIndex = 0, PocketParams = new PocketParams(stepOver, 0, 1) });
        return job;
    }

    private static string? Warning(CamOperation op) => op.Warnings.SingleOrDefault(w => w.StartsWith(PocketLeftover.Prefix, StringComparison.Ordinal));

    [Fact]
    public void Passo_largo_avisa_em_Avisos_e_no_Validar_e_nao_trava()
    {
        CamJob job = Job(100, new JobZero(ZeroPoint.Drawing, ZeroLevel.Top));
        JobBuild build = CamJobBuilder.Build(job, null);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        string text = Assert.Single(build.Warnings, w => w.Contains("deixa material no fundo", StringComparison.Ordinal));
        Assert.StartsWith("Op. 1: o bolsão em anéis deixa material no fundo em ", text, StringComparison.Ordinal);
        Assert.EndsWith("Diminua o passo ou use Zigue-zague.", text, StringComparison.Ordinal);
        LatheCheckItem line = Assert.Single(CamJobValidation.Check(job, null, null, build, null, null), i => i.Text == text);
        Assert.Equal((LatheCheckState.Warning, "op", 0), (line.State, line.Target, line.Operation));

        // 60%: nada a avisar, nos dois lugares
        CamJob clean = Job(60, new JobZero(ZeroPoint.Drawing, ZeroLevel.Top));
        JobBuild ok = CamJobBuilder.Build(clean, null);
        Assert.DoesNotContain(ok.Warnings, w => w.Contains("deixa material", StringComparison.Ordinal));
        Assert.DoesNotContain(CamJobValidation.Check(clean, null, null, ok, null, null), i => i.Text.Contains("deixa material", StringComparison.Ordinal));
    }

    [Fact]
    public void Posicao_do_aviso_segue_o_zero_do_programa()
    {
        var left = new PocketLeftover(1, new Point2(5, 38), 6.2, 12.2, PocketStrategy.Rings);
        Assert.Equal("O bolsão em anéis deixa material no fundo, perto de X5 Y38 (6,2 × 12,2 mm). Diminua o passo ou use Zigue-zague.", left.Text(new Point2(0, 0)));
        Assert.Contains("X-45 Y8 ", left.Text(new Point2(50, 30)), StringComparison.Ordinal);
        Assert.Equal("O bolsão em anéis deixa material no fundo (6,2 × 12,2 mm). Diminua o passo ou use Zigue-zague.", left.Text(null));

        CamJob job = Job(100, new JobZero(ZeroPoint.Center, ZeroLevel.Top));
        CamOperation op = CamJobBuilder.BuildOperations(job, null)[0].Result!.Operation!;
        Assert.Equal(op.Leftover!.Text(new Point2(50, 30)), Warning(op));
    }

    [Fact]
    public void Bolsao_que_se_divide_de_dentro_para_fora_avisa()
    {
        Assert.Null(Warning(Make(Dumbbell)));
        Assert.EndsWith("Use Anéis de fora para dentro ou Zigue-zague.", Warning(Make(Dumbbell, 60, PocketStrategy.Parallel)), StringComparison.Ordinal);
        Assert.NotNull(Warning(Make(Dumbbell, 60, PocketStrategy.Spiral)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    public void Bolsao_limpo_nao_avisa(double r)
    {
        foreach (PocketStrategy strategy in new[] { PocketStrategy.Rings, PocketStrategy.Parallel, PocketStrategy.Spiral })
        {
            Assert.Null(Warning(Make(F1Part.Rounded(0, 0, 100, 60, r), 60, strategy)));
        }
    }
}
