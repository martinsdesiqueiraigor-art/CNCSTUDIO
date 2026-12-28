using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CONFERIDOR-01, PR 2: o conferidor num programa aberto no Code.</summary>
public class Conferidor01CodeTests
{
    private static (ProgramAnalysis Analysis, PathReport Report) Check(string program, Dialect dialect = Dialect.Fanuc) // partida desconhecida, como no app
    {
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, dialect, MachineSettings.Default with { StartUnknown = true });
        MachiningSetup setup = ProgramTools.ForSimulation(null, analysis.ToolPath.Machine, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts? parts = SimulationFactory.UsesVoxels(analysis.ToolPath, setup) ? null : SimulationFactory.Create(analysis, setup, program);
        return (analysis, PathCheck.Program(analysis.ToolPath, parts, PathCheck.ToolsOf(setup, program), PathCheck.StockGiven(null, analysis.ToolPath.Machine, program)));
    }

    private static string Slot(string rapid, string tool = "(FERRAMENTA T1 TOPO D10)") => string.Join("\n",
        ["%", "O1", "(BRUTO 100 X 60 X 20 EM X-50 Y-30 Z-20)", tool, "G21 G17 G90 G94 G54", "T1 M6", "S6000 M3", "G0 X-60. Y0.", "G43 H1 Z5.", "G1 Z-4. F300", "G1 X-10. F1200", rapid, "G0 Z5.", "M30", "%"]);

    [Fact]
    public void Rapido_no_material_vira_erro_na_linha_dele_e_nao_aparece_duas_vezes()
    {
        (ProgramAnalysis analysis, PathReport report) = Check(Slot("G0 X30."));
        PathFinding found = Assert.Single(report[PathQuestion.Rapid]!.Findings);
        Assert.Equal((12, true), (found.Line, found.Grave));
        Assert.Contains(analysis.Diagnostics, d => d.LineNumber == 12 && d.Message == MachineExecutor.RapidBelowZeroMessage);
        ParseDiagnostic onLine = Assert.Single(PathProblems.Merge(analysis.Diagnostics, report), d => d.LineNumber == 12);
        Assert.Equal((DiagnosticSeverity.Error, "G00 entra no material"), (onLine.Severity, onLine.Message));
        Assert.StartsWith("Suba até sair", DiagnosticAdvice.For(onLine.Message, onLine.Severity));
        Assert.Equal(["Grave rápido", "Ok descida a prumo", "NotChecked não conferidos: peça, porta, fixação"], PathProblems.Brief(report).Select(b => $"{b.Level} {b.Text}"));
    }

    [Fact]
    public void Programa_certo_nao_acusa_nada_e_mantem_a_lista_da_analise()
    {
        (ProgramAnalysis analysis, PathReport report) = Check(Slot("G1 X30."));
        Assert.Equal(PathState.Clear, report[PathQuestion.Rapid]!.State);
        Assert.Same(analysis.Diagnostics, PathProblems.Merge(analysis.Diagnostics, report));
        Assert.Same(analysis.Diagnostics, PathProblems.Merge(analysis.Diagnostics, null));
    }

    [Fact]
    public void Descida_a_prumo_avisa_a_fresa_poupa_a_broca_e_sem_tipo_nao_e_conferida()
    {
        string Plunge(string tool) => Slot("G1 X30.", tool).Replace("G0 X-60. Y0.", "G0 X0. Y0.");
        PathFinding found = Assert.Single(Check(Plunge("(FERRAMENTA T1 TOPO D10)")).Report[PathQuestion.Plunge]!.Findings);
        Assert.Equal(("Desce 4 mm a prumo em material cheio", 10, false), (found.Text, found.Line, found.Grave));
        Assert.Equal(PathState.Clear, Check(Plunge("(FERRAMENTA T1 BROCA D10 ANG118)")).Report[PathQuestion.Plunge]!.State);
        PathAnswer unknown = Check(Plunge("(SEM FERRAMENTA)")).Report[PathQuestion.Plunge]!;
        Assert.Equal((PathState.NotChecked, "Descida a prumo: não conferida (T1: o programa e o Setup não dizem o tipo da ferramenta)"), (unknown.State, unknown.Unchecked));
    }

    [Fact]
    public void Bruto_sem_posicao_so_e_grave_abaixo_de_Z0()
    {
        // sem posição escrita: abaixo de Z0 continua erro
        string deduced = Slot("G0 X30.").Replace(" EM X-50 Y-30 Z-20", "");
        Assert.True(Assert.Single(Check(deduced).Report[PathQuestion.Rapid]!.Findings).Grave);
        Assert.StartsWith("Descida a prumo: não conferida (o programa não diz onde o bruto está", Check(deduced).Report[PathQuestion.Plunge]!.Unchecked);

        // Z0 na base ou no topo? O programa não diz: aviso, não erro
        string high = deduced.Replace("G1 Z-4.", "G1 Z15.").Replace("G1 X-10.", "G1 X10.").Replace("G0 X-60.", "G0 X-60. Z30.").Replace("H1 Z5.", "H1 Z30.").Replace("G0 Z5.", "G0 Z30.");
        PathFinding found = Assert.Single(Check(high).Report[PathQuestion.Rapid]!.Findings);
        Assert.Equal(("G00 pode entrar no material: confira o bruto", false), (found.Text, found.Grave));
        Assert.StartsWith("O programa não diz onde", DiagnosticAdvice.For(found.Text, DiagnosticSeverity.Warning));

        // a mesma posição informada: erro
        Assert.True(Assert.Single(Check(high.Replace("X 20)", "X 20 EM X-50 Y-30 Z0)")).Report[PathQuestion.Rapid]!.Findings).Grave);

        var own = new MachiningSetup { Stock = new SetupStock { Kind = SetupStockKind.Prism, Width = 100, Depth = 60, Height = 20 } };
        Assert.True(PathCheck.StockGiven(own, MachineKind.Mill, "G0 X0"));
        Assert.False(PathCheck.StockGiven(own, MachineKind.Mill, deduced)); // o do programa vale por cima do Setup
        Assert.False(PathCheck.StockGiven(null, MachineKind.Mill, "G0 X0"));
    }

    [Fact]
    public void Sem_material_simulado_nada_fica_conferido()
    {
        (ProgramAnalysis analysis, _) = Check(Slot("G0 X30."));
        PathReport report = PathCheck.Program(analysis.ToolPath, null, _ => null);
        Assert.All(report.Answers, a => Assert.Equal(PathState.NotChecked, a.State));
        Assert.Equal(["não conferidos: rápido, peça, descida a prumo, porta, fixação"], PathProblems.Brief(report).Select(b => b.Text));
    }

    [Theory]
    [InlineData("F1/F1.nc", 0)] // CAM-DESBASTE-ENTRADAS-01: o acabamento da calota não desce mais a prumo (era 1)
    [InlineData("T1/T1.nc", null)]
    public void Pecas_de_teste_sem_erro_e_com_as_descidas_que_o_CAM_ja_mostra(string file, int? plunges)
    {
        PathReport report = Check(File.ReadAllText(Path.Combine(PecasTeste.F1Part.PathOf(".."), file))).Report;
        Assert.Equal(PathState.Clear, report[PathQuestion.Rapid]!.State);
        Assert.Equal(plunges, report[PathQuestion.Plunge]?.Findings.Count);
        if (plunges > 0)
        {
            Assert.Equal("não conferidos: peça, descida a prumo em parte, porta, fixação", PathProblems.Brief(report)[^1].Text); // a fresa-V não tem forma na simulação
        }
    }
}
