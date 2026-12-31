using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>SOBRA-FIXACAO-01: o sobremetal do contorno chega à fixação seguinte com a medida digitada, mesmo menor que a grade da simulação.</summary>
public class SobraFixacao01Tests
{
    private static readonly TriangleMesh Raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 200, 40, 20);

    /// <summary>Peça de 200 × 40 × 20 com 2 mm de bruto em volta (grade de 0,51 mm) e nada embaixo.</summary>
    private static CamJob Block(double bottom = 0) => new()
    {
        Name = "BLOCO", ProgramNumber = 1, WorkOffset = 54, PartHeight = 20, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/bloco.step", Raw, [], true), PartMesh = CamJobPart.Place(Raw, [], true),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 0, ZBottom = bottom },
    };

    /// <summary>Contorno por fora da peça, do topo até <paramref name="bottomZ"/>.</summary>
    private static CamJob Outline(CamJob job, double allowance, double bottomZ, double grow = 0)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(new Contour(
        [
            Segment2.Line(new(p.MinX - grow, p.MinY - grow), new(p.MaxX + grow, p.MinY - grow)), Segment2.Line(new(p.MaxX + grow, p.MinY - grow), new(p.MaxX + grow, p.MaxY + grow)),
            Segment2.Line(new(p.MaxX + grow, p.MaxY + grow), new(p.MinX - grow, p.MaxY + grow)), Segment2.Line(new(p.MinX - grow, p.MaxY + grow), new(p.MinX - grow, p.MinY - grow)),
        ]));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Contour, new CamTool(1, 10, 3000, 600, 200), new CamLevels(50, 3, 0, bottomZ, 10))
        {
            ContourIndex = job.Contours.Count - 1, ContourParams = new ContourParams(ContourSide.Outside, Allowance: allowance),
        });
        return job;
    }

    private static CamJob Next(CamJob job, params ModelTurn[] turns)
    {
        job = CamFixtures.Add(job);
        CamFixtures.SetTurns(job, turns);
        CamFixtures.Confirm(job);
        job.WorkOffset = CamFixtures.NextFree(job);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        return job;
    }

    private static CamJob Open(CamJob job) => CamFixtureChain.Compute(job, null, null, Raw).Items[CamFixtures.Index(job)].Job;

    private static (double X, double Y, double Z) Stock(CamJob job)
    {
        StockSolid s = CamJobStock.Check(Open(job)).Solid!;
        return (Math.Round(s.SizeX, 3), Math.Round(s.SizeY, 3), Math.Round(s.SizeZ, 3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.1)]
    [InlineData(0.3)]
    [InlineData(0.7)]
    [InlineData(1)]
    [InlineData(1.6)]
    public void Sobremetal_do_contorno_chega_com_a_medida_digitada(double left)
    {
        (double, double, double) expected = (Math.Round(200 + (2 * left), 3), Math.Round(40 + (2 * left), 3), 20);
        Assert.Equal(expected, Stock(Next(Outline(Block(), left, -20))));
        Assert.Equal(expected, Stock(Next(Outline(Block(), left, -20), ModelTurn.Flip)));
        Assert.Equal((expected.Item2, expected.Item1, 20), Stock(Next(Outline(Block(), left, -20), ModelTurn.ZPlus90)));
    }

    [Theory]
    [InlineData(0.3, 0.3, 0.3)]
    [InlineData(0.3, 0, 0.3)] // a metade de cima ainda tem 0,3
    [InlineData(0, 0.5, 0.5)]
    [InlineData(0, 0, 0)]
    public void Contorno_em_duas_metades_vale_a_que_ficou_mais_para_fora(double first, double second, double left)
    {
        CamJob job = Outline(Next(Outline(Block(), first, -13), ModelTurn.Flip), second, -8);
        (double x, double y) = (Math.Round(200 + (2 * left), 3), Math.Round(40 + (2 * left), 3));
        Assert.Equal((x, y, 20), Stock(Next(job, ModelTurn.Flip)));
        Assert.Equal((20, y, x), Stock(Next(job, ModelTurn.YPlus90)));
    }

    [Fact]
    public void Acabado_depois_na_mesma_fixacao_ou_na_seguinte_volta_a_medida_da_peca()
    {
        Assert.Equal((200, 40, 20), Stock(Next(Outline(Outline(Block(), 0.3, -20), 0, -20))));
        Assert.Equal((200, 40, 20), Stock(Next(Outline(Next(Outline(Block(), 0.3, -20), ModelTurn.Flip), 0, -20), ModelTurn.Flip)));
        // metades com sobremetal, e o acabamento inteiro na terceira
        CamJob halves = Outline(Next(Outline(Block(), 0.5, -13), ModelTurn.Flip), 0.5, -8);
        Assert.Equal((200, 40, 20), Stock(Next(Outline(Next(halves, ModelTurn.Flip), 0, -20), ModelTurn.Flip)));
    }

    [Fact]
    public void Operacao_desligada_nao_conta()
    {
        CamJob job = Outline(Outline(Block(), 0.3, -20), 0, -20);
        job.Operations[1] = job.Operations[1] with { Enabled = false };
        Assert.Equal((200.6, 40.6, 20), Stock(Next(job)));
    }

    [Fact]
    public void Contorno_que_nao_chega_ao_fundo_deixa_a_medida_do_bruto()
    {
        Assert.Equal((204, 44, 20), Stock(Next(Outline(Block(), 0.3, -13), ModelTurn.Flip)));
        Assert.Equal((204, 44, 22), Stock(Next(Outline(Block(bottom: 2), 0.3, -20.5), ModelTurn.Flip)));
    }

    [Fact]
    public void Cada_lado_sai_com_a_sua_medida()
    {
        // só o lado X+ fica com sobremetal: o acabamento passa nos outros três
        CamJob job = Outline(Block(), 0.6, -20);
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(new Contour(
        [
            Segment2.Line(new(p.MinX, p.MinY), new(p.MaxX + 0.6, p.MinY)), Segment2.Line(new(p.MaxX + 0.6, p.MinY), new(p.MaxX + 0.6, p.MaxY)),
            Segment2.Line(new(p.MaxX + 0.6, p.MaxY), new(p.MinX, p.MaxY)), Segment2.Line(new(p.MinX, p.MaxY), new(p.MinX, p.MinY)),
        ]));
        job.Operations.Add(job.Operations[0] with { ContourIndex = 1, ContourParams = new ContourParams(ContourSide.Outside) });
        JobStockShape left = CamFixtureChain.Compute(Next(job), null, null, Raw).Items[0].Next!;
        Assert.Equal((0, 0.6, 0, 0), (left.XMinus, left.XPlus, left.YMinus, left.YPlus));
    }

    [Fact]
    public void A_forma_da_sobra_nao_contradiz_a_medida()
    {
        CamJob job = Open(Next(Outline(Next(Outline(Block(), 0.3, -13), ModelTurn.Flip), 0.3, -8), ModelTurn.Flip));
        StockSolid s = CamJobStock.Check(job).Solid!;
        Assert.Equal(200.6, s.SizeX, 3);
        if (job.Carried is { } shape)
        {
            foreach (double z in new[] { -1.0, -10, -19 })
            {
                Assert.True(shape.Has(s.MaxX - 0.02, 20, z) && shape.Has(s.MinX + 0.02, 20, z) && shape.Has(100, s.MinY + 0.02, z) && shape.Has(100, s.MaxY - 0.02, z), $"casca em Z{z}");
            }
        }
    }

    [Fact]
    public void Salvar_e_abrir_da_a_mesma_sobra()
    {
        CamJob job = Next(Outline(Next(Outline(Block(), 0.3, -13), ModelTurn.Flip), 0.5, -8), ModelTurn.Flip);
        CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        CamFixtureChain a = CamFixtureChain.Compute(job, null, null, Raw), b = CamFixtureChain.Compute(again, null, null, Raw);
        Assert.Equal(a.Items[1].Next, b.Items[1].Next);
        Assert.Equal(a.Items[1].Carried?.Key, b.Items[1].Carried?.Key);
        Assert.Equal((201, 41, 20), Stock(job));
    }

    [Fact]
    public void Trocar_o_sobremetal_refaz_a_fixacao_seguinte()
    {
        CamJob One(double left) => Next(Outline(Next(Outline(Block(), left, -13), ModelTurn.Flip), 0, -8), ModelTurn.Flip);
        CamFixtureChain before = CamFixtureChain.Compute(One(0.3), null, null, Raw), after = CamFixtureChain.Compute(One(0.35), null, null, Raw, previous: before);
        Assert.Equal((0.3, 0.35), (before.Items[1].Next!.XPlus, after.Items[1].Next!.XPlus));
    }
}
