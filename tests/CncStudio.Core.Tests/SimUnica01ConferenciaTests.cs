using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>SIM-UNICA-01, fatia 4: o conferidor com a peça girada, no Code e no CAM. Dúvida no centro nunca vira "conferido".</summary>
public class SimUnica01ConferenciaTests
{
    /// <summary>A conferência do Code, com as mesmas chamadas da janela do Windows.</summary>
    internal static (ProgramAnalysis Analysis, PathReport Report, MaterialSimulationParts Parts) Code(string program, MachineProfile? profile = null, Dialect dialect = Dialect.Fanuc)
    {
        ProgramAnalysis analysis = ProgramAnalyzer.AnalyzeTurned(program, dialect, MachineSettings.Default with { StartUnknown = true }, profile);
        MachiningSetup setup = ProgramTools.ForSimulation(null, analysis.ToolPath.Machine, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program, fromPackage: CamHandoffCode.PackageProfiles(CamHandoffProgram.Read(program)));
        return (analysis, PathCheck.Program(analysis.ToolPath, parts, PathCheck.ToolsOf(setup, program),
            PathCheck.StockGiven(null, analysis.ToolPath.Machine, program), analysis.Rotary), parts);
    }

    private static string[] Lines(string program, PathReport report) => [.. report[PathQuestion.Rapid]!.Findings.Select(f => program.Split('\n')[f.Line!.Value - 1])];

    private static string Without4O(string program) => string.Join('\n', program.Split('\n').Where(l => !l.StartsWith("(4O EIXO", StringComparison.Ordinal)));

    private static readonly string Side = F1Part.Read("F1-lateral.nc");

    // a broca fica dentro da peça antes de a mesa girar (programa que desce e só depois gira, como o CAM fazia antes do CAM-LOTE-B1)
    private static readonly string Low = Side.Replace("G0 B-90.\nG0 X0. Y20.\nG43 H7 Z60.\nM8", "G0 X0. Y20.\nG43 H7 Z20.\nM8\nG0 B-90.", StringComparison.Ordinal);

    [Fact]
    public void Code_confere_o_giro_e_acusa_a_linha_que_bate()
    {
        PathReport good = Code(Side).Report;
        Assert.Equal(PathState.Clear, good[PathQuestion.Rapid]!.State);
        Assert.StartsWith("Giro da peça: não conferido (mesa", good[PathQuestion.Rotary]!.Unchecked, StringComparison.Ordinal);
        Assert.Contains("giro", PathProblems.Brief(good)[^1].Text, StringComparison.Ordinal);

        (ProgramAnalysis analysis, PathReport bad, _) = Code(Low);
        Assert.Contains("G0 B-90.", Lines(Low, bad));
        Assert.All(bad[PathQuestion.Rapid]!.Findings, f => Assert.True(f.Grave));
        Assert.Contains(PathProblems.Merge(analysis.Diagnostics, bad), d => d.Severity == DiagnosticSeverity.Error && d.Message == "G00 entra no material");
    }

    [Fact]
    public void Centro_suposto_nunca_da_conferido_e_o_que_bate_e_aviso()
    {
        PathAnswer none = Code(Without4O(Side)).Report[PathQuestion.Rapid]!;
        Assert.NotEqual(PathState.Clear, none.State);
        Assert.Equal("G00 no material: não conferido (o programa não diz onde fica o centro do 4º eixo)", none.Unchecked);
        Assert.All(none.Findings, f => Assert.False(f.Grave));

        PathReport low = Code(Without4O(Low)).Report;
        Assert.NotEmpty(low[PathQuestion.Rapid]!.Findings);
        Assert.All(low[PathQuestion.Rapid]!.Findings, f => Assert.Equal(("G00 pode entrar no material: confira o centro do 4º eixo", false), (f.Text, f.Grave)));
        Assert.Contains("4O EIXO", DiagnosticAdvice.For(low[PathQuestion.Rapid]!.Findings[0].Text, DiagnosticSeverity.Warning), StringComparison.Ordinal);
    }

