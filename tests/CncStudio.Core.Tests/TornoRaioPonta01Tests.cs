using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-RAIO-PONTA-01: o raio da ponta não faz a simulação cortar além do ponto programado em Z.</summary>
public class TornoRaioPonta01Tests
{
    /// <summary>Bruto Ø44: torneia Ø30 até Z-20 e sobe pela face do ressalto. Nada em Z &lt; -20 pode ser cortado.</summary>
    private static string Ressalto(string radius) => $"""
        %
        O9002 (TESTE RAIO DA PONTA)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        G54
        (BRUTO D44 X 40 EM Z0)
        (FERRAMENTA T2 DESBASTE-EXTERNO VCMT160404 R{radius} DIR REF PONTA SUP SVJCR2525M16)
        G00 X60. Z5.
        T0202
        G96 S200 M3
        G00 X30. Z2.
        G01 Z-20. F0.2
        G01 X46.
        G00 X60.
        Z5.
        M30
        %
        """;

    private static int SliceAt(TurningStock bar, double z) => (int)((z - bar.MinZ) / bar.SliceLength);

    [Theory]
    [InlineData("0.2", false)]
    [InlineData("1.6", false)]
    [InlineData("0.2", true)]
    [InlineData("1.6", true)]
    public void O_ressalto_para_no_Z_programado_com_qualquer_raio(string radius, bool withInsert)
    {
        var (_, bar, _) = CodeTorno01Tests.Simulate(Ressalto(radius), withInsert);
        Assert.Equal(22f, bar.Outer[SliceAt(bar, -20.3)], 2); // atrás do ressalto: bruto intacto
        Assert.Equal(15f, bar.Outer[SliceAt(bar, -19.7)], 2); // antes dele: Ø30
        Assert.Equal(15f, bar.Outer[SliceAt(bar, -10)], 2);
    }

    [Fact]
    public void R02_e_R16_dao_a_mesma_peca()
    {
        var (_, small, _) = CodeTorno01Tests.Simulate(Ressalto("0.2"), withInsert: true);
        var (_, large, _) = CodeTorno01Tests.Simulate(Ressalto("1.6"), withInsert: true);
        for (int i = 0; i < small.Slices; i++)
        {
            Assert.Equal(small.Outer[i], large.Outer[i], 3);
        }
    }
}
