using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>FUNDO-BANCO-01: na simulação vista por baixo, o que foi atravessado aparece aberto.</summary>
public class FundoAbertoTests
{
    // Bloco de 120 × 70 × 30,1 (o fundo não é exato em float), com 4 × 3 blocos de malha
    private static HeightMap Mapa() => new(0, 0, 120, 70, 1, 0, -30.1);

    // Faces horizontais que cobrem (x, y): altura e lado (+1 para cima, −1 para baixo)
    private static List<(double Z, int Side)> FacesEm(SolidMesh mesh, double x, double y)
    {
        var faces = new List<(double, int)>();
        ReadOnlySpan<float> p = mesh.Positions, n = mesh.Normals;
        ReadOnlySpan<int> idx = mesh.Indices;
        for (int t = 0; t < idx.Length; t += 3)
        {
            int a = idx[t] * 3, b = idx[t + 1] * 3, c = idx[t + 2] * 3;
            if (Math.Abs(n[a + 2]) < 0.9)
            {
                continue;
            }

            double s1 = Lado(p[a], p[a + 1], p[b], p[b + 1], x, y), s2 = Lado(p[b], p[b + 1], p[c], p[c + 1], x, y), s3 = Lado(p[c], p[c + 1], p[a], p[a + 1], x, y);
            if ((s1 > 0 && s2 > 0 && s3 > 0) || (s1 < 0 && s2 < 0 && s3 < 0))
            {
                faces.Add((p[a + 2], Math.Sign(n[a + 2])));
            }
        }

        return faces;
    }

    private static double Lado(double ax, double ay, double bx, double by, double x, double y) => (bx - ax) * (y - ay) - (by - ay) * (x - ax);

    [Theory]
    [InlineData(-30.1)]    // até o fundo
    [InlineData(-32)]      // passa do fundo
    [InlineData(-30.0995)] // sobra menor que a folga
    public void Furo_passante_fica_aberto_e_o_cego_fechado(double z)
    {
        HeightMap map = Mapa();
        map.CutDisc(40, 35, 8, z, tool: 1);
        map.CutDisc(90, 35, 8, -20, tool: 2);
        SolidMesh mesh = new HeightMapMesh(map).Merged();

        Assert.Empty(FacesEm(mesh, 40.23, 35.31));
        List<(double Z, int Side)> cego = FacesEm(mesh, 90.23, 35.31);
        Assert.Equal(2, cego.Count);
        Assert.Contains(cego, f => f.Side > 0 && Math.Abs(f.Z + 20) < 1e-3);
        Assert.Contains(cego, f => f.Side < 0 && Math.Abs(f.Z + 30.1) < 1e-3);
    }

    [Fact]
    public void O_resto_do_fundo_continua_inteiro_e_sem_sobreposicao()
    {
        HeightMap map = Mapa();
        map.CutDisc(40, 35, 8, -32, tool: 1);
        SolidMesh mesh = new HeightMapMesh(map).Merged();
        for (double x = 0.23; x < 120; x += 1.37)
        {
            for (double y = 0.31; y < 70; y += 1.41)
            {
                double d = Math.Sqrt(((x - 40) * (x - 40)) + ((y - 35) * (y - 35)));
                if (Math.Abs(d - 8) > 1)
                {
                    Assert.Equal(d < 8 ? 0 : 1, FacesEm(mesh, x, y).Count(f => f.Side < 0));
                }
            }
        }
    }

    [Fact]
    public void Sem_furo_passante_o_fundo_de_cada_bloco_e_um_quadrado_so()
    {
        HeightMap map = Mapa();
        map.CutDisc(40, 35, 8, -20, tool: 1);
        SolidMesh mesh = new HeightMapMesh(map).Merged();
        int abaixo = 0;
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            abaixo += mesh.Normals[(v * 3) + 2] < -0.9f ? 1 : 0;
        }

        Assert.Equal(12 * 4, abaixo);
    }
}
