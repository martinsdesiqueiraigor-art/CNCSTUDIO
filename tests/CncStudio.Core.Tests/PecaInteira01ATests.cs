using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>PECA-INTEIRA-01A: o faceamento como primeira operação. Aqui com um bloco; com a peça F3 os testes estão em CncStudio.Step.Tests.</summary>
public class PecaInteira01ATests
{
    private static readonly TriangleMesh Raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 100, 60, 20);

    private static readonly BankTool Mill16 = new(1) { Name = "Topo D16", Type = BankToolType.EndMill, Diameter = 16, Flutes = 3, CuttingLength = 35 },
        Mill10 = new(2) { Name = "Topo D10", Type = BankToolType.EndMill, Diameter = 10, Flutes = 3, CuttingLength = 35 },
        Face50 = new(3) { Name = "Cabeçote D50", Type = BankToolType.FaceMill, Diameter = 50, Flutes = 5, CuttingLength = 5 };

    private static readonly PlanHeights Heights = new(50, 3, 0);

    private static CamJob Block(double top = 2, double bottom = 2) => new()
    {
        Name = "BLOCO", ProgramNumber = 1, WorkOffset = 54, PartHeight = 20, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/bloco.step", Raw, [], true), PartMesh = CamJobPart.Place(Raw, [], true),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = top, ZBottom = bottom },
    };

    private static StepPlanDrawing Drawing(CamJob job)
    {
        TriangleMesh placed = CamJobPart.Place(Raw, job.PartStep!.Turns, job.PartStep.TopAtZero);
        return StepPlanSource.FromMesh(MeshFeatures.Analyze(placed), placed.Bounds, job.PartStep.Turns);
    }

    private static PlanInput Input(CamJob job, params BankTool[] tools)
    {
        StepPlanDrawing d = Drawing(job);
        StockSolid? stock = CamJobStock.Check(job).Solid;
        return new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], tools.Length == 0 ? [Mill16, Mill10] : tools)
        {
            Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh, Regions = d.Regions, RegionOf = d.RegionOf,
            Stock = stock is null ? null : new JobStock(stock.MinX, stock.MinY, stock.SizeX, stock.SizeY, -stock.MinZ), StockAbove = stock?.MaxZ, Choices = new Dictionary<string, string>(),
        };
    }

    private static PlanInput Choose(PlanInput input, string option) => input with { Choices = new Dictionary<string, string> { ["faceamento"] = option } };

    private static PlanReviewResult Review(PlanResult plan, PlanInput input, PlanHeights? heights = null) =>
        PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed), ReleaseStrategy.AcceptRelease, heights ?? Heights);

    // ---- fatia 1

    [Fact]
    public void Com_sobra_em_cima_o_faceamento_e_o_primeiro_e_cobre_o_bruto_todo()
    {
        CamJob job = Block();
        PlanInput input = Input(job);
        PlanResult plan = AssistPlanner.Plan(input);

        PlanChoice card = plan.Strategies[0];
        Assert.Equal(("Faceamento", PlanOptionIds.Face), (card.Title, card.Chosen));
        Assert.Equal(["Facear, fresa Ø16", "Não facear"], card.Options.Select(o => o.Title));
        Assert.True(card.Options[0].Recommended);
        Assert.Equal("o bruto tem 2 mm acima da peça, e a Ø16 é a maior fresa do armário.", card.Why);

        Assert.Equal([JobOpKind.Facing, JobOpKind.Contour], plan.Operations.Select(o => o.Kind));
        Assert.Equal((2, 0), (plan.Operations[0].Levels.TopZ, plan.Operations[0].Levels.BottomZ));
        // 1 mm além do bruto de cada lado: o bruto serrado não tem a medida exata
        Assert.Equal((-3, -3, 103, 63), plan.WithStock(input.Contours)[plan.Operations[0].ContourIndex].BoundsXY());

        // aplicado como o CAM aplica: nada sobra acima da peça, nem na beirada do bruto
        PlanReviewResult review = Review(plan, input);
        Assert.Null(review.Error);
        job.Contours.AddRange(plan.WithStock(input.Contours));
        job.Operations.AddRange(review.Operations!);
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, null);
        Assert.Null(timeline.Problem);
        timeline.ShowAfter(0);
        Assert.InRange(timeline.TopView()!.Heights.ToArray().Max(), -1e-3, 1e-3);
    }

    [Fact]
    public void Sem_sobra_ou_no_desenho_o_plano_e_o_de_antes()
    {
        PlanInput input = Input(Block(top: 0));
        PlanResult plan = AssistPlanner.Plan(input), before = AssistPlanner.Plan(input with { StockAbove = null });
        Assert.Equal(before.OperationsStamp, plan.OperationsStamp);
        Assert.Equal(before.Stamp, plan.Stamp);
        Assert.DoesNotContain(plan.Strategies, s => s.Title == "Faceamento");
        Assert.Null(plan.StockOutline);
        Assert.DoesNotContain(AssistPlanner.Plan(Input(Block()) with { Pockets = null, Regions = null, RegionOf = null }).Operations, o => o.Kind == JobOpKind.Facing);
    }

    [Fact]
    public void Usa_a_maior_fresa_com_cadastro_completo_de_facear_ou_de_topo()
    {
        CamOperationSpec face = AssistPlanner.Plan(Input(Block(top: 8), Mill16, Mill10, Face50)).Operations[0];
        Assert.Equal(3, face.Tool.F);
        Assert.True(face.Levels.StepDown <= 5, "o passe não passa do comprimento de corte");

        PlanResult incomplete = AssistPlanner.Plan(Input(Block(), Mill16, Mill10, Face50 with { Flutes = null }));
        Assert.Equal(1, incomplete.Operations[0].Tool.F);
        Assert.Contains(incomplete.Notes, n => n.Contains("falta número de dentes", StringComparison.Ordinal));
        Assert.Equal(1, AssistPlanner.Plan(Input(Block(), Mill16, Face50 with { Active = false })).Operations[0].Tool.F);
    }

    [Fact]
    public void Da_para_recusar_e_o_plano_avisa_da_sobra()
    {
        PlanResult plan = AssistPlanner.Plan(Choose(Input(Block()), PlanOptionIds.NoFace));
        Assert.Equal(PlanOptionIds.NoFace, plan.Strategies[0].Chosen);
        Assert.Equal([JobOpKind.Contour], plan.Operations.Select(o => o.Kind));
        Assert.Null(plan.StockOutline);
        Assert.Contains(plan.Notes, n => n.StartsWith("Atenção: o bruto tem 2 mm acima da peça", StringComparison.Ordinal));
    }

    [Fact]
    public void Sem_fresa_o_faceamento_aparece_como_falta()
    {
        PlanResult plan = AssistPlanner.Plan(Input(Block(), new BankTool(9) { Name = "Broca", Type = BankToolType.Drill, Diameter = 8, CuttingLength = 40, TipAngle = 118, Rpm = 3000, FeedXY = 300 }));
        Assert.Null(plan.Strategies[0].Chosen);
        Assert.Contains(plan.LeftOut, l => l.StartsWith("Faceamento, sem ferramenta", StringComparison.Ordinal));
        Assert.Empty(plan.Operations);
    }

    [Fact]
    public void A_revisao_usa_as_alturas_digitadas_acima_do_bruto_e_nao_pede_a_profundidade()
    {
        PlanInput input = Input(Block());
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal(["Contorno da peça"], PlanReview.DepthsOf(plan).Select(d => d.Label));

        // topo da peça em Z10 no programa: o faceamento sobe junto
        CamOperationSpec face = Review(plan, input, new PlanHeights(60, 13, 10)).Operations![0];
        Assert.Equal((60, 15, 12, 10), (face.Levels.SafeZ, face.Levels.ClearanceZ, face.Levels.TopZ, face.Levels.BottomZ));
        Assert.StartsWith("Alturas Z: o bruto vai até Z2", Review(plan, input, new PlanHeights(4, 3, 0)).Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Bruto_mudado_depois_da_sugestao_vence_o_plano()
    {
        PlanInput input = Input(Block());
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Null(PlanValidity.CheckApply(plan, input));
        Assert.Contains("a sobra do bruto em cima da peça", PlanValidity.CheckApply(plan, Input(Block(top: 3))), StringComparison.Ordinal);
        Assert.Contains("a sobra do bruto em cima da peça", PlanValidity.CheckApply(plan, Input(Block(top: 0))), StringComparison.Ordinal);
    }

    // ---- fatia 2

    /// <summary>O plano aplicado, com o que a fixação já fez lido como na tela.</summary>
    private static PlanInput Again(CamJob job)
    {
        StepPlanDrawing d = Drawing(job);
        return Input(job) with { Done = PlanDone.Read(job, d, null, null, Raw), DoneKey = PlanDone.KeyOf(job) };
    }

    private static CamJob Planned(CamJob job, double? contourBottom = null)
    {
        PlanInput input = Input(job);
        PlanResult plan = AssistPlanner.Plan(input);
        job.Contours.AddRange(plan.WithStock(input.Contours));
        job.Operations.AddRange(plan.Operations.Select(o => o.Kind == JobOpKind.Contour && contourBottom is { } z ? o with { Levels = o.Levels with { BottomZ = z } } : o));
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

    /// <summary>O trabalho da última fixação com a sobra da anterior, como a tela mostra.</summary>
    private static CamJob WithLeftover(CamJob job) => CamFixtureChain.Compute(job, null, null, Raw).Items[CamFixtures.Index(job)].Job;

    [Fact]
    public void Na_mesma_fixacao_o_que_o_plano_ja_fez_nao_volta()
    {
        PlanResult plan = AssistPlanner.Plan(Again(Planned(Block())));
        Assert.Empty(plan.Operations);
        Assert.Equal(["Faceamento (op. 1 desta fixação)", "Contorno da peça (op. 2 desta fixação)"], plan.AlreadyDone);
        Assert.Equal(["Não fazer de novo", "Facear, fresa Ø16"], plan.Strategies[0].Options.Select(o => o.Title));

        PlanInput repeat = Choose(Again(Planned(Block())), PlanOptionIds.Face);
        Assert.Equal([JobOpKind.Facing], AssistPlanner.Plan(repeat).Operations.Select(o => o.Kind));
    }

    [Fact]
    public void Virada_a_sobra_de_baixo_e_faceada_e_o_contorno_pronto_nao_volta()
    {
        CamJob job = Next(Planned(Block()), ModelTurn.Flip);
        PlanInput input = Input(WithLeftover(job)) with { Done = PlanDone.Read(job, Drawing(job), null, null, Raw), DoneKey = PlanDone.KeyOf(job) };
        Assert.Equal(2, input.StockAbove!.Value, 3);
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal([JobOpKind.Facing], plan.Operations.Select(o => o.Kind));
        Assert.Equal(["Contorno da peça (fixação 1, op. 2)"], plan.AlreadyDone);

        // sem facear, há material em cima: continua pedindo para conferir, como antes
        PlanResult without = AssistPlanner.Plan(Choose(input, PlanOptionIds.NoFace));
        Assert.Equal([JobOpKind.Contour], without.Operations.Select(o => o.Kind));
        Assert.Contains("faceie antes", without.Strategies[^1].Check, StringComparison.Ordinal);
    }

    [Fact]
    public void Contorno_que_parou_antes_do_fundo_continua_no_plano_da_peca_virada()
    {
        CamJob job = Next(Planned(Block(), contourBottom: -13), ModelTurn.Flip);
        PlanResult plan = AssistPlanner.Plan(Input(WithLeftover(job)) with { Done = PlanDone.Read(job, Drawing(job), null, null, Raw), DoneKey = PlanDone.KeyOf(job) });
        Assert.Equal([JobOpKind.Facing, JobOpKind.Contour], plan.Operations.Select(o => o.Kind));
        Assert.Contains("parou 7 mm antes do fim", plan.Strategies[^1].Check, StringComparison.Ordinal);
    }

    [Fact]
    public void Faceamento_raso_volta_com_o_motivo()
    {
        CamJob job = Planned(Block());
        job.Operations[0] = job.Operations[0] with { Levels = job.Operations[0].Levels with { BottomZ = 1 } };
        PlanResult plan = AssistPlanner.Plan(Again(job));
        Assert.Equal(PlanOptionIds.Face, plan.Strategies[0].Chosen);
        Assert.Equal(JobOpKind.Facing, plan.Operations[0].Kind);
    }

    // ---- fatia 3

    [Fact]
    public void Contorno_em_duas_metades_a_terceira_fixacao_recebe_a_medida_certa()
    {
        CamJob job = Next(Planned(Block(), contourBottom: -13), ModelTurn.Flip);
        PlanInput input = Input(WithLeftover(job)) with { Done = PlanDone.Read(job, Drawing(job), null, null, Raw), DoneKey = PlanDone.KeyOf(job) };
        PlanResult plan = AssistPlanner.Plan(input);
        job.Contours.AddRange(plan.WithStock(input.Contours));
        job.Operations.AddRange(plan.Operations.Select(o => o.Kind == JobOpKind.Contour ? o with { Levels = o.Levels with { BottomZ = -8 } } : o));
        StockSolid stock = CamJobStock.Check(WithLeftover(Next(job, ModelTurn.YPlus90))).Solid!;
        Assert.Equal((20, 60, 100), (Math.Round(stock.SizeX, 3), Math.Round(stock.SizeY, 3), Math.Round(stock.SizeZ, 3)));
    }

    [Fact]
    public void Contorno_so_numa_metade_a_sobra_continua_com_a_medida_de_fora()
    {
        CamJob job = Next(Planned(Block(), contourBottom: -13), ModelTurn.Flip);
        StockSolid stock = CamJobStock.Check(WithLeftover(Next(job, ModelTurn.Flip))).Solid!;
        Assert.Equal((104, 64), (Math.Round(stock.SizeX, 3), Math.Round(stock.SizeY, 3)));
    }
}
