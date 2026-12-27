using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-02, defeito 3 (A3): a varredura 3D não corta a peça entre dois pontos, ao lado de parede em pé.</summary>
public class CamCriticos02VarreduraTests
{
    private static readonly CamLevels Levels = new(30, 25, 20, -5, 5);

    /// <summary>Caixas soltas (as faces de encosto ficam por dentro, o que não muda a altura da ponta).</summary>
    private static TriangleMesh Boxes(params (double X0, double Y0, double Z0, double X1, double Y1, double Z1)[] boxes)
    {
        int[][] sides = [[0, 2, 3], [0, 3, 1], [4, 5, 7], [4, 7, 6], [0, 1, 5], [0, 5, 4], [2, 6, 7], [2, 7, 3], [0, 4, 6], [0, 6, 2], [1, 3, 7], [1, 7, 5]];
        var t = new List<(Point3, Point3, Point3)>();
        foreach (var b in boxes)
        {
            Point3 P(int i) => new((i & 1) == 0 ? b.X0 : b.X1, (i & 2) == 0 ? b.Y0 : b.Y1, (i & 4) == 0 ? b.Z0 : b.Z1);
            t.AddRange(sides.Select(f => (P(f[0]), P(f[1]), P(f[2]))));
        }

        return new TriangleMesh(t);
    }

    /// <summary>O quanto a reta entre os pontos do avanço passa por baixo da altura da peça (mm), de 0,01 em 0,01 mm.</summary>
    private static double Gouge(CamOperation op, TriangleMesh mesh, double r, double floor)
    {
        var cutter = new DropCutter(mesh, r);
        double worst = 0;
        for (int i = 1; i < op.Moves.Count; i++)
        {
            ToolMove a = op.Moves[i - 1], b = op.Moves[i];
            if (b.Kind != MoveKind.Feed)
            {
                continue;
            }

            int n = Math.Max(1, (int)Math.Ceiling(a.XY.DistanceTo(b.XY) / 0.01));
            for (int k = 0; k <= n; k++)
            {
                double t = (double)k / n;
                if (cutter.TipHeight(a.X + (t * (b.X - a.X)), a.Y + (t * (b.Y - a.Y))) is { } z)
                {
                    worst = Math.Max(worst, Math.Max(z, floor) - (a.Z + (t * (b.Z - a.Z))));
                }
            }
        }

        return worst;
    }

    [Theory]
    [InlineData(6, 10)] // ressalto alto: a altura da ponta salta
    [InlineData(6, 3.2)] // pouco mais alto que o raio: salto pequeno
    [InlineData(6, 2)] // mais baixo que o raio: rampa muito em pé
    [InlineData(2, 10)]
    [InlineData(12, 10)]
    public void Varredura_nao_entra_no_ressalto_entre_os_pontos(double diameter, double height)
    {
        // as paredes caem em lugares diferentes entre as amostras de 0,5 mm
        foreach (double shift in new[] { 0, 0.07, 0.13, 0.25, 0.38, 0.46 })
        {
            TriangleMesh mesh = Boxes((0, 0, 0, 40, 6, 5), (15 + shift, 0, 5, 25 + (shift / 2), 6, 5 + height));
            var tool = new CamTool(1, diameter, 8000, 1200, 400, "Bola");
            OperationResult r = SurfaceFinish.Raster(mesh, tool, Levels, new SurfaceParams(diameter / 4));
            Assert.True(r.Ok, r.Error);
            double worst = Gouge(r.Operation!, mesh, diameter / 2, Levels.BottomZ);
            Assert.True(worst <= 0.031, $"parede em +{shift}: {worst:0.###} mm dentro da peça");
        }
    }

    [Fact]
    public void Faces_escolhidas_tambem_nao_invadem_o_ressalto()
    {
        TriangleMesh mesh = Boxes((0, 0, 0, 40, 6, 5), (15.13, 0, 5, 25.2, 6, 15));
        bool[] faces = [.. Enumerable.Range(0, mesh.TriangleCount).Select(t => t is 2 or 3)]; // o plano de cima da base
        OperationResult r = SurfaceFinish.Raster(mesh, new CamTool(1, 6, 8000, 1200, 400, "Bola"), Levels, new SurfaceParams(1.5), null, faces);
        Assert.True(r.Ok, r.Error);
        Assert.True(Gouge(r.Operation!, mesh, 3, Levels.BottomZ) <= 0.031);
    }

    [Fact]
    public void Superficie_plana_continua_com_dois_pontos_por_linha()
    {
        OperationResult r = SurfaceFinish.Raster(Boxes((0, 0, 0, 40, 12, 10)), new CamTool(1, 6, 8000, 1200, 400, "Bola"), Levels, new SurfaceParams(3));
        Assert.Equal(5 * 2, r.Operation!.Moves.Count(m => m.Kind == MoveKind.Feed));
    }
}
