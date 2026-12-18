using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>
/// SIM-LEVE-01: peça do torno com o perfil simplificado (troncos de cone dentro da tolerância), arestas informadas pelo
/// desenho e malha leve no arrasto. Só o desenho muda; o padrão (tolerância 0) é o desenho de antes.
/// </summary>
public class SimLeve01Tests
{
    private static TurningStock T1Finished()
    {
        string text = T1Part.Read("T1.nc");
        ProgramAnalysis first = ProgramAnalyzer.Analyze(text, Dialect.Fanuc, MachineSettings.Default with { StartUnknown = true });
        MachiningSetup setup = SetupBinding.ProgramFirst(new MachiningSetup(), first.ToolPath.Machine, text, first.ToolPath.CuttingBounds);
        ProgramAnalysis a = ProgramAnalyzer.Analyze(text, Dialect.Fanuc, setup.ApplyTo(MachineSettings.Default) with { StartUnknown = true });
        MaterialSimulationParts parts = SimulationFactory.Create(a, setup, text, SimulationFactory.PhoneCells);
        parts.Simulation.RunToEnd();
        return Assert.IsType<TurningStock>(parts.Bar);
    }

    [Fact]
    public void Tolerance_zero_is_the_old_mesh()
    {
        TurningStock stock = T1Finished();
        SolidMesh before = SceneMeshes.Turning(stock, true, ScenePalette.Realistic, highDetail: false);
        SolidMesh now = SceneMeshes.Turning(stock, true, ScenePalette.Realistic, LatheSolidRenderer.NormalSegments, 0);

        Assert.Equal(before.Positions.ToArray(), now.Positions.ToArray());
        Assert.Equal(before.Indices.ToArray(), now.Indices.ToArray());
        Assert.Equal(before.Colors.ToArray(), now.Colors.ToArray());
    }

