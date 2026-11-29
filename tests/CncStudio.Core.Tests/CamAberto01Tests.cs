using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ABERTO-01: bolsão com a borda de fora aberta só em parte (trechos sem parede vão até o bruto).</summary>
public class CamAberto01Tests
{
    private static Point3 P(double x, double y, double z) => new(x, y, z);

    private static void Quad(List<(Point3, Point3, Point3)> t, Point3 a, Point3 b, Point3 c, Point3 d)
    {
        t.Add((a, b, c));
        t.Add((a, c, d));
    }

    // bloco 0..60 × 0..50 de topo Z0; bolsão 20 × 30 (X20..40, Y20..50) até Z−8, aberto no lado Y50 (borda da peça)
    private static TriangleMesh Block(bool bossBeyond = false)
    {
        var t = new List<(Point3, Point3, Point3)>();
        // fundo do bolsão
        Quad(t, P(20, 20, -8), P(40, 20, -8), P(40, 50, -8), P(20, 50, -8));
        // paredes X20, X40 e Y20 sobem até o topo
        Quad(t, P(20, 20, -8), P(20, 50, -8), P(20, 50, 0), P(20, 20, 0));
        Quad(t, P(40, 50, -8), P(40, 20, -8), P(40, 20, 0), P(40, 50, 0));
        Quad(t, P(40, 20, -8), P(20, 20, -8), P(20, 20, 0), P(40, 20, 0));
        // topo em volta do bolsão
        Quad(t, P(0, 0, 0), P(60, 0, 0), P(60, 20, 0), P(0, 20, 0));
        Quad(t, P(0, 20, 0), P(20, 20, 0), P(20, 50, 0), P(0, 50, 0));
        Quad(t, P(40, 20, 0), P(60, 20, 0), P(60, 50, 0), P(40, 50, 0));
        // face Y50 da peça desce do fundo do bolsão até Z−20
        Quad(t, P(20, 50, -20), P(40, 50, -20), P(40, 50, -8), P(20, 50, -8));
        if (bossBeyond)
        {
            // ressalto fora da peça, depois do lado aberto (Y56..60), acima do fundo
            Quad(t, P(15, 56, -2), P(45, 56, -2), P(45, 60, -2), P(15, 60, -2));
        }

        return new TriangleMesh(t);
    }

    private static CamJob Job(TriangleMesh mesh)
    {
        var job = new CamJob { Name = "ABERTO", ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy };
        job.PartStep = CamJobPart.Import("C:/pecas/peca.step", mesh, [], false);
        job.PartMesh = mesh;
        job.SetStock(new JobStock(-2, -2, 64, 64, 22), null);
        MeshFeatures f = MeshFeatures.Analyze(mesh);
        MeshFace floor = f.Faces.Where(x => x.Kind == FaceKind.Plane && x.Normal.Z > 0.99 && Math.Abs(x.Center.Z + 8) < 0.5).OrderByDescending(x => x.Area).First();
        (IReadOnlyList<int> made, string? error) = CamJobFromGeometry.Add(job, JobOpKind.Pocket, f, [floor], [], 0);
        Assert.Null(error);
        CamOperationSpec s = job.Operations[made[0]];
        job.Operations[made[0]] = s with { Tool = new CamTool(1, 6, 8000, 1200, 300, "T1"), MissingFields = [], InvalidFields = [] };
        return job;
    }

    [Fact]
    public void Lado_sem_parede_vai_ate_o_bruto_e_as_paredes_ficam()
    {
        CamJob job = Job(Block());
        Assert.Equal(PocketBorder.Mixed, job.Operations[0].Geometry!.Border);
        JobBuild build = CamJobBuilder.Build(job, null);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        IReadOnlyList<ToolMove> cut = [.. build.Operations[0].Moves.Where(m => m.Kind != MoveKind.Rapid && m.Z < -7.5)];
        // paredes X20, X40 e Y20: o centro da Ø6 fica a 3 mm delas
        Assert.All(cut, m => Assert.InRange(m.X, 23 - 1e-6, 37 + 1e-6));
        Assert.All(cut, m => Assert.True(m.Y >= 23 - 1e-6, $"passou da parede Y20: Y{m.Y}"));
        // pelo lado Y50 passa a peça e o bruto (Y62) até o bruto + raio + 1
        Assert.Contains(cut, m => m.Y > 62);
        Assert.All(cut, m => Assert.True(m.Y <= 62 + 3 + 1 + 1e-6, $"longe demais: Y{m.Y}"));
    }

    [Fact]
    public void Material_depois_do_lado_aberto_nao_gera()
    {
        JobBuild build = CamJobBuilder.Build(Job(Block(bossBeyond: true)), null);
        Assert.Contains(build.Errors, e => e.Contains(PocketOpenSides.Blocked, StringComparison.Ordinal));
    }

    [Fact]
    public void Lista_de_lacos_mostra_a_borda_parcialmente_aberta()
    {
        TriangleMesh mesh = Block();
        MeshFeatures f = MeshFeatures.Analyze(mesh);
        MeshFace floor = f.Faces.Where(x => x.Kind == FaceKind.Plane && x.Normal.Z > 0.99 && Math.Abs(x.Center.Z + 8) < 0.5).OrderByDescending(x => x.Area).First();
        IReadOnlyList<LoopItem> items = PocketLoopReport.Describe(f, [floor]);
        Assert.Equal(LoopRole.PartlyOpenBorder, items[0].Role);
        Assert.Contains("borda parcialmente aberta", PocketLoopReport.Summary(items), StringComparison.Ordinal);
        Assert.Equal(0xF08A24u, PocketLoopReport.ColorOf(LoopRole.PartlyOpenBorder));
    }
}
