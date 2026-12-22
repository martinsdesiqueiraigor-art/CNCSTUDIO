using CncStudio.Core.Cam;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>CAM-SUPORTE-01 S1: o balanço no banco da fresa.</summary>
public class CamSuporte01BankTests
{
    private static ToolBank Bank(BankTool t) => new("armario", "Armário", ToolBankMachine.Mill) { Tools = [t] };

    [Fact]
    public void Balanco_vai_ao_arquivo_e_volta()
    {
        string json = ToolBankJson.ToJson(Bank(new BankTool(1) { StickOut = 32.5 }));
        Assert.Contains("\"stickOut\": 32.5", json);
        Assert.Equal(32.5, ToolBankJson.Parse(json).Bank!.Tools[0].StickOut);
    }

    [Fact]
    public void Sem_balanco_o_arquivo_fica_como_antes()
    {
        string json = ToolBankJson.ToJson(Bank(new BankTool(1) { Diameter = 6 }));
        Assert.DoesNotContain("stickOut", json);
        Assert.Null(ToolBankJson.Parse(json).Bank!.Tools[0].StickOut);
    }

    [Fact]
    public void Balanco_precisa_ser_maior_que_zero() =>
        Assert.Contains("maiores que zero", Bank(new BankTool(1) { StickOut = 0 }).Validate());
}

/// <summary>CAM-SUPORTE-01 S2: o porta contra o material, operação por operação.</summary>
public class CamSuporte01CheckTests
{
    private static BankTool Mill(double? stickOut, double? holder = 50) => new(1)
    {
        Name = "Topo D10", Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 30, Rpm = 8000, FeedXY = 2000, FeedZ = 500,
        HolderDiameter = holder, StickOut = stickOut,
    };

    private static (CamJob, ToolBank) Job(BankTool tool)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top) };
        job.Contours.Add(Contour.Rectangle(0, 0, 40, 40));
        job.SetStock(new JobStock(-20, -20, 80, 80, 30), null);
        CamOperationSpec s = ToolBankPick.Apply(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Outside, 0), tool, 1);
        job.Operations.Add(s with { MissingFields = [], Levels = new CamLevels(5, 2, 0, -20, 5), PocketParams = new PocketParams() });
        return (job, new ToolBank("armario", "Armário", ToolBankMachine.Mill) { Tools = [tool] });
    }

    private static CamHolderResult Check(BankTool tool)
    {
        (CamJob job, ToolBank bank) = Job(tool);
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        Assert.Equal(CamStockStatus.Ready, timeline.States[0].Status);
        float corner = timeline.Map![0, 0];
        CamHolderResult result = Assert.Single(timeline.CheckHolder(job, bank));
        Assert.Equal(corner, timeline.Map[0, 0]);
        return result;
    }

    [Fact]
    public void Balanco_maior_que_o_furo_nao_encosta() => Assert.Equal(CamHolderState.Clear, Check(Mill(25)).State);

    [Fact]
    public void Balanco_curto_encosta() => Assert.Equal(CamHolderState.Hit, Check(Mill(10)).State);

    [Fact]
    public void Sem_balanco_ou_sem_porta_nao_confere_e_nomeia_o_F()
    {
        Assert.Equal(new CamHolderResult(0, CamHolderState.NoData, "F1: balanço"), Check(Mill(null)));
        Assert.Equal(new CamHolderResult(0, CamHolderState.NoData, "F1: Ø do porta e balanço"), Check(Mill(null, null)));
    }

    [Fact]
    public void F1_inteira_confere_em_tempo_razoavel()
    {
        CamJob job = PecasTeste.F1Part.MainJob();
        job.PartMesh = PecasTeste.F1Part.Mesh;
        ToolBank bank = PecasTeste.F1Part.Bank();
        bank = bank with { Tools = [.. bank.Tools.Select(t => t with { HolderDiameter = 50, StickOut = 60 })] };
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        IReadOnlyList<CamHolderResult> results = timeline.CheckHolder(job, bank);
        Console.WriteLine($"porta F1: {watch.ElapsedMilliseconds} ms; " + string.Join(", ", results.Select(r => $"{r.Index + 1}:{r.State}")));
        Assert.DoesNotContain(results, r => r.State == CamHolderState.NoData);
        Assert.All(results, r => Assert.NotEqual(CamHolderState.Hit, r.State)); // 60 mm de balanço passam dos 42 mm do bruto
    }
}

/// <summary>CAM-SUPORTE-01 S3: a linha do porta no Validar.</summary>
public class CamSuporte01ValidarTests
{
    private static string[] Lines(params CamHolderResult[] results)
    {
        var job = new CamJob();
        return [.. CamJobValidation.Check(job, null, null, CamJobBuilder.Build(job, null), null, null, results)
            .Select(i => i.Text).Where(t => t.StartsWith("Porta-ferramenta", StringComparison.Ordinal))];
    }

    [Fact]
    public void Linhas_do_porta()
    {
        Assert.Equal(["Porta-ferramenta não conferido"], Lines());
        Assert.Equal(["Porta-ferramenta não encosta no material (simulação)"], Lines(new CamHolderResult(0, CamHolderState.Clear)));
        Assert.Equal(
            ["Porta-ferramenta encosta no material: op. 2", "Porta-ferramenta não conferido: falta no armário balanço (F6)"],
            Lines(new(1, CamHolderState.Hit), new(2, CamHolderState.NoData, "F6: balanço"), new(3, CamHolderState.NoData, "F6: balanço")));
    }
}
