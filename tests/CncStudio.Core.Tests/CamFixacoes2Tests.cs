using System.Diagnostics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using Xunit.Abstractions;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FIXACOES-02: a sobra de uma fixação chega na seguinte com a forma que ficou. Mesma peça da CAM-FIXACOES-01, com um bolsão 40×20×10 na face 1.</summary>
public class CamFixacoes2Tests(ITestOutputHelper output)
{
    private static readonly TriangleMesh Raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 80, 30, 50);

    private static readonly ToolBank Bank = new("b", "b", ToolBankMachine.Mill)
    {
        Tools = [new BankTool(1) { Type = BankToolType.FaceMill, Diameter = 50, CuttingLength = 60 }, new BankTool(2) { Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 60 }],
    };

    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    private static CamJob First()
    {
        var job = new CamJob
        {
            Name = "BLOCO", Dialect = CamDialect.Fanuc, ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 50, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
            PartStep = CamJobPart.Import("C:/pecas/bloco.step", Raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2.5, XPlus = 2.5, YMinus = 2.5, YPlus = 2.5, ZTop = 2.5, ZBottom = 2.5 },
        };
        Face(job);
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

    private static void Face(CamJob job)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(Contour.Rectangle(-5, -5, p.SizeX + 10, p.SizeY + 10));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(1, 50, 2000, 600, 200) { F = 1 }, new CamLevels(30, 5, 2.5, 0, 2.5)) { ContourIndex = job.Contours.Count - 1, FacingStepOverPercent = 60 });
    }

    /// <summary>Bolsão 40×20 em X 20…60, Y 5…25 da posição de agora.</summary>
    private static void Pocket(CamJob job, double bottom, double top = 0, bool fromStock = false)
    {
        job.Contours.Add(Contour.Rectangle(20, 5, 40, 20));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, new CamTool(2, 10, 5000, 800, 200) { F = 2 }, new CamLevels(30, 5, top, bottom, 2.5))
        {
            ContourIndex = job.Contours.Count - 1, PocketParams = new PocketParams(50, 0, 1), TopFromStock = fromStock,
        });
    }

    private static CamFixtureChain Chain(CamJob job, CamFixtureChain? previous = null)
    {
        CamFixtureChain chain = CamFixtureChain.Compute(job, Machine, Bank, Raw, previous: previous);
        Assert.True(chain.Whole.Ok, string.Join("\n", chain.Whole.Errors));
        return chain;
    }

    [Fact]
    public void Bolsao_da_primeira_aparece_de_lado_na_segunda()
    {
        CamJob job = First();
        Pocket(job, -10);
        job = Next(job, ModelTurn.XMinus90);
        Face(job);
        CamFixtureChain chain = Chain(job);

        // giro X −90°: o fundo do bolsão (Z −10) passa a Y 40 e a boca encosta no mordente fixo (Y 50)
        CarriedStock left = chain.Items[0].Carried!;
        Assert.False(left.Has(40, 45, -15));
        Assert.False(left.Has(40, 49.99, -15));
        Assert.True(left.Has(40, 39.5, -15));
        Assert.True(left.Has(40, 45, -4)); // parede de cima
        Assert.True(left.Has(40, 45, -26));
        Assert.True(left.Has(15, 45, -15));
        Assert.True(left.Has(40, 20, 2.4)); // sobremetal da face 2
        Assert.False(left.Has(40, 51, -15));

        CamStockTimeline timeline = CamStockTimeline.Compute(chain.Items[1].Job, Machine, Bank);
        double box = 85 * 52.5 * 35, pocket = 40 * 20 * 10;
        Assert.InRange(box - timeline.InitialVolume, pocket * 0.95, pocket); // cantos do bolsão com o raio da fresa
        Assert.InRange(timeline.States[0].RemovedVolume, 85 * 52.5 * 2.49, 85 * 52.5 * 2.51);
        // de cima não se vê: as contas da operação são as de um bloco
        Assert.True(timeline.ShowAfter(-1));
        Assert.All(timeline.Map!.Heights.ToArray(), h => Assert.Equal(timeline.Map.TopZ, h, 3));
        double whole = timeline.Solid!.Volume;
        Assert.True(timeline.ShowAfter(0));
        Assert.InRange(whole - timeline.Solid.Volume, 85 * 52.5 * 2.2, 85 * 52.5 * 2.8); // o desenho acompanha, na medida do cubinho
    }

    [Fact]
    public void Virou_duas_vezes_e_o_bolsao_volta_para_cima_com_a_altura_exata()
    {
        CamJob job = First();
        Pocket(job, -10);
        job = Next(job, ModelTurn.Flip);
        Face(job);
        job = Next(job, ModelTurn.Flip);
        Pocket(job, -12, fromStock: true);
        CamFixtureChain chain = Chain(job);
        CamStockTimeline timeline = CamStockTimeline.Compute(chain.Items[2].Job, Machine, Bank);
        timeline.ShowAfter(-1);
        // zero no topo e no meio da peça
        Assert.Equal(-10, timeline.Map!.GetHeightAt(0, 0), 2);
        Assert.Equal(0, timeline.Map.GetHeightAt(-30, 0), 3);
        Assert.InRange(timeline.States[0].RemovedVolume, 0, 40 * 20 * 2.3); // só os 2 mm que faltavam
        Assert.Equal(0, timeline.States[0].RapidHits);
    }

    [Fact]
    public void Junta_o_que_todas_tiraram_e_so_refaz_o_que_mudou()
    {
        CamJob job = First();
        Pocket(job, -10);
        job = Next(job, ModelTurn.XMinus90);
        Face(job);
        Pocket(job, -6);
        job = Next(job, ModelTurn.XMinus90);
        Face(job);
        var watch = Stopwatch.StartNew();
        CamFixtureChain chain = Chain(job);
        output.WriteLine($"3 fixações: {watch.ElapsedMilliseconds} ms");
        CarriedStock third = chain.Items[1].Carried!;
        // na 3ª: Y = 30 + Z da 2ª, Z = −Y da 2ª. Bolsão da 2ª em Y 24…30, Z −25…−5; o da 1ª em Y 5…25, Z −50…−40
        Assert.False(third.Has(40, 27, -15));
        Assert.False(third.Has(40, 15, -45));
        Assert.True(third.Has(40, 15, -35));
        Assert.True(third.Has(40, 27, -35));

        watch.Restart();
        CarriedStock left = chain.Items[1].Carried!;
        left.Voxels(CamJobStock.Check(chain.Items[2].Job).Solid!);
        output.WriteLine($"cubinhos da 3ª: {watch.ElapsedMilliseconds} ms");

        CamFixtureChain same = Chain(job, chain);
        Assert.All(same.Items.Zip(chain.Items), x => Assert.Same(x.Second, x.First));
        // mais fundo na primeira: as medidas da sobra são as mesmas, a forma não
        job = CamFixtures.Open(job, 0);
        job.Operations[1] = job.Operations[1] with { Levels = job.Operations[1].Levels with { BottomZ = -20 } };
        CamFixtureChain deeper = Chain(job, chain);
        Assert.Equal(chain.Items[0].Next, deeper.Items[0].Next);
        Assert.NotSame(chain.Items[1], deeper.Items[1]);
        Assert.False(deeper.Items[1].Carried!.Has(40, 15, -35));
    }

    [Fact]
    public void Sobra_que_e_um_bloco_continua_so_pelas_medidas()
    {
        CamJob job = Next(First(), ModelTurn.XMinus90);
        Face(job);
        CamFixtureChain chain = Chain(job);
        Assert.Null(chain.Items[0].Carried);
        Assert.Null(CamStockTimeline.Compute(chain.Items[1].Job, Machine, Bank).Solid);
    }

    [Fact]
    public void O_bolsao_de_lado_nao_muda_o_programa_da_segunda()
    {
        CamJob plain = Next(First(), ModelTurn.XMinus90), pocket = First();
        Pocket(pocket, -10);
        pocket = Next(pocket, ModelTurn.XMinus90);
        Face(plain);
        Face(pocket);
        Assert.Equal(Chain(plain).Items[1].Build.Program, Chain(pocket).Items[1].Build.Program);
    }
}
