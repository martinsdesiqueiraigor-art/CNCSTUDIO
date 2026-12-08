using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>SIM-COR-01: modo técnico pinta o corte com a cor de cada ferramenta também no torno e no 4º eixo/3+2.</summary>
public class CoresPorFerramentaTests
{
    private static readonly MachineSettings Lathe = new() { Machine = MachineKind.Lathe };

    private static ToolPath Torno(string program) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, Dialect.Fanuc), Lathe);

    private static bool TemCor(SolidMesh mesh, uint rgb)
    {
        float r = ((rgb >> 16) & 0xFF) / 255f, g = ((rgb >> 8) & 0xFF) / 255f, b = (rgb & 0xFF) / 255f;
        ReadOnlySpan<float> c = mesh.Colors;
        for (int i = 0; i < c.Length; i += 3)
        {
            if (c[i] == r && c[i + 1] == g && c[i + 2] == b)
            {
                return true;
            }
        }

        return false;
    }

    // ── Torno ──

    [Fact]
    public void BarraGuardaQuemCortouOExternoEOFuro()
    {
        var stock = new TurningStock(-40, 0, 15);
        Assert.True(stock.Cut(-10, 12, 1, 0, tool: 1));
        Assert.True(stock.Cut(-30, 0, 0, 4, tool: 3)); // furação no eixo

        int s10 = (int)((-10 - stock.MinZ) / stock.SliceLength);
        int s30 = (int)((-30 - stock.MinZ) / stock.SliceLength);
        Assert.Equal(1, stock.OuterTool[s10]);
        Assert.Equal(0, stock.InnerTool[s10]);
        Assert.Equal(3, stock.InnerTool[s30]);
        Assert.Equal(0, stock.OuterTool[s30]);

        stock.Reset();
        Assert.All(stock.OuterTool.ToArray(), t => Assert.Equal(0, t));
        Assert.All(stock.InnerTool.ToArray(), t => Assert.Equal(0, t));
    }

    [Fact]
    public void PecaDoTornoNoModoTecnicoTemACorDeCadaFerramenta()
    {
        var stock = new TurningStock(-40, 0, 15);
        stock.Cut(-10, 12, 1, 0, tool: 1);
        stock.Cut(-30, 11, 1, 0, tool: 2);

        uint t1 = ScenePalette.Technical.Machined(0.35, 1), t2 = ScenePalette.Technical.Machined(0.35, 2);
        SolidMesh tecnico = SceneMeshes.Turning(stock, quarterSection: true, ScenePalette.Technical);
        Assert.True(TemCor(tecnico, t1));
        Assert.True(TemCor(tecnico, t2));
        Assert.False(TemCor(tecnico, ScenePalette.Technical.Machined(0.35, 3)));

        // No metal (padrão) continua uma cor só para o usinado, como antes
        SolidMesh realista = SceneMeshes.Turning(stock, quarterSection: true, ScenePalette.Realistic);
        Assert.True(TemCor(realista, ScenePalette.Realistic.Machined(0.35, 0)));
    }

    [Fact]
    public void SimulacaoDoTornoPintaPeloTDoProgramaEVoltarNaoTrocaAsCores()
    {
        ToolPath path = Torno("""
            T0101
            G00 X40 Z2
            G00 X26
            G01 Z-20 F0.2
            G00 X40 Z2
            T0202
            G00 X40 Z-25
            G01 X22 F0.1
            G00 X40
            G00 X40 Z2
            """);

        var sim = new TurningSimulator(new TurningStock(-40, 0, 15), path.Moves, _ => 10);
        sim.RunToEnd();
        ushort[] fim = sim.Stock.OuterTool.ToArray();
        Assert.Contains((ushort)1, fim);
        Assert.Contains((ushort)2, fim);

        // Voltar e avançar de novo dá as mesmas cores que rodar de uma vez
        foreach (int alvo in new[] { 3, 0, path.Moves.Count })
        {
            sim.RunToMove(alvo);
            var novo = new TurningSimulator(new TurningStock(-40, 0, 15), path.Moves, _ => 10);
            novo.RunToMove(alvo);
            Assert.True(novo.Stock.OuterTool.SequenceEqual(sim.Stock.OuterTool), $"cores diferentes ao voltar para {alvo}");
        }
    }

    // ── 4º eixo e 3+2 (voxels) ──

    private static bool AlgumBlocoTemCor(VoxelStock v, ScenePalette palette, uint rgb)
    {
        for (int t = 0; t < v.TileCount; t++)
        {
            if (TemCor(VoxelMesh.BuildTile(v, palette, t), rgb))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void VoxelGuardaQuemTirouEPintaAFaceComACorDaFerramenta()
    {
        var v = new VoxelStock(Bounds3.Empty.Include(new Point3(0, 0, -10)).Include(new Point3(20, 20, 0)), 0.5);
        Assert.True(v.Carve(new Point3(5, 5, -4), new Point3(0, 0, 1), ToolProfile.Flat(4), 20, tool: 1));
        Assert.True(v.Carve(new Point3(15, 15, -6), new Point3(1, 0, 0), ToolProfile.Flat(4), 20, tool: 2)); // de lado
        Assert.Equal(1, v.CutBy(10, 10, 14)); // centro do furo de T1 (x=5, y=5, z=-3)
        Assert.Equal(0, v.CutBy(-1, 0, 0));

        uint t1 = ScenePalette.Technical.Machined(0.35, 1), t2 = ScenePalette.Technical.Machined(0.35, 2);
        Assert.True(AlgumBlocoTemCor(v, ScenePalette.Technical, t1));
        Assert.True(AlgumBlocoTemCor(v, ScenePalette.Technical, t2));
        Assert.False(AlgumBlocoTemCor(v, ScenePalette.Technical, ScenePalette.Technical.Machined(0.35, 3)));

        // No metal (padrão) a cor do usinado não depende de quem cortou
        Assert.False(AlgumBlocoTemCor(v, ScenePalette.Realistic, t1));

        v.Reset();
        Assert.Equal(0, v.CutBy(10, 10, 14));
    }

    [Fact]
    public void VoxelVoltarEAvancarMantemAsCores()
    {
        var v = new VoxelStock(Bounds3.Empty.Include(new Point3(0, 0, -10)).Include(new Point3(20, 20, 0)), 0.5);
        v.Carve(new Point3(5, 5, -4), new Point3(0, 0, 1), ToolProfile.Flat(4), 20, tool: 1);
        ulong[] antes = v.TakeSnapshot();
        v.Carve(new Point3(5, 5, -8), new Point3(0, 0, 1), ToolProfile.Flat(4), 20, tool: 2);
        v.Restore(antes);
        Assert.False(AlgumBlocoTemCor(v, ScenePalette.Technical, ScenePalette.Technical.Machined(0.35, 2)));
        v.Carve(new Point3(5, 5, -8), new Point3(0, 0, 1), ToolProfile.Flat(4), 20, tool: 2);
        Assert.True(AlgumBlocoTemCor(v, ScenePalette.Technical, ScenePalette.Technical.Machined(0.35, 2)));
        Assert.True(AlgumBlocoTemCor(v, ScenePalette.Technical, ScenePalette.Technical.Machined(0.35, 1)));
    }
}
