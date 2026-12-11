using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>WEB-GRAFICO-01: cores fortes, definição alta e o que mais a ficha pedir no Core.</summary>
public class WebGrafico01Tests
{
    [Fact]
    public void CoresFortesPintamOCorteComACorCheiaDaFerramenta()
    {
        ScenePalette strong = ScenePalette.TechnicalStrong;
        Assert.True(strong.ColorByTool);
        Assert.True(strong.Strong);
        for (int tool = 1; tool <= 10; tool++)
        {
            uint expected = ScenePalette.StrongToolColors[(tool - 1) % ScenePalette.StrongToolColors.Count];
            Assert.Equal(expected, strong.Machined(0, tool));
            Assert.Equal(expected, strong.Machined(0.35, tool));
            Assert.Equal(expected, strong.Machined(1, tool));
        }
    }

    [Fact]
    public void CoresNormaisContinuamComoAntes()
    {
        Assert.False(ScenePalette.Technical.Strong);
        Assert.Equal(ScenePalette.ToolColors[0], ScenePalette.Technical.Machined(1, 1));
        Assert.NotEqual(ScenePalette.ToolColors[0], ScenePalette.Technical.Machined(0.35, 1));
        Assert.Equal(ScenePalette.ToolColors[2], ScenePalette.ToolColor(3, strong: false));
        Assert.Equal(ScenePalette.StrongToolColors[2], ScenePalette.ToolColor(3, strong: true));
    }

    [Fact]
    public void CadaCorForteContrastaComOBrutoMaisQueACorNormalNoRaso()
    {
        double stock = Luminance(MillSolidRenderer.StockColor);
        for (int tool = 1; tool <= ScenePalette.StrongToolColors.Count; tool++)
        {
            double strong = Contrast(stock, Luminance(ScenePalette.TechnicalStrong.Machined(0.35, tool)));
            double normal = Contrast(stock, Luminance(ScenePalette.Technical.Machined(0.35, tool)));
            Assert.True(strong > normal, $"T{tool}: forte {strong:0.00} x normal {normal:0.00}");
        }

        // o azul da T1, que sumia no bege, passa de 3:1
        Assert.True(Contrast(stock, Luminance(ScenePalette.StrongToolColors[0])) >= 3);
    }

    [Fact]
    public void DefinicaoAltaSoAumentaAGradeNoCelular()
    {
        Assert.Equal(SimulationFactory.PhoneCells, SimulationFactory.CellsFor(412, 600));
        Assert.Equal(SimulationFactory.PhoneHighCells, SimulationFactory.CellsFor(412, 600, highDetail: true));
        Assert.Equal(SimulationFactory.DesktopCells, SimulationFactory.CellsFor(1280, 720, highDetail: true));
        Assert.Equal(SimulationFactory.DesktopCells, SimulationFactory.CellsFor(1280, 720, highDetail: false));
        Assert.Equal(SimulationFactory.PhoneCells, SimulationFactory.CellsFor(412, 600, highDetail: false));
    }

    [Fact]
    public void DefinicaoAltaNoCelularTemTetoDeVoxelsEntreCelularEPC()
    {
        Assert.Equal((160, 2_500_000L), SimulationFactory.VoxelLimits(SimulationFactory.PhoneCells));
        Assert.Equal((240, 6_000_000L), SimulationFactory.VoxelLimits(SimulationFactory.PhoneHighCells));
        Assert.Equal((320, 16_000_000L), SimulationFactory.VoxelLimits(SimulationFactory.DesktopCells));
    }

    [Fact]
    public void DefinicaoAltaNoTornoDobraAsDivisoesDaVolta()
    {
        var stock = new TurningStock(-70, 0, 25);
        int normal = SceneMeshes.Turning(stock, false, ScenePalette.Realistic).TriangleCount;
        int high = SceneMeshes.Turning(stock, false, ScenePalette.Realistic, highDetail: true).TriangleCount;
        Assert.True(normal > 0);
        Assert.Equal(normal * LatheSolidRenderer.HighDetailSegments / LatheSolidRenderer.NormalSegments, high);
        Assert.Equal(normal, SceneMeshes.Turning(stock, false, ScenePalette.Realistic, highDetail: false).TriangleCount);
    }

    private static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

    private static double Luminance(uint rgb)
    {
        static double Channel(uint c)
        {
            double v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel((rgb >> 16) & 0xFF) + 0.7152 * Channel((rgb >> 8) & 0xFF) + 0.0722 * Channel(rgb & 0xFF);
    }
}
