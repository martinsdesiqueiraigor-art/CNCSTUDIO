using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CODE-TORNO-01: simulador do torno pela forma da pastilha.</summary>
public class CodeTorno01Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>VCMT 35° (suporte SVJCR, κ 93°): torneia Ø40 até Z-10 e mergulha a 90° até Ø20; a aresta de trás sobe a ~52° e corta o Ø40 atrás.</summary>
    internal const string VcmtPlunge = """
        %
        O9001 (TESTE ARESTA DE TRAS)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        G54
        (BRUTO D44 X 40 EM Z0)
        (FERRAMENTA T2 DESBASTE-EXTERNO VCMT160404 R0.4 DIR REF PONTA SUP SVJCR2525M16)
        G00 X60. Z5.
        T0202
        G96 S200 M3
        G00 X40. Z2.
        G01 Z-10. F0.2
        G01 X20.
        G01 Z-20.
        G00 X60.
        Z5.
        M30
        %
        """;

    internal static (TurningSimulator Sim, TurningStock Bar, ProgramAnalysis Analysis) Simulate(string program, bool withInsert)
    {
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        TurningStock bar = SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath);
        var sim = new TurningSimulator(bar, analysis.ToolPath.Moves, analysis.ToolDiameterOf, t => LatheToolShape.CutOf(setup.ToolOf(t)),
            withInsert ? t => LatheToolShape.CuttingInsert(setup.ToolOf(t)) : null);
        sim.RunToEnd();
        return (sim, bar, analysis);
    }

    private static int SliceAt(TurningStock bar, double z) => (int)((z - bar.MinZ) / bar.SliceLength);

    [Fact]
    public void T1_pela_pastilha_fica_igual_a_de_hoje()
    {
        string program = T1Part.Read("T1.nc");
        var (_, before, _) = Simulate(program, withInsert: false);
        var (sim, after, _) = Simulate(program, withInsert: true);
        double worst = 0;
        for (int i = 0; i < before.Slices; i++)
        {
            worst = Math.Max(worst, Math.Max(Math.Abs(before.Outer[i] - after.Outer[i]), Math.Abs(before.Inner[i] - after.Inner[i])));
        }

        output.WriteLine($"maior diferença por fatia: {worst:0.####} mm");
        Assert.Empty(sim.RapidCollisions);
        Assert.True(worst <= 0.01, $"a pastilha mudou a T1 em {worst:0.###} mm");
    }

    [Fact]
    public void A_fabrica_do_simulador_corta_pela_pastilha()
    {
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(VcmtPlunge, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, VcmtPlunge, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, VcmtPlunge);
        parts.Simulation.RunToEnd();
        TurningStock bar = parts.Bar!;
        Assert.True(bar.Outer[SliceAt(bar, -6)] < 19.5f);
    }

    [Fact]
    public void Mergulho_a_90_com_VCMT_corta_com_a_aresta_de_tras()
    {
        var (_, before, _) = Simulate(VcmtPlunge, withInsert: false);
        var (_, after, _) = Simulate(VcmtPlunge, withInsert: true);
        // atrás do mergulho a aresta de trás (52°) desce o Ø40: em Z-6, r ≈ 10 + 4 × tan 52° ≈ 15,1
        int i = SliceAt(after, -6);
        output.WriteLine($"Z-6: pela ponta r{before.Outer[i]:0.###}, pela pastilha r{after.Outer[i]:0.###}");
        Assert.Equal(20, before.Outer[i], 2);
        Assert.InRange(after.Outer[i], 14.8f, 15.5f);
        // longe dela (Z-1), o Ø40 continua
        Assert.Equal(20, after.Outer[SliceAt(after, -1)], 2);
    }

    [Fact]
    public void Ferramenta_sem_cadastro_corta_pela_ponta()
    {
        Assert.Null(LatheToolShape.CuttingInsert(null));
        Assert.Null(LatheToolShape.CuttingInsert(new SetupTool { Number = 3, Kind = ToolKind.PartExternal, InsertWidth = 3 }));
    }

    [Fact]
    public void Tempo_da_T1_pela_pastilha()
    {
        string program = T1Part.Read("T1.nc");
        Simulate(program, false);
        Simulate(program, true); // aquece
        var w = System.Diagnostics.Stopwatch.StartNew();
        Simulate(program, false);
        double plain = w.Elapsed.TotalMilliseconds;
        w.Restart();
        Simulate(program, true);
        double insert = w.Elapsed.TotalMilliseconds;
        output.WriteLine($"T1: ponta {plain:0} ms, pastilha {insert:0} ms ({insert / plain:0.00}×)");
    }
}
