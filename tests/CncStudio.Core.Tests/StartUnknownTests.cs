using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>SIM-INICIO-01: posição inicial desconhecida (Code web) — a ferramenta aparece no primeiro ponto programado.</summary>
public class StartUnknownTests
{
    private const string Lathe = "G21 G18 G40 G99\nT0101\nG00 X52. Z2.\nG01 Z-10. F0.2\nG00 X100. Z100.";

    private static ToolPath Run(string program, MachineSettings settings) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, Dialect.Fanuc), settings);

    [Fact]
    public void TornoComInicioDesconhecidoComecaNoPrimeiroPontoForaDaPeca()
    {
        ToolPath path = Run(Lathe, MachineSettings.Default with { Machine = MachineKind.Lathe, StartUnknown = true });

        Move first = path.Moves[0];
        Assert.Equal(first.End, first.Start);
        Assert.Equal(26, first.Start.X, 6); // X52 em diâmetro = raio 26, fora da barra
        Assert.Equal(2, first.Start.Z, 6);
        Assert.Equal(first.End, path.Moves[1].Start); // o resto do programa não muda
    }

    [Fact]
    public void SemAOpcaoContinuaSaindoDoZeroDaPeca()
    {
        ToolPath path = Run(Lathe, MachineSettings.Default with { Machine = MachineKind.Lathe });

        Assert.Equal(Point3.Origin, path.Moves[0].Start);
    }

    [Fact]
    public void MesmaQuantidadeDeMovimentosEMesmasLinhas()
    {
        ToolPath known = Run(Lathe, MachineSettings.Default with { Machine = MachineKind.Lathe });
        ToolPath unknown = Run(Lathe, MachineSettings.Default with { Machine = MachineKind.Lathe, StartUnknown = true });

        Assert.Equal(known.Moves.Select(m => m.LineNumber), unknown.Moves.Select(m => m.LineNumber));
        Assert.Equal(known.Moves.Select(m => m.End), unknown.Moves.Select(m => m.End));
    }

    [Fact]
    public void SimuladorDoTornoComecaComAFerramentaNoPrimeiroPonto()
    {
        var settings = MachineSettings.Default with { Machine = MachineKind.Lathe, StartUnknown = true };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(Lathe, Dialect.Fanuc, settings);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, new MachiningSetup(), Lathe);

        Assert.Equal(new Point3(26, 0, 2), parts.Simulation.ToolPosition);
    }

    [Fact]
    public void FresaComInicioDesconhecidoNaoTracaDoZero()
    {
        ToolPath path = Run("G90 G00 X-8. Y4. Z5.\nG01 Z-1. F300", MachineSettings.Default with { StartUnknown = true });

        Assert.Equal(new Point3(-8, 4, 5), path.Moves[0].Start);
        Assert.Equal(0, path.Moves[0].Length, 9);
    }

    [Fact]
    public void ArcoComoPrimeiroMovimentoNaoMuda()
    {
        const string program = "G90 G17 G02 X20. Y0 I10. J0 F100";
        ToolPath known = Run(program, MachineSettings.Default);
        ToolPath unknown = Run(program, MachineSettings.Default with { StartUnknown = true });

        Assert.Equal(known.Moves[0], unknown.Moves[0]);
    }
}
