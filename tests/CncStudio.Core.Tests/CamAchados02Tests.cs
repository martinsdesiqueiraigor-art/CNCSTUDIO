using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ACHADOS-02: os achados pequenos da peça-teste F1 (TESTE-F1-01).</summary>
public class CamAchados02Tests
{
    [Fact]
    public void Furacao_reconhecida_deixa_de_fora_o_rebaixo_com_a_calota_dentro()
    {
        TriangleMesh mesh = F1Part.Mesh;
        HoleReport r = HoleRecognizer.Recognize(MeshFeatures.Analyze(mesh), mesh);

        // o rebaixo Ø40 com a calota dentro não é furo
        Assert.DoesNotContain(r.Groups, g => Math.Abs(g.Diameter - 40) < 0.01);
        HoleRejected out40 = Assert.Single(r.Rejected, x => Math.Abs(x.Face.Diameter - 40) < 0.01);
        Assert.Equal("Rebaixo com forma dentro: fica para bolsão ou 3D.", out40.Reason);

        // os furos de verdade continuam: Ø20 (com chanfro na borda), 4 × Ø9 passantes e 2 × Ø6,8 cegos
        Assert.Equal(
            [(20.0, 1), (9.0, 4), (6.8, 2)],
            r.Groups.Select(g => (Math.Round(g.Diameter, 2), g.Faces.Count)));
    }

    [Fact]
    public void Desbaste_3D_aceita_topo_no_ponto_mais_alto_com_ruido_de_malha()
    {
        // calota com o topo em Z 1e−13 (ruído de malha, como o STL da F1 com 2,8e−14)
        var tri = new List<(Point3, Point3, Point3)>();
        const int n = 48;
        for (int i = 0; i < n; i++)
        {
            double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
            tri.Add((new Point3(0, 0, 1e-13), new Point3(15 * Math.Cos(a0), 15 * Math.Sin(a0), -10), new Point3(15 * Math.Cos(a1), 15 * Math.Sin(a1), -10)));
        }

        var dome = new TriangleMesh(tri);
        var tool = new CamTool(1, 16, 8000, 2400, 600, "T1");
        var p = new RoughParams(8, 0.3, 0.3, 0.5);
        (double, double, double, double) area = (-20, -20, 20, 20);

        OperationResult ok = SurfaceRoughing.Run(dome, tool, new CamLevels(25, 2, 0, -10, 2.5), p, CutterShape.Flat, 0, area);
        Assert.Null(ok.Error);

        // abaixo da folga continua recusado
        OperationResult low = SurfaceRoughing.Run(dome, tool, new CamLevels(25, 2, -0.01, -10, 2.5), p, CutterShape.Flat, 0, area);
        Assert.Equal("O topo do bruto precisa ficar na altura do ponto mais alto do modelo ou acima.", low.Error);
    }

    [Fact]
    public void Peca_que_sumiu_e_achada_ao_lado_do_trabalho()
    {
        var job = new CamJob { PartStep = CamJobPart.Import(@"C:\Outro\Lugar\F1.stl", F1Part.Mesh, [], topAtZero: false) };
        var files = new HashSet<string> { Path.Combine("/pecas/F1", "F1.stl") };

        // no lugar guardado: nada muda
        var same = new CamJob { PartStep = job.PartStep! with { Path = Path.Combine("/pecas/F1", "F1.stl") } };
        Assert.Null(CamJobPart.VerifyFile(same, files.Contains, "/qualquer"));
        Assert.Null(same.PartStep!.FileProblem);

        // sumiu, mas está ao lado do trabalho: passa a apontar para ele
        Assert.Equal(Path.Combine("/pecas/F1", "F1.stl"), CamJobPart.VerifyFile(job, files.Contains, "/pecas/F1"));
        Assert.Equal(Path.Combine("/pecas/F1", "F1.stl"), job.PartStep!.Path);
        Assert.Null(job.PartStep.FileProblem);

        // nem no lugar nem ao lado: como antes ("sumiu")
        var lost = new CamJob { PartStep = job.PartStep with { Path = @"C:\Outro\Lugar\F1.stl" } };
        Assert.Null(CamJobPart.VerifyFile(lost, files.Contains, "/vazio"));
        Assert.Equal(@"o arquivo não está mais em C:\Outro\Lugar\F1.stl", lost.PartStep!.FileProblem);
        Assert.True(CamJobPart.IsStl("F1.STL"));
        Assert.False(CamJobPart.IsStl("F1.step"));
    }

    [Theory]
    [InlineData(0.5, 2.0, true)] // poucas células (o caso do .exe: 1 região de 0,0 cm³)
    [InlineData(50, 0.03, true)] // raso
    [InlineData(142, 2.0, false)] // o gouge real do chanfro da F1
    [InlineData(1, 0.05, false)] // nos limites: já é gouge
    public void Gouge_pequeno_vira_conferir_e_o_grande_continua_erro(double volume, double depth, bool small)
    {
        var grid = new HeightMap(0, 0, 1, 1, 0.31, 0, -10);
        CompareRegion g = new(CompareCell.Gouge, 1, volume, depth, 0, 0, 1, 1);
        var r = new CamStockCompareResult(grid, [CompareCell.Gouge], 0.31, volume, 0, 0, 1, [g]);
        Assert.True(r.HasGouge);
        Assert.Equal(depth, r.GougeDepth);
        Assert.Equal(small, r.SmallGouge);
    }
}
