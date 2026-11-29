using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>TESTE-T1-01: o programa da T1 aberto como o Code abre (pacote pelos comentários, barra no setup) e simulado até o fim.</summary>
internal sealed record T1Sim(CamHandoff Package, MachiningSetup Setup, ProgramAnalysis Analysis, TurningSimulator Simulator, IReadOnlyList<string> RapidNotes)
{
    /// <summary>Simula com o pacote dado (o .casillas-cam que o CAM grava junto) ou, sem ele, com o que o programa traz nos comentários.</summary>
    public static T1Sim Run(string program, CamHandoff? package = null)
    {
        CamHandoff p = package ?? CamHandoffProgram.Read(program) ?? throw new InvalidOperationException("o programa não traz o pacote do CAM");
        var setup = new MachiningSetup();
        if (!CamHandoffCode.FillStock(setup, p, program))
        {
            throw new InvalidOperationException("o pacote não trouxe a barra");
        }

        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        var sim = (TurningSimulator)parts.Simulation;
        sim.RunToEnd();
        IReadOnlyList<Move> moves = analysis.ToolPath.Moves;
        List<string> notes = [.. sim.RapidCollisions.Select(i => $"rápido no material: linha {moves[i].LineNumber}, T{moves[i].Tool}")];
        return new T1Sim(p, setup, analysis, sim, notes);
    }
}
