using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Parsing;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>AVISOS-01: a F1 não abre com avisos falsos (G28 só informa; G00 abaixo de Z0 fora do bruto não avisa).</summary>
public class Avisos01Tests
{
    [Fact]
    public void G28SoInformaENaoContaComoAviso()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze("G90 G54\nG91 G28 Z0\nG90\nG0 X10 Y0 Z5", Dialect.Fanuc);

        ParseDiagnostic d = Assert.Single(a.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Info, d.Severity);
        Assert.Equal(2, d.LineNumber);
        Assert.Equal(0, a.WarningCount);
        Assert.Equal(0, a.ErrorCount);
        Assert.Equal(1, a.InfoCount);
    }

    [Fact]
    public void G00AbaixoDeZ0ForaDoBrutoNaoAvisa()
    {
        // bruto 100 × 100 centrado; o G00 em Z-5 anda em Y60, fora dele (fresa D10: 5 mm de folga)
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y60 Z5
            G0 Z-5
            G0 X20
            G1 Y40 F500
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        Assert.DoesNotContain(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void G00AbaixoDeZ0SobreOBrutoContinuaAvisando()
    {
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y60 Z5
            G0 Z-5
            G0 Y20
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        ParseDiagnostic d = Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
        Assert.Equal(5, d.LineNumber);
    }

    [Fact]
    public void G00AbaixoDeZ0RaspandoABordaComORaioAvisa()
    {
        // Y54 com fresa D10: a borda da fresa fica em Y49, dentro do bruto (até Y50)
        const string program = """
            (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
            T1 M6 (FRESA D10)
            G0 X0 Y54 Z5
            G0 Z-5
            G0 X20
            """;

        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);

        Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void SemBrutoNoComentarioAvisaComoAntes()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze("G0 X0 Y60 Z5\nG0 Z-5\nG0 X20", Dialect.Fanuc);

        Assert.Single(a.Diagnostics, d => d.Message == MachineExecutor.RapidBelowZeroMessage);
    }

    [Fact]
    public void F1AbreSemAvisos()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(F1Part.Read("F1.nc"), Dialect.Fanuc);

        Assert.Equal(0, a.ErrorCount);
        Assert.Equal(0, a.WarningCount);
        Assert.Equal(7, a.InfoCount); // CAM-DESBASTE-ENTRADAS-01: a op. 7 usa a mesma T2 da 6 e da 8 (eram 9); os G91 G28 Z0 das trocas de ferramenta
    }

    // ── S4: a simulação do torno pega do cabeçalho os T que o setup não tem (igual no .exe e na web) ──

    [Fact]
    public void T1SemSetupRecebeBedameRoscaEBarraDoCabecalho()
    {
        MachiningSetup sim = SetupBinding.ProgramFirst(null, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty);

        SetupTool t8 = Assert.Single(sim.Tools, t => t.Number == 8);
        // TORNO-BEDAME-FACE-01 (autorizado pelo Igor em 09/12): o T8 da T1 passou a ser bedame de face
        Assert.Equal(ToolKind.PartFace, t8.Kind);
        Assert.Equal(3, t8.InsertWidth);
        Assert.Equal(ToolKind.ThreadExternal, Assert.Single(sim.Tools, t => t.Number == 4).Kind);
        Assert.Equal(ToolKind.TurnInternal, Assert.Single(sim.Tools, t => t.Number == 7).Kind);
        Assert.Equal(0.8, Assert.Single(sim.Tools, t => t.Number == 1).CornerRadius, 6);
        Assert.DoesNotContain(sim.Tools, t => t.Number is 5 or 6); // brocas: o corte vem do diâmetro da análise
    }

    [Fact]
    public void FerramentaDoSetupMandaSobreOCabecalho()
    {
        var own = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.TurnExternal, Number = 8, CornerRadius = 0.4 }] };

        MachiningSetup sim = SetupBinding.ProgramFirst(own, MachineKind.Lathe, T1Part.Read("T1.nc"), Bounds3.Empty);

        Assert.Equal(ToolKind.TurnExternal, Assert.Single(sim.Tools, t => t.Number == 8).Kind);
    }

    [Fact]
    public void T1SimuladaPeloProgramaNaoAchaG00NoMaterial()
    {
        // TORNO-BEDAME-FACE-01 (autorizado pelo Igor em 09/12): antes o T8 era bedame externo (lâmina radial para −Z) e a descida
        // G00 X27. Z2. encostava na face. Com o bedame de face, a lâmina é paralela a Z e a T1 simula sem rápido no material.
        string program = T1Part.Read("T1.nc");
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);
        MachiningSetup sim = SetupBinding.ProgramFirst(null, a.ToolPath.Machine, program, a.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(a, sim, program);
        parts.Simulation.RunToEnd();

        Assert.Empty(parts.Simulation.RapidCollisions);
    }

    [Fact]
    public void T1ComBedameRadialNoCanalDeFaceUsaOSetupSalvo()
    {
        // o setup salvo manda: o T8 cadastrado como bedame externo vale na simulação. CODE-TORNO-02 (autorizado pelo Igor em 14/12):
        // o zero do bedame passou para o canto do lado da placa e o inserto fica de Z a Z + 3; na descida G00 X27. Z2. ele fica
        // todo fora da face (Z2 a Z5) e o G00 deixou de bater
        string program = T1Part.Read("T1.nc");
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);
        var own = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.PartExternal, Number = 8, InsertWidth = 3 }] };
        MachiningSetup sim = SetupBinding.ProgramFirst(own, a.ToolPath.Machine, program, a.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(a, sim, program);
        parts.Simulation.RunToEnd();

        Assert.Equal(ToolKind.PartExternal, Assert.Single(sim.Tools, t => t.Number == 8).Kind);
        Assert.Empty(parts.Simulation.RapidCollisions);
    }
}
