using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

public static partial class CamJobValidation
{
    /// <summary>
    /// FRESA-VALIDAR-01 S2: simula o programa gerado como o Code faz ao abrir o programa sozinho (bruto pelo comentário, ferramentas
    /// pelo cabeçalho) e devolve as linhas dos G00 que entram no material. Null quando não dá para conferir: programa sem bruto, ou
    /// peça girada/bruto deitado (voxels, que não acusam o G00).
    /// </summary>
    public static IReadOnlyList<int>? RapidsInStock(string program, CamDialect dialect = CamDialect.Fanuc)
    {
        ArgumentNullException.ThrowIfNull(program);
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true };
        if (Simulate(program, ProgramAnalyzer.Analyze(program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, settings)) is not { } parts)
        {
            return null;
        }

        parts.Simulation.RunToEnd();
        return RapidLines(parts.Simulation);
    }

    /// <summary>Linhas dos G00 que já entraram no material nesta simulação.</summary>
    internal static IReadOnlyList<int> RapidLines(IMaterialSimulation simulation) => [.. simulation.RapidCollisions.Select(simulation.RapidCollisionLine).Distinct()];

    /// <summary>A simulação do programa no começo, com o bruto e as ferramentas do cabeçalho dele; null quando não dá para conferir.</summary>
    internal static MaterialSimulationParts? Simulate(string program, ProgramAnalysis analysis)
    {
        ToolPath path = analysis.ToolPath;
        if (path.Moves.Count == 0 || ProgramStock.Read(program, MachineKind.Mill, path.CuttingBounds) is null)
        {
            return null;
        }

        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Mill, program, path.CuttingBounds);
        if (SimulationFactory.UsesVoxels(path, setup))
        {
            return null;
        }

        // SIM-UNICA-01: a forma de cada ferramenta é a do cabeçalho, como o Code lê (antes tudo cortava como fresa de topo)
        return SimulationFactory.Create(analysis, setup, program, fromPackage: CamHandoffCode.PackageProfiles(CamHandoffProgram.Read(program)));
    }
}
