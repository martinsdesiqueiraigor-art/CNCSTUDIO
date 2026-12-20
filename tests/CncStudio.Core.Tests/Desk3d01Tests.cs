using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Tests;

/// <summary>DESK-3D-01: vista sem perspectiva e "ajustar" só na peça, no desktop.</summary>
public class Desk3d01Tests
{
    private static (double X, double Y, double Z) Project(float[] m, Point3 p)
    {
        double x = m[0] * p.X + m[4] * p.Y + m[8] * p.Z + m[12];
        double y = m[1] * p.X + m[5] * p.Y + m[9] * p.Z + m[13];
        double z = m[2] * p.X + m[6] * p.Y + m[10] * p.Z + m[14];
        double w = m[3] * p.X + m[7] * p.Y + m[11] * p.Z + m[15];
        return (x / w, y / w, z / w);
    }

    [Fact]
    public void Ortografica_frente_nao_muda_com_a_profundidade()
    {
        var camera = new SceneCamera(new Point3(0, 0, 0), 200, 0, 0); // frente: olha para +Y
        float[] m = camera.OrthographicViewProjection(16 / 9.0);

        var perto = Project(m, new Point3(10, -40, 5));
        var longe = Project(m, new Point3(10, 40, 5));
        Assert.Equal(perto.X, longe.X, 6);
        Assert.Equal(perto.Y, longe.Y, 6);
        Assert.True(perto.Z < longe.Z); // ainda ordena a profundidade
    }

    [Fact]
    public void Ortografica_tem_o_mesmo_enquadramento_da_perspectiva_no_alvo()
    {
        var camera = new SceneCamera(new Point3(5, 0, 3), 200, 0, 0);
        double half = camera.OrthographicHalfHeight;
        Assert.Equal(200 * Math.Tan(35 * Math.PI / 360), half, 9);

        float[] m = camera.OrthographicViewProjection(2);
        var centro = Project(m, camera.Target);
        var topo = Project(m, new Point3(5, 0, 3 + half));
        var direita = Project(m, new Point3(5 + 2 * half, 0, 3));
        Assert.Equal(0, centro.X, 6);
        Assert.Equal(0, centro.Y, 6);
        Assert.Equal(1, topo.Y, 5);
        Assert.Equal(1, direita.X, 5);
        Assert.InRange(centro.Z, -1, 1);
    }

    [Fact]
    public void Ortografica_nao_recorta_a_peca_com_muito_zoom()
    {
        // depois de aproximar 20 vezes, a peça do último ajuste (distância 400) ainda cabe no recorte
        var camera = new SceneCamera(Point3.Origin, 20, 0, 0);
        float[] m = camera.OrthographicViewProjection(1, reach: 400);
        Assert.InRange(Project(m, new Point3(0, -150, 0)).Z, -1, 1);
        Assert.InRange(Project(m, new Point3(0, 150, 0)).Z, -1, 1);
    }

    [Fact]
    public void Perspectiva_continua_igual()
    {
        var camera = new SceneCamera(new Point3(1, 2, 3), 150, 35, 30);
        var antes = Project(camera.ViewProjection(1.5), new Point3(10, 20, 30));
        Assert.Equal(0, Project(camera.ViewProjection(1.5), camera.Target).X, 6);
        Assert.NotEqual(Project(camera.ViewProjection(1.5), new Point3(10, -40, 0)).X,
                        Project(camera.ViewProjection(1.5), new Point3(10, 40, 0)).X); // perspectiva encolhe com a distância
        Assert.True(Math.Abs(antes.X) < 10);
    }

    [Fact]
    public void Caixa_da_peca_ignora_placa_e_ferramenta()
    {
        SolidMesh Bloco(Point3 min, Point3 size)
        {
            SolidMesh mesh = SolidMesh.Create(6);
            SceneMeshes.Box(mesh, min, size, 0x808080);
            return mesh;
        }

        var objetos = new[]
        {
            new SceneObjectState("peca", SceneRole.Material, Bloco(new Point3(0, -25, -25), new Point3(80, 50, 50)), 1, new Point3(1, 0, 0), true),
            new SceneObjectState("placa", SceneRole.Fixture, Bloco(new Point3(-60, -80, -80), new Point3(40, 160, 160)), 1, Point3.Origin, true),
            new SceneObjectState("ferr", SceneRole.Tool, Bloco(new Point3(100, 100, 100), new Point3(10, 10, 10)), 1, Point3.Origin, true),
        };

        Bounds3 caixa = SceneCamera.PartBounds(objetos);
        Assert.Equal(new Point3(1, -25, -25), caixa.Min);
        Assert.Equal(new Point3(81, 25, 25), caixa.Max);
        Assert.True(SceneCamera.PartBounds([objetos[1], objetos[2]]).IsEmpty);
    }
}
