using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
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
}
