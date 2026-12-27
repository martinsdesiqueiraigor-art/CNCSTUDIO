using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-01, defeito 5: a primeira descida em rápido depois de G28/G53 (ou no começo do programa) também é conferida.</summary>
public class CamCriticos01RapidoTests
{
    private static readonly MachineSettings AsCode = MachineSettings.Default with { StartUnknown = true };

    private static int[] RapidLines(string program, Dialect dialect = Dialect.Fanuc)
    {
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, dialect, AsCode);
        IMaterialSimulation sim = SimulationFactory.Create(analysis, null, program).Simulation;
        sim.RunToEnd();
        int[] lines = [.. sim.RapidCollisions.Select(sim.RapidCollisionLine)];

        // voltar e andar em fatias dá o mesmo resultado
        sim.RunToMove(0);
        while (!sim.IsFinished)
        {
            sim.Advance(0.7);
        }

        Assert.Equal(lines, sim.RapidCollisions.Select(sim.RapidCollisionLine));
        return lines;
    }

    private static string Mill(string body) => "(BRUTO 100 X 80 X 20)\nT1 M6 (FRESA D10)\nS3000 M3\n" + body + "\nM30";

    [Fact]
    public void DescidaDepoisDoG28DentroDoBrutoAcusaALinhaDela()
    {
        Assert.Equal([7], RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z-5.\nG1 X80 F500\nG0 Z50")));
        Assert.Equal([6], RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40 Z-5.\nG1 X80 F500\nG0 Z50")));
    }

    [Fact]
    public void DescidaAcimaDoBrutoOuEmAvancoNaoAcusa()
    {
        Assert.Empty(RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z5.\nG1 Z-5 F100\nX80 F500\nG0 Z50")));
        Assert.Empty(RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40\nG1 Z-5. F100\nX80 F500\nG0 Z50")));
    }

    [Fact]
    public void DescidaNoMesmoZDaUltimaVezTambemEConferida()
    {
        // Z-5 já era o Z antes do G28: antes não havia nem movimento para conferir
        const string body = "G0 X-20 Y40 Z50\nZ-5\nG91 G28 Z0\nG90\nG0 X50\nG43 H1 Z-5\nG0 Z50";
        Assert.Contains(9, RapidLines(Mill(body)));
    }

    [Fact]
    public void DescidaNaCavidadeJaAbertaNaoAcusa()
    {
        const string pocket = "G0 X30 Y40 Z5\nG1 Z-5 F100\nX70\nG0 Z50\nG91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z-5\nG1 X60\nG0 Z50";
        Assert.Empty(RapidLines(Mill(pocket)));
    }

    [Fact]
    public void DescidaSemMovimentoDepoisTambemAcusa()
    {
        Assert.Equal([7], RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z-5.")));
        Assert.Equal([7], RapidLines(Mill("G91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z-5.\nG91 G28 Z0")));
    }

    [Fact]
    public void PosicaoDesconhecidaNaoViraAlarmeFalso()
    {
        // X e Y na referência da máquina, ou Z em incremental: não dá para saber onde a ferramenta chega
        Assert.DoesNotContain(8, RapidLines(Mill("G0 X50 Y40 Z50\nG91 G28 Z0\nG28 X0 Y0\nG90\nG43 H1 Z-5.\nG0 Z50")));
        Assert.DoesNotContain(6, RapidLines(Mill("G0 X50 Y40 Z5\nG91 G28 Z0\nG0 Z-10\nG90 G0 Z50")));
    }

    [Fact]
    public void PrimeiroMovimentoDoProgramaDentroDoBrutoAcusa()
    {
        Assert.Equal([4], RapidLines(Mill("G0 X50 Y40 Z-5\nG1 X80 F500\nG0 Z50")));
        Assert.Empty(RapidLines(Mill("G0 X50 Y40 Z5\nG1 Z-5 F500\nG0 Z50")));
        Assert.Equal([5], RapidLines("(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG0 X30 Z-20\nG0 X60\nG0 Z5\nM30"));
        Assert.Empty(RapidLines("(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG0 X60 Z-20\nG0 Z5\nM30"));
    }

    [Fact]
    public void CicloLogoDepoisDoG28FuraEConfereOPlanoR()
    {
        const string cycle = "G91 G28 Z0\nG90\nG98 G81 X20 Y40 Z-12 R{0} F100\nX60\nG80\nG0 Z50";
        Assert.Empty(RapidLines(Mill(cycle.Replace("{0}", "2"))));
        Assert.Equal([6, 7], RapidLines(Mill(cycle.Replace("{0}", "-3"))));

        string program = Mill(cycle.Replace("{0}", "2"));
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, AsCode);
        Assert.Equal(2, analysis.ToolPath.Moves.Count(m => !m.IsRapid && m.End.Z < -11.9)); // os dois furos
    }

    [Theory]
    [InlineData(CamDialect.Fanuc, 1, 50)]
    [InlineData(CamDialect.Fanuc, 1, 3)]
    [InlineData(CamDialect.Fanuc, 2, 50)]
    [InlineData(CamDialect.Siemens, 1, 50)]
    [InlineData(CamDialect.Siemens, 1, 3)]
    [InlineData(CamDialect.Siemens, 2, 50)]
    public void ValidarNaoDizOkComABrocaEntrandoEmRapido(CamDialect dialect, int holes, double safe)
    {
        Assert.Contains(Rapids(dialect, holes, safe, stockTop: 5), w => w.Level == CamWarningLevel.Grave);
        Assert.DoesNotContain(Rapids(dialect, holes, safe, stockTop: 5), w => w.Level == CamWarningLevel.Ok);
        // o mesmo trabalho com o topo do bruto em Z0 está certo
        Assert.Equal(CamWarningLevel.Ok, Assert.Single(Rapids(dialect, holes, safe, stockTop: 0)).Level);
    }

    private static List<CamWarning> Rapids(CamDialect dialect, int holes, double safe, double stockTop)
    {
        var job = new CamJob { Name = "RAPIDO", Dialect = dialect, ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy, PartHeight = 20, Coolant = false };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 60));
        job.Contours.Add(Contour.Circle(new Point2(15, 15), 4));
        job.Contours.Add(Contour.Circle(new Point2(45, 45), 4));
        job.SetStock(null, new JobStockShape(StockShapeKind.Margins) { XMinus = 0, XPlus = 0, YMinus = 0, YPlus = 0, ZTop = stockTop, ZBottom = 0 });
        job.Operations.Add(CamJobInfo.NewOperation(JobOpKind.Drilling, ContourSide.Inside, 1, new CamTool(2, 8, 1000, 100, 100, "BROCA D8")) with
        {
            Levels = new CamLevels(safe, 2, 0, -10, 5), ContourIndices = [.. Enumerable.Range(1, holes)],
        });
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, null);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, timeline, null);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        IReadOnlyList<int>? lines = CamJobValidation.RapidsInStock(build.Program, dialect);
        Assert.NotNull(lines);
        return [.. CamWarnings.List(new CamWarningInput(job, build) { States = timeline.States, RapidsInStock = lines }).Where(w => w.Text.Contains("G00", StringComparison.Ordinal))];
    }
}
