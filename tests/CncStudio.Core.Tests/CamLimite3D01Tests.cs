using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-LIMITE3D-01: limite de área (contorno do Trabalho) no desbaste e no acabamento 3D, com contenção e folga.</summary>
public class CamLimite3D01Tests
{
    // cúpula (meia esfera) de raio r com centro da base em (cx, cy, zb)
    private static TriangleMesh Dome(double cx, double cy, double zb, double r, int n = 24)
    {
        var tris = new List<(Point3, Point3, Point3)>();
        Point3 P(int i, int j)
        {
            double phi = Math.PI / 2 * i / n, th = 2 * Math.PI * j / (2 * n);
            return new Point3(cx + (r * Math.Cos(phi) * Math.Cos(th)), cy + (r * Math.Cos(phi) * Math.Sin(th)), zb + (r * Math.Sin(phi)));
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2 * n; j++)
            {
                tris.Add((P(i, j), P(i, j + 1), P(i + 1, j + 1)));
                tris.Add((P(i, j), P(i + 1, j + 1), P(i + 1, j)));
            }
        }

        return new TriangleMesh(tris);
    }

    private static readonly TriangleMesh Cupula = Dome(30, 20, -15, 15);

    private static BankTool Flat10 => new(1) { Name = "Topo D10", Diameter = 10, Type = BankToolType.EndMill };

    private static BankTool Ball6 => new(2) { Name = "Esferica D6", Diameter = 6, Type = BankToolType.BallEndMill };

    // trabalho de referência com a cúpula e um círculo Ø20 em volta do centro dela como limite (o último contorno)
    private static CamJob Job(JobOpKind kind, BankTool bankTool, bool withLimit, Func<Surface3DParams, Surface3DParams>? tweak = null)
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", "fresa-bloco-siemens.casillas-job")).Replace("\r\n", "\n")).Job!;
        job.PartMesh = Cupula;
        job.Contours.Add(Contour.Circle(new Point2(30, 20), 10));
        int limit = job.Contours.Count - 1;
        CamOperationSpec s = CamJobInfo.NewOperation(kind, ContourSide.Outside, -1) with { Levels = new CamLevels(50, 2, 0, -15, 3), ContourIndex = withLimit ? limit : -1 };
        s = ToolBankPick.Apply(s, bankTool);
        s = CamJobInfo.SetMissing(CamJobInfo.SetMissing(CamJobInfo.SetMissing(CamJobInfo.SetMissing(s, CamJobInfo.Surface3DStepOverField, false),
            CamJobInfo.Surface3DWallField, false), CamJobInfo.Surface3DFloorField, false), CamJobInfo.Surface3DToleranceField, false);
        s = kind == JobOpKind.Rough3D ? CamSurface3D.WithEntry(s, Cam3D.RoughEntryKind.Plunge) : s; // CAM-DESBASTE-ENTRADAS-01: a entrada é obrigatória
        Surface3DParams p = s.Surface3D! with { StepOver = 2, Tolerance = 0.02, WallStock = 0.3, FloorStock = 0.3 };
        s = s with { Tool = s.Tool with { SpindleRpm = 3000, FeedXY = 800, FeedZ = 300 }, Surface3D = tweak is null ? p : tweak(p) };
        job.Operations.Clear();
        job.Operations.Add(s);
        return job;
    }

    private static double MaxFeedRadius(CamOperation op) =>
        op.Moves.Where(m => m.Kind == MoveKind.Feed).Max(m => Math.Sqrt(((m.X - 30) * (m.X - 30)) + ((m.Y - 20) * (m.Y - 20))));

    [Fact]
    public void Acabamento_fica_dentro_do_limite_conforme_a_contencao_e_a_folga()
    {
        // ferramenta inteira dentro: centro até 10 − 3 = 7
        JobBuild inside = CamJobBuilder.Build(Job(JobOpKind.Finish3D, Ball6, true), null);
        Assert.True(inside.Ok, string.Join("; ", inside.Errors));
        Assert.InRange(MaxFeedRadius(inside.Operations[0]), 6.5, 7 + 0.01);
        Assert.Contains(inside.Operations[0].Warnings, w => w.StartsWith("Limite: contorno", StringComparison.Ordinal));

        // centro até o limite: 10
        JobBuild center = CamJobBuilder.Build(Job(JobOpKind.Finish3D, Ball6, true, p => p with { Containment = BoundaryContainment.Center }), null);
        Assert.InRange(MaxFeedRadius(center.Operations[0]), 9.5, 10 + 0.01);

        // folga −2 com a ferramenta dentro: 10 − 3 − 2 = 5
        JobBuild offset = CamJobBuilder.Build(Job(JobOpKind.Finish3D, Ball6, true, p => p with { BoundaryOffset = -2 }), null);
        Assert.InRange(MaxFeedRadius(offset.Operations[0]), 4.5, 5 + 0.01);

        // sem limite: varre a cúpula inteira (até o raio da cúpula), bem mais movimentos
        JobBuild whole = CamJobBuilder.Build(Job(JobOpKind.Finish3D, Ball6, false), null);
        Assert.True(MaxFeedRadius(whole.Operations[0]) > 14);
        Assert.True(whole.Operations[0].Moves.Count > 2 * inside.Operations[0].Moves.Count);
    }

    [Fact]
    public void Sem_limite_o_programa_e_o_de_antes()
    {
        CamJob job = Job(JobOpKind.Finish3D, Ball6, false);
        JobBuild built = CamJobBuilder.Build(job, null);
        CamOperationSpec s = job.Operations[0];
        OperationResult direct = SurfaceFinish.Raster(Cupula, s.Tool, s.Levels, new SurfaceParams(2, 0.02, CamSurface3D.SampleStep));
        Assert.Equal(direct.Operation!.Moves, built.Operations[0].Moves);
    }

    [Fact]
    public void Desbaste_so_corta_dentro_do_limite()
    {
        JobBuild r = CamJobBuilder.Build(Job(JobOpKind.Rough3D, Flat10, true, p => p with { Containment = BoundaryContainment.Center, BoundaryOffset = 8 }), null);
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        // limite Ø20 + folga 8 = raio 18, centro até ele
        Assert.InRange(MaxFeedRadius(r.Operations[0]), 16, 18 + 0.01);
        Assert.Contains(r.Operations[0].Warnings, w => w.StartsWith("Área em XY = o limite", StringComparison.Ordinal));

        // sem limite, começa fora do bruto (X < −5)
        JobBuild whole = CamJobBuilder.Build(Job(JobOpKind.Rough3D, Flat10, false), null);
        Assert.True(whole.Operations[0].Moves.Where(q => q.Kind != MoveKind.Rapid).Min(q => q.X) < -5);
    }

    [Fact]
    public void Limite_que_nao_cabe_aberto_ou_inexistente_nao_gera()
    {
        // Ø10 dentro do Ø20 com a ferramenta inteira dentro e folga −6: não sobra área
        JobBuild small = CamJobBuilder.Build(Job(JobOpKind.Rough3D, Flat10, true, p => p with { BoundaryOffset = -6 }), null);
        Assert.Contains(small.Errors, e => e.Contains("não cabe dentro do limite", StringComparison.Ordinal));

        CamJob open = Job(JobOpKind.Finish3D, Ball6, true);
        open.Contours[^1] = new Contour([Segment2.Line(new Point2(0, 0), new Point2(50, 0))]);
        Assert.Contains(CamJobBuilder.Build(open, null).Errors, e => e.Contains("contorno fechado", StringComparison.Ordinal));

        CamJob missing = Job(JobOpKind.Finish3D, Ball6, true);
        missing.Operations[0] = missing.Operations[0] with { ContourIndex = 99 };
        Assert.Contains(missing.Validate(), e => e.Contains("contorno do limite não existe", StringComparison.Ordinal));
    }

    [Fact]
    public void Arquivo_guarda_contencao_e_folga_so_quando_diferem_do_padrao()
    {
        CamJob plain = Job(JobOpKind.Finish3D, Ball6, true);
        string json = CamJobJson.ToJson(plain);
        Assert.DoesNotContain("contencao", json, StringComparison.Ordinal);
        Assert.DoesNotContain("folgaLimite", json, StringComparison.Ordinal);

        CamJob set = Job(JobOpKind.Finish3D, Ball6, true, p => p with { Containment = BoundaryContainment.Center, BoundaryOffset = 1.5 });
        CamOperationSpec s = CamJobJson.FromJson(CamJobJson.ToJson(set)).Job!.Operations[0];
        Assert.Equal((BoundaryContainment.Center, 1.5, set.Contours.Count - 1), (s.Surface3D!.Containment, s.Surface3D.BoundaryOffset, s.ContourIndex));

        CamOperationSpec again = CamJobJson.FromJson(json).Job!.Operations[0];
        Assert.Equal((BoundaryContainment.Inside, 0.0), (again.Surface3D!.Containment, again.Surface3D.BoundaryOffset));
    }
}
