using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Step.Tests;

/// <summary>PECA-INTEIRA-01A: a F3 com 2 mm de sobra em cada lado, faceada na primeira fixação e virada na segunda.</summary>
public class PecaInteira01AF3Tests
{
    private static readonly TriangleMesh Raw = StepMeshReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "F3", "F3.step"))).Mesh!;

    private static readonly ToolBank Bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "F3", "F3.casillas-ferramentas"))).Bank!;

    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    private static CamJob First() => new()
    {
        Name = "F3", ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 30, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/F3.step", Raw, [], true), PartMesh = CamJobPart.Place(Raw, [], true),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 2, ZBottom = 2 },
    };

    private static CamJob Open(CamJob job) => CamFixtureChain.Compute(job, Machine, Bank, Raw).Items[CamFixtures.Index(job)].Job;

    private static PlanInput Input(CamJob job)
    {
        TriangleMesh placed = CamJobPart.Place(Raw, job.PartStep!.Turns, job.PartStep.TopAtZero);
        StepPlanDrawing d = StepPlanSource.FromMesh(MeshFeatures.Analyze(placed), placed.Bounds, job.PartStep.Turns);
        StockSolid stock = CamJobStock.Check(Open(job)).Solid!;
        return new(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], Bank.Tools)
        {
            Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh,
            OutlineProblem = d.OutlineProblem, Regions = d.Regions, RegionOf = d.RegionOf, Choices = new Dictionary<string, string>(), JobOperations = job.Operations,
            Stock = new JobStock(stock.MinX, stock.MinY, stock.SizeX, stock.SizeY, -stock.MinZ), StockAbove = stock.MaxZ,
            Done = PlanDone.Read(job, d, Machine, Bank, Raw), DoneKey = PlanDone.KeyOf(job),
        };
    }

    /// <summary>Aplica o plano como a tela: revisão com as profundidades do modelo e saída de 0,5 mm.</summary>
    private static PlanResult Apply(CamJob job, double? contourDepth = null)
    {
        PlanInput input = Input(job);
        PlanResult plan = AssistPlanner.Plan(input);
        PlanReviewResult review = PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Label == "Contorno da peça" ? contourDepth ?? d.Presumed : d.Presumed),
            ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 0.5);
        Assert.Null(review.Error);
        int offset = job.Contours.Count;
        job.Contours.AddRange(plan.WithStock(input.Contours));
        job.Operations.AddRange(review.Operations!.Select(o => StepPlanSource.Shift(o, offset)));
        return plan;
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

    private static string[] Texts(CamJob job) =>
        [.. CamFixtureChain.Compute(job, Machine, Bank, Raw).Items[CamFixtures.Index(job)].Warnings.Select(w => $"{w.Level} {w.Full}")];

    [Fact]
    public void Na_primeira_fixacao_faceia_antes_e_nada_desce_em_material_cheio()
    {
        CamJob job = First();
        PlanResult plan = Apply(job);
        Assert.Equal("Faceamento", plan.Strategies[0].Title);
        Assert.Equal("o bruto tem 2 mm acima da peça, e a Ø16 é a maior fresa do armário.", plan.Strategies[0].Why);
        Assert.Equal(JobOpKind.Facing, job.Operations[0].Kind);
        Assert.All(job.Operations.Skip(1), o => Assert.NotEqual(JobOpKind.Facing, o.Kind));
        string[] texts = Texts(job);
        Assert.DoesNotContain(texts, w => w.StartsWith("Grave", StringComparison.Ordinal));
        Assert.Contains("Ok Descida a prumo em material cheio: nenhuma", texts);
    }

    [Fact]
    public void Virada_so_o_faceamento_o_rebaixo_de_baixo_e_o_resto_do_contorno_entram()
    {
        CamJob job = First();
        Apply(job, contourDepth: 23);
        job = Next(job, ModelTurn.Flip);
        PlanResult plan = Apply(job);
        Assert.Equal(["Faceamento", "Rebaixo Ø16 nº 1", "Contorno da peça"], plan.Operations.Select(o => o.Label).Distinct());
        Assert.DoesNotContain(Texts(job), w => w.StartsWith("Grave", StringComparison.Ordinal));
    }

    [Fact]
    public void Virada_com_o_contorno_ja_inteiro_ele_tambem_nao_volta()
    {
        CamJob job = First();
        Apply(job);
        PlanResult plan = AssistPlanner.Plan(Input(Next(job, ModelTurn.Flip)));
        Assert.Equal(["Faceamento", "Rebaixo Ø16 nº 1"], plan.Operations.Select(o => o.Label).Distinct());
        Assert.DoesNotContain(plan.OtherRegions!, r => r.State == PlanRegionState.Check);
    }

    [Fact]
    public void Os_dois_furos_iguais_dizem_de_qual_rebaixo_e_cada_um()
    {
        string[] holes = [.. AssistPlanner.Plan(Input(First())).Strategies.Where(s => s.Name?.StartsWith("Furos Ø8", StringComparison.Ordinal) == true).Select(s => s.Measures!)];
        Assert.Equal(["só o do Rebaixo Ø16 nº 1, passante", "só o do Rebaixo Ø16 nº 2, passante"], holes.Order());
    }

    [Fact]
    public void Contorno_em_duas_metades_a_terceira_fixacao_recebe_30_x_90_x_140()
    {
        CamJob job = First();
        Apply(job, contourDepth: 23);
        job = Next(job, ModelTurn.Flip);
        Apply(job, contourDepth: 8);
        StockSolid stock = CamJobStock.Check(Open(Next(job, ModelTurn.YPlus90))).Solid!;
        Assert.Equal((30, 90, 140), (Math.Round(stock.SizeX, 2), Math.Round(stock.SizeY, 2), Math.Round(stock.SizeZ, 2)));
    }
}
