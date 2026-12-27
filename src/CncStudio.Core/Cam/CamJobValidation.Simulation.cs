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
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, settings);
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

        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        parts.Simulation.RunToEnd();
        return [.. parts.Simulation.RapidCollisions.Select(parts.Simulation.RapidCollisionLine).Distinct()];
    }
}