    [Fact]
    public void Simplified_T1_has_far_fewer_vertices_and_explicit_edges()
    {
        TurningStock stock = T1Finished();
        SolidMesh full = SceneMeshes.Turning(stock, true, ScenePalette.Realistic, LatheSolidRenderer.NormalSegments, 0);
        SolidMesh simple = SceneMeshes.Turning(stock, true, ScenePalette.Realistic, LatheSolidRenderer.NormalSegments, 0.01);
        SolidMesh light = SceneMeshes.Turning(stock, true, ScenePalette.Realistic, LatheSolidRenderer.LightSegments, SimulationScene.LatheLightTolerance);

        Assert.True(simple.VertexCount * 3 <= full.VertexCount, $"{simple.VertexCount} x {full.VertexCount}");
        Assert.True(light.VertexCount < simple.VertexCount);
        Assert.True(simple.Edges.Length > 0);
        Assert.True(simple.Edges.Length < full.Edges.Length, $"{simple.Edges.Length} x {full.Edges.Length}");
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.005)]
    [InlineData(0.05)]
    public void Section_profile_stays_within_tolerance(double tolerance)
    {
        TurningStock stock = T1Finished();
        int n = stock.Slices;
        double[] drawn = new double[n];
        Array.Fill(drawn, double.NaN);
        LatheSolidRenderer.EmitQuads(stock, true, (a, b, c, d, normal, surface, _) =>
        {
            // Faces cortadas no plano θ = 0 (Y = 0): p1 → p2 é o raio de fora da faixa
            if (surface != LatheSurface.Section || normal.Y < 0.5)
            {
                return;
            }

            for (int k = 0; k < n; k++)
            {
                double z = stock.MinZ + ((k + 0.5) * stock.SliceLength);
                if (z < b.Z - 1e-9 || z > c.Z + 1e-9)
                {
                    continue;
                }

                double t = (z - b.Z) / Math.Max(c.Z - b.Z, 1e-12);
                double r = b.X + ((c.X - b.X) * t);
                drawn[k] = double.IsNaN(drawn[k]) ? r : Math.Max(drawn[k], r);
            }
        }, LatheSolidRenderer.NormalSegments, tolerance, null);

        for (int k = 0; k < n; k++)
        {
            if (stock.Outer[k] <= stock.Inner[k])
            {
                Assert.True(double.IsNaN(drawn[k]), $"fatia {k} vazia desenhada");
                continue;
            }

            // Reta dentro da tolerância; a emenda de dois trechos move cada ponta até meia tolerância
            Assert.InRange(drawn[k] - stock.Outer[k], (-1.5 * tolerance) - 1e-4, (1.5 * tolerance) + 1e-4);
        }
    }

    [Fact]
    public void Light_mesh_while_dragging_and_full_again_after()
    {
        TurningStock stock = T1Finished();
        var scene = SimulationScene.ForLathe(stock, new CncStudio.Core.Trajectory.ToolPath([], [], machine: MachineKind.Lathe), null);
        scene.LatheTolerance = 0.01;
        scene.Refresh();
        int normal = scene.Objects.First(o => o.Id == "material/0").Mesh.VertexCount;

        scene.LatheLight = true;
        Assert.Single(scene.Refresh());
        int light = scene.Objects.First(o => o.Id == "material/0").Mesh.VertexCount;

        scene.LatheLight = false;
        Assert.Single(scene.Refresh());
        Assert.True(light < normal);
        Assert.Equal(normal, scene.Objects.First(o => o.Id == "material/0").Mesh.VertexCount);
    }

    // Bolsão pequeno de lado (B90) e por cima (B0): com o giro da mesa a fresa simula em voxel
    private const string RotaryProgram = "O1\nG21 G90 G94 G17\nT1 M6\nS3000 M3\nG0 B90.\nG0 X-10. Y0. Z27.\nG1 Z22. F200.\n"
        + "G1 X10. F500.\nG1 Y5.\nG1 X-10.\nG0 Z40.\nG0 B0.\nG0 X-10. Y0. Z27.\nG1 Z22. F200.\nG1 X10. F500.\nG1 Y5.\nG1 X-10.\nG0 Z40.\nM30\n";

    [Fact]
    public void Voxel_step_back_marks_only_the_touched_blocks()
    {
        MachineSettings settings = MachineSettings.Default with { StartUnknown = true, PartFrame = new RotaryPartFrame(0, 0, false, 0, 0, false) { HasA = false } };
        ProgramAnalysis first = ProgramAnalyzer.Analyze(RotaryProgram, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(new MachiningSetup(), first.ToolPath.Machine, RotaryProgram, first.ToolPath.CuttingBounds);
        ProgramAnalysis a = ProgramAnalyzer.Analyze(RotaryProgram, Dialect.Fanuc, setup.ApplyTo(MachineSettings.Default) with { StartUnknown = true, PartFrame = settings.PartFrame });
        MaterialSimulationParts parts = SimulationFactory.Create(a, setup, RotaryProgram, SimulationFactory.PhoneCells);
        VoxelStock voxels = Assert.IsType<VoxelStock>(parts.Voxels);
        IMaterialSimulation sim = parts.Simulation;
        int total = a.ToolPath.Moves.Count;

        sim.RunToEnd();
        int[] before = Enumerable.Range(0, voxels.TileCount).Select(voxels.TileVersion).ToArray();
        var full = (ulong[])voxels.TakeSnapshot();

        // Volta um movimento de corte: só os blocos do último trecho mudam
        int lastCut = a.ToolPath.Moves.ToList().FindLastIndex(m => !m.IsRapid);
        sim.RunToMove(lastCut);
        int[] after = Enumerable.Range(0, voxels.TileCount).Select(voxels.TileVersion).ToArray();
        int changed = before.Zip(after).Count(p => p.First != p.Second);
        Assert.InRange(changed, 1, voxels.TileCount - 1);

        // E voltar ao fim dá o mesmo material de cortar até o fim
        sim.RunToMove(total);
        Assert.Equal(full, voxels.TakeSnapshot());
    }
}
