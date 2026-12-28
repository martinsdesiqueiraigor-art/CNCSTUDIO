using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>Trabalhos pequenos para o conferidor: retângulo 60 × 40, bruto 80 × 60 × 20, topo em Z0.</summary>
internal static class Conferidor01Jobs
{
    public static readonly BankTool Mill = new(1) { Name = "Topo D10", Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 45, Rpm = 8000, FeedXY = 2400, FeedZ = 600 };
    public static readonly ToolBank Bank = new("armario", "Armário", ToolBankMachine.Mill) { Tools = [Mill] };

    public static CamJob Empty(CamDialect dialect = CamDialect.Fanuc)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Dialect = dialect, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top), Fixture = new JobFixture("morsa") };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 40));
        job.SetStock(new JobStock(-10, -10, 80, 60, 20), null);
        return job;
    }

    public static CamOperationSpec Spec(JobOpKind kind, BankTool? tool = null, ContourSide side = ContourSide.Outside) =>
        ToolBankPick.Apply(CamJobInfo.NewOperation(kind, side, 0), tool ?? Mill, 1) with { MissingFields = [], Levels = new CamLevels(5, 2, 0, -5, 2) };

    public static CamJob Pocket(CamDialect dialect = CamDialect.Fanuc)
    {
        CamJob job = Empty(dialect);
        job.Operations.Add(Spec(JobOpKind.Pocket));
        return job;
    }
}

/// <summary>CONFERIDOR-01, fatia 1: as perguntas, os três estados e como eles entram na lista única.</summary>
public class Conferidor01ReportTests
{
    [Fact]
    public void Sem_dado_e_nao_conferido_e_nunca_conferido()
    {
        Assert.Equal(PathState.NotChecked, PathCheck.Rapid(null, null).State);
        Assert.Equal(PathState.NotChecked, PathCheck.Holder(null).State);
        PathAnswer missing = PathCheck.Holder([new(0, CamHolderState.Clear), new(1, CamHolderState.NoData, "F6: balanço")]);
        Assert.Equal((PathState.NotChecked, "Porta não conferido: falta balanço (F6)", true), (missing.State, missing.Unchecked, missing.ToolData));
        Assert.Equal("Porta não conferido: sem material simulado na op. 2", PathCheck.Holder([new(0, CamHolderState.Clear), new(1, CamHolderState.NoState)]).Unchecked);
        Assert.Equal(PathState.Clear, PathCheck.Holder([new(0, CamHolderState.Clear)]).State);
        Assert.Equal(PathState.Clear, PathCheck.Rapid(null, []).State);
    }

    [Fact]
    public void Problema_de_uma_operacao_nao_esconde_a_que_ficou_sem_conferir()
    {
        PathAnswer a = PathCheck.Holder([new(0, CamHolderState.Hit), new(1, CamHolderState.NoData, "F6: balanço")]);
        Assert.Equal(PathState.Problem, a.State);
        Assert.Equal(0, Assert.Single(a.Findings).Operation);
        Assert.NotNull(a.Unchecked);
    }

    [Fact]
    public void Rapido_leva_a_operacao_e_a_linha()
    {
        PathFinding f = Assert.Single(PathCheck.Rapid(null, [12, 30], line => line < 40 ? 1 : 2).Findings);
        Assert.Equal((1, 12, true, "G00 no material: 2 (linhas 12, 30)"), (f.Operation, f.Line, f.Grave, f.Text));
    }

    [Fact]
    public void Nao_conferido_vira_uma_linha_propria_e_entra_no_resumo()
    {
        CamJob job = Conferidor01Jobs.Pocket();
        JobBuild build = CamJobBuilder.Build(job, null, Conferidor01Jobs.Bank);
        PathReport report = PathCheck.Run(job, build, null, Conferidor01Jobs.Bank, null, null);
        IReadOnlyList<CamWarning> list = CamWarnings.List(new CamWarningInput(job, build) { Bank = Conferidor01Jobs.Bank, Path = report });
        Assert.Contains(list, w => w is { Level: CamWarningLevel.NotChecked, Question: PathQuestion.Fixture } && w.Text.StartsWith("Morsa: não conferido", StringComparison.Ordinal));
        Assert.Contains(list, w => w is { Level: CamWarningLevel.NotChecked, Question: PathQuestion.Holder });
        Assert.DoesNotContain(list, w => w is { Level: CamWarningLevel.Ok, Question: PathQuestion.Holder or PathQuestion.Fixture });
        Assert.Contains("não conferidos", CamWarnings.Summary(list));
    }
}
