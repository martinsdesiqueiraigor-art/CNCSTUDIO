using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Step.Tests;

/// <summary>SOBRA-FIXACAO-01: a F3 com sobremetal no contorno, feito em duas metades, chega à terceira fixação com a medida digitada.</summary>
public class SobraFixacao01F3Tests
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

    private static CamJob Leave(CamJob job, double allowance)
    {
        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Kind == JobOpKind.Contour)
            {
                job.Operations[i] = job.Operations[i] with { ContourParams = job.Operations[i].ContourParams! with { Allowance = allowance } };
            }
        }

        return job;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.3)]
    [InlineData(0.5)]
    [InlineData(0.7)]
    [InlineData(1)]
    public void Sobremetal_nas_duas_metades_chega_certo_na_terceira(double left)
    {
        CamJob job = First();
        Apply(job, contourDepth: 23);
        job = Next(Leave(job, left), ModelTurn.Flip);
        Apply(job, contourDepth: 8);
        StockSolid stock = CamJobStock.Check(Open(Next(Leave(job, left), ModelTurn.Flip))).Solid!;
        Assert.Equal((Math.Round(140 + (2 * left), 2), Math.Round(90 + (2 * left), 2), 30), (Math.Round(stock.SizeX, 2), Math.Round(stock.SizeY, 2), Math.Round(stock.SizeZ, 2)));
    }
}
