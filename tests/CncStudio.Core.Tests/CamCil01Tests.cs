using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CIL-01: o bruto redondo do comentário (BRUTO D120 X 28) é simulado redondo também no desktop, não como bloco.</summary>
public class CamCil01Tests
{
    // zero no centro do topo (como o BOLTED_FLANGE); um furo raso no centro
    private const string Program = "%\nO1001\n(BRUTO D120 X 28)\nG90 G17 G21 G54\nT1 M6\nS1000 M3\nG0 X0 Y0\nG43 H1 Z5.\nG1 Z-1. F100\nG0 Z50.\nM30\n%\n";

    private static ProgramAnalysis Analyze() => ProgramAnalyzer.Analyze(Program, Dialect.Fanuc, MachineSettings.Default);

    private static void AssertRound(HeightMap map)
    {
        Assert.True(map.HasEmptyCells);
        Assert.True(map.IsEmptyCell(0, 0)); // canto do bloco que envolve o Ø120: sem material
        Assert.False(map.IsEmptyCell(map.Columns / 2, map.Rows / 2)); // centro: material
        Assert.InRange(map.Width, 119, 121);
    }

    [Fact]
    public void Desktop_com_o_setup_da_simulacao_desenha_o_bruto_redondo()
    {
        // o desktop monta o setup da simulação pelo programa (ProgramFirst) e as peças à mão, como o GraphicsPanel
        ProgramAnalysis analysis = Analyze();
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Mill, Program, analysis.ToolPath.CuttingBounds);
        Stock? stock = SetupBinding.EffectiveStock(setup, MachineKind.Mill, Program, analysis.ToolPath.CuttingBounds).Stock;
        Assert.NotNull(stock);
        Func<int, ToolProfile> profiles = SimulationFactory.MillProfiles(setup, analysis.ToolDiameterOf);
        HeightMap map = SimulationFactory.MillStock(stock, analysis.ToolPath, profiles);
        SetupStock shape = Assert.IsType<SetupStock>(SimulationFactory.MillShapeOf(setup));
        SimulationFactory.ApplyRoundShape(map, shape);
        AssertRound(map);
    }

    [Fact]
    public void Fabrica_sem_setup_le_a_forma_do_comentario()
    {
        // o 3D do CAM simula pela fábrica sem setup: o comentário redondo também tem a forma
        MaterialSimulationParts parts = SimulationFactory.Create(Analyze(), null, Program);
        AssertRound(parts.Map!);
    }

    [Fact]
    public void Prisma_e_deitado_nao_tem_forma()
    {
        Assert.Null(SimulationFactory.MillShapeOf(new MachiningSetup { Stock = new SetupStock { Kind = SetupStockKind.Prism, Width = 50, Depth = 40, Height = 10 } }));
        Assert.Null(SimulationFactory.MillShapeOf(new MachiningSetup { Stock = new SetupStock { Kind = SetupStockKind.Round, Diameter = 50, Height = 80, Axis = SetupAxis.X } }));
        Assert.Null(SimulationFactory.MillShapeOf(null));
    }
}
