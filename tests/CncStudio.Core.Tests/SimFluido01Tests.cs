using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using CncStudio.Core.Trajectory;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>
/// SIM-FLUIDO-01: relógio pelo tempo de máquina (<see cref="MoveTiming"/>), pontos de retorno que também
/// servem para saltar para a frente (fim do programa incluído) e volta do material que só marca o que mudou.
/// </summary>
public class SimFluido01Tests
{
    private static ProgramAnalysis Analyze(string text)
    {
        ProgramAnalysis first = ProgramAnalyzer.Analyze(text, Dialect.Fanuc, MachineSettings.Default with { StartUnknown = true });
        MachiningSetup setup = SetupBinding.ProgramFirst(new MachiningSetup(), first.ToolPath.Machine, text, first.ToolPath.CuttingBounds);
        return ProgramAnalyzer.Analyze(text, Dialect.Fanuc, setup.ApplyTo(MachineSettings.Default) with { StartUnknown = true });
    }

    private static MaterialSimulationParts Parts(string text, out ProgramAnalysis analysis)
    {
        analysis = Analyze(text);
        MachiningSetup setup = SetupBinding.ProgramFirst(new MachiningSetup(), analysis.ToolPath.Machine, text, analysis.ToolPath.CuttingBounds);
        return SimulationFactory.Create(analysis, setup, text, SimulationFactory.PhoneCells);
    }

    [Theory]
    [InlineData("F1")]
    [InlineData("T1")]
    public void Total_time_is_the_estimated_time(string part)
    {
        string text = part == "F1" ? F1Part.Read("F1.nc") : T1Part.Read("T1.nc");
        ProgramAnalysis a = Analyze(text);
        Assert.Equal(0, a.Statistics.MovesWithoutFeed);

        MoveTiming timing = MoveTiming.Build(a.ToolPath, a.Statistics.RapidRate);

        Assert.Equal(a.Statistics.TotalTime.TotalSeconds, timing.Total, 3);
    }

    [Fact]
    public void Long_move_lasts_longer_than_short_move_and_dwell_counts()
    {
        const string text = "O1\nG21 G90 G94 G17\nT1 M6\nG0 X0 Y0 Z5\nG1 Z0 F600\nG1 X0.5\nG4 P2000\nG1 X200.5\nM30\n";
        ProgramAnalysis a = Analyze(text);
        MoveTiming timing = MoveTiming.Build(a.ToolPath, a.Statistics.RapidRate);
        IReadOnlyList<Move> moves = a.ToolPath.Moves;
        int shortMove = moves.ToList().FindIndex(m => Math.Abs(m.Length - 0.5) < 1e-6);
        int longMove = moves.ToList().FindIndex(m => Math.Abs(m.Length - 200) < 1e-6);

        Assert.Equal(0.05, timing.EndOf(shortMove) - timing.StartOf(shortMove), 6); // 0,5 mm a 600 mm/min
        Assert.Equal(20, timing.EndOf(longMove) - timing.StartOf(longMove), 6);    // 200 mm a 600 mm/min
        Assert.Equal(2, timing.StartOf(longMove) - timing.EndOf(shortMove), 6);    // G4 P2000 = 2 s
        Assert.Equal(a.Statistics.TotalTime.TotalSeconds, timing.Total, 6);

        // Durante a espera a ferramenta fica no fim do movimento curto
        TimedPose waiting = timing.At(timing.EndOf(shortMove) + 1);
        Assert.Equal(shortMove, waiting.MoveIndex);
        Assert.Equal(1, waiting.Fraction, 6);

        TimedPose half = timing.At(timing.StartOf(longMove) + 10);
        Assert.Equal(longMove, half.MoveIndex);
        Assert.Equal(0.5, half.Fraction, 6);
    }

    [Fact]
    public void Pose_never_goes_back_in_time()
    {
        ProgramAnalysis a = Analyze(F1Part.Read("F1.nc"));
        MoveTiming timing = MoveTiming.Build(a.ToolPath, a.Statistics.RapidRate);
        TimedPose last = timing.At(0);
        for (double t = 0; t <= timing.Total + 1; t += timing.Total / 3000)
        {
            TimedPose pose = timing.At(t);
            Assert.True(pose.MoveIndex > last.MoveIndex || (pose.MoveIndex == last.MoveIndex && pose.Fraction >= last.Fraction - 1e-9));
            last = pose;
        }

        Assert.Equal(new TimedPose(timing.Count - 1, 1), timing.At(timing.Total));
    }

    [Theory]
    [InlineData("F1")]
    [InlineData("T1")]
    public void Second_trip_to_the_end_only_restores_the_saved_material(string part)
    {
        string text = part == "F1" ? F1Part.Read("F1.nc") : T1Part.Read("T1.nc");
        MaterialSimulationParts parts = Parts(text, out ProgramAnalysis a);
        IMaterialSimulation sim = parts.Simulation;
        int total = a.ToolPath.Moves.Count;

        sim.RunToEnd();
        double travelled = sim.Travelled;
        IReadOnlyList<int> collisions = [.. sim.RapidCollisions];

        sim.RunToMove(0);
        // Uma fatia minúscula basta: o fim já está guardado
        Assert.True(sim.AdvanceToward(total, 1e-6));
        Assert.True(sim.IsFinished);
        Assert.Equal(travelled, sim.Travelled, 6);
        Assert.Equal(collisions, sim.RapidCollisions);
    }

    [Fact]
    public void Jumping_forward_gives_the_same_material_as_cutting()
    {
        string text = F1Part.Read("F1.nc");
        MaterialSimulationParts cut = Parts(text, out ProgramAnalysis a);
        MaterialSimulationParts jumped = Parts(text, out _);
        int target = a.ToolPath.Moves.Count * 2 / 3;

        cut.Simulation.RunToMove(target);
        jumped.Simulation.RunToEnd();
        jumped.Simulation.RunToMove(0);
        jumped.Simulation.RunToMove(target); // pula por pontos de retorno guardados na primeira passada

        Assert.True(cut.Map!.Heights.SequenceEqual(jumped.Map!.Heights));
        Assert.Equal(cut.Simulation.Travelled, jumped.Simulation.Travelled, 6);
    }

    [Fact]
    public void Restore_marks_only_the_blocks_that_changed()
    {
        var map = new HeightMap(0, 0, 128, 128, 1, 10, 0); // 4 × 4 blocos de 32 células
        HeightMap.Snapshot before = map.TakeSnapshot();
        int[] versions = Versions(map);

        map.Restore(before); // mesmo estado: nada muda
        Assert.Equal(versions, Versions(map));

        map.CutDisc(48, 48, 2, 5); // centro do bloco (1, 1)
        int[] afterCut = Versions(map);
        map.Restore(before);
        int[] afterRestore = Versions(map);

        for (int i = 0; i < versions.Length; i++)
        {
            bool block11 = i == 1 * map.TileColumns + 1;
            Assert.Equal(block11, afterRestore[i] != afterCut[i]);
        }

        Assert.True(map.Heights.ToArray().All(h => h == 10));
    }

    private static int[] Versions(HeightMap map)
    {
        var list = new List<int>();
        for (int r = 0; r < map.TileRows; r++)
        {
            for (int c = 0; c < map.TileColumns; c++)
            {
                list.Add(Math.Max(map.TileVersion(c, r), map.HaloVersion(c, r)));
            }
        }

        return [.. list];
    }
}
