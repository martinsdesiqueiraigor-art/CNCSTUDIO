using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>SIM-FLUIDA-01: a cena fica mais leve no play sem mudar o que ela mostra.</summary>
public class SimFluida01Tests
{
    private const string Program = """
        T1 M6
        G00 X-10 Y20 Z5
        G01 Z-3 F200
        G01 X110
        G00 Z5
        G00 X50 Y50
        G01 Z-12
        G02 X50 Y50 I20 J0
        G00 Z20
        M30
        """;

    private static (MaterialSimulator Sim, SimulationScene Scene, HeightMap Map, ToolPath Path) Build()
    {
        ToolPath path = MachineExecutor.Execute(GCodeParser.Parse(Program, Dialect.Fanuc));
        var map = new HeightMap(0, 0, 100, 100, 1, 0, -10); // 4 × 4 blocos; o furo passa do fundo
        return (new MaterialSimulator(map, path.Moves, _ => ToolProfile.Flat(12)), SimulationScene.ForMill(map, path, _ => ToolProfile.Flat(12)), map, path);
    }

    [Fact]
    public void Blocos_e_caixa_iguais_aos_feitos_do_zero_em_cada_movimento()
    {
        (MaterialSimulator sim, SimulationScene scene, HeightMap map, ToolPath path) = Build();
        for (int move = 1; move <= path.Moves.Count; move++)
        {
            sim.RunToMove(move);
            scene.Refresh();
            for (int i = 0; i < map.TileColumns * map.TileRows; i++)
            {
                SceneObject tile = scene.Objects.Single(o => o.Id == "material/" + i);
                SolidMesh fresh = HeightMapMesh.BuildTile(map, ScenePalette.Realistic, i % map.TileColumns, i / map.TileColumns);
                Assert.Equal(fresh.Positions, tile.Mesh.Positions);
                Assert.Equal(fresh.Indices, tile.Mesh.Indices);
                Assert.Equal(fresh.Bounds, tile.MeshBounds);
            }
        }
    }

    [Fact]
    public void Trajetoria_acompanhando_para_no_movimento_atual()
    {
        (MaterialSimulator sim, SimulationScene scene, _, ToolPath path) = Build();
        for (int move = 0; move <= path.Moves.Count; move++)
        {
            sim.RunToMove(move);
            scene.SetCurrentMove(sim.CurrentMoveIndex);
            SceneSnapshot photo = scene.Snapshot();
            Assert.Equal(sim.CurrentMoveIndex, photo.ExecutedMoves);
            foreach (SceneLinesState lines in photo.Lines.Where(l => l.Role is SceneRole.FeedPath or SceneRole.RapidPath))
            {
                Assert.Equal(lines.Moves!.Count(m => m < photo.ExecutedMoves), lines.SegmentsBefore(photo.ExecutedMoves));
            }
        }

        // no fim, a trajetória inteira aparece
        Assert.All(scene.Snapshot().Lines, l => Assert.Equal(l.Positions.Length / 6, l.SegmentsBefore(path.Moves.Count)));
        Assert.Equal(path.Moves.Count, scene.Snapshot().ExecutedMoves);
    }
}