    [Fact]
    public void Centro_do_perfil_diferente_do_programa_fica_nao_conferido_e_a_batida_e_erro()
    {
        MachineProfile other = F1Part.SideMachine();
        other.Axes[0].PivotZ = -30;
        PathAnswer good = Code(Side, other).Report[PathQuestion.Rapid]!;
        Assert.Equal((PathState.NotChecked, 0), (good.State, good.Findings.Count));
        Assert.Contains("centros diferentes", good.Unchecked, StringComparison.Ordinal);
        PathAnswer bad = Code(Low, other).Report[PathQuestion.Rapid]!;
        Assert.NotNull(bad.Unchecked);
        Assert.Contains(bad.Findings, f => f.Grave);
    }

    [Fact]
    public void Eixo_no_cabecote_fica_nao_conferido()
    {
        MachineProfile head = F1Part.SideMachine();
        head.Axes[0].Carrier = RotaryCarrier.Head;
        Assert.Equal(PathState.NotChecked, Code(Without4O(Low), head).Report[PathQuestion.Rapid]!.State);
    }

    [Fact]
    public void Descida_a_prumo_e_conferida_sem_giro_e_dita_com_a_peca_girada()
    {
        const string program = "(4O EIXO B NA MESA CENTRO X0 Z-25)\n(BRUTO 100 X 60 X 40 EM X-50 Y-30 Z-40)\n(FERRAMENTA T1 TOPO D10)\nG21 G90 G54 G17\nT1 M6\nS3000 M3\n"
            + "G0 X0 Y0 Z80.\nG0 Z5.\nG1 Z-4. F200.\nG0 Z80.\nG0 B90.\nG0 Z27.\nG1 Z20. F200.\nG0 Z80.\nG0 B0.\nM30\n";
        PathAnswer plunge = Code(program).Report[PathQuestion.Plunge]!;
        PathFinding found = Assert.Single(plunge.Findings);
        Assert.Equal(9, found.Line);
        Assert.Equal("Descida a prumo: não conferida (peça girada)", plunge.Unchecked);
    }

    [Fact]
    public void CAM_confere_o_giro_e_a_aproximacao_dentro_da_peca_trava_o_gerar()
    {
        (PathReport Report, JobBuild Build, CamGate Gate) Check(double face, MachineProfile? machine)
        {
            CamJob job = F1Part.SideJob();
            job.Operations[0] = job.Operations[0] with { Face = new RotaryFaceSpec("B", -90, face) };
            ToolBank bank = F1Part.Bank();
            CamStockTimeline timeline = CamStockTimeline.Compute(job, machine, bank);
            JobBuild build = CamJobBuilder.BuildFrom(job, machine, timeline, bank);
            Assert.True(build.Ok);
            PathReport report = PathCheck.Run(job, build, machine, bank, timeline, null);
            IReadOnlyList<CamWarning> list = CamWarnings.List(new CamWarningInput(job, build) { Machine = machine, Bank = bank, States = timeline.States, Path = report });
            return (report, build, CamGate.Of(list, false, false, 2));
        }

        (PathReport good, _, CamGate open) = Check(60, F1Part.SideMachine());
        Assert.Equal(PathState.Clear, good[PathQuestion.Rapid]!.State);
        Assert.False(open.NeedsRelease);
        Assert.Contains("mesa, fixação, porta e cabeçote", good[PathQuestion.Rotary]!.Unchecked, StringComparison.Ordinal);

        (PathReport bad, _, CamGate locked) = Check(40, F1Part.SideMachine()); // a face X+ fica a 60 mm do centro, não a 40
        Assert.Contains(bad[PathQuestion.Rapid]!.Findings, f => f.Grave && f.Operation == 0);
        Assert.True(locked.NeedsRelease);
    }

    [Fact]
    public void Programa_que_gira_sem_dizer_o_centro_nao_conta_como_conferido()
    {
        Assert.Empty(CamJobValidation.RapidsInStock(Side)!);
        Assert.NotEmpty(CamJobValidation.RapidsInStock(Low)!);
        Assert.Null(CamJobValidation.RapidsInStock(Without4O(Side)));
    }
}
