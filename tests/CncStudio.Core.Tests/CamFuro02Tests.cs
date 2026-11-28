using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FURO-02: furo passante, a ponta da broca passa do fundo (Fusion: "Drill tip through bottom" + "Break-through depth").</summary>
public class CamFuro02Tests
{
    private static Point3 P(double x, double y, double z) => new(x, y, z);

    private static void Quad(List<(Point3, Point3, Point3)> t, Point3 a, Point3 b, Point3 c, Point3 d)
    {
        t.Add((a, b, c));
        t.Add((a, c, d));
    }

    private static void Wall(List<(Point3, Point3, Point3)> t, double cx, double r, double z0, double z1, int n = 48)
    {
        for (int i = 0; i < n; i++)
        {
            double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
            Point3 b0 = P(cx + (r * Math.Cos(a0)), r * Math.Sin(a0), z0), b1 = P(cx + (r * Math.Cos(a1)), r * Math.Sin(a1), z0);
            Quad(t, b0, P(b0.X, b0.Y, z1), P(b1.X, b1.Y, z1), b1);
        }
    }

    /// <summary>Placa 100×100×20 (topo Z 20, fundo Z 0) com um furo Ø9 passante em X−20 e um cego (fundo plano em Z 8) em X20.</summary>
    private static (MeshFeatures Features, TriangleMesh Mesh) Plate()
    {
        var t = new List<(Point3, Point3, Point3)>();
        Quad(t, P(-50, -50, 0), P(-50, 50, 0), P(50, 50, 0), P(50, -50, 0));
        Quad(t, P(-50, -50, 20), P(50, -50, 20), P(50, 50, 20), P(-50, 50, 20));
        Wall(t, -20, 4.5, 0, 20);
        Wall(t, 20, 4.5, 8, 20);
        for (int i = 0; i < 48; i++)
        {
            double a0 = 2 * Math.PI * i / 48, a1 = 2 * Math.PI * (i + 1) / 48;
            t.Add((P(20, 0, 8), P(20 + (4.5 * Math.Cos(a0)), 4.5 * Math.Sin(a0), 8), P(20 + (4.5 * Math.Cos(a1)), 4.5 * Math.Sin(a1), 8)));
        }

        var mesh = new TriangleMesh(t);
        return (MeshFeatures.Analyze(mesh), mesh);
    }

    [Fact]
    public void Furo_passante_do_3D_nasce_com_ponta_passa_e_saida_vazia()
    {
        (MeshFeatures f, TriangleMesh mesh) = Plate();
        HoleReport report = HoleRecognizer.Recognize(f, mesh);
        HoleGroup through = Assert.Single(report.Groups, g => g.Through);
        HoleGroup blind = Assert.Single(report.Groups, g => !g.Through);
        var job = new CamJob();
        CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, through.Faces, [], 20);
        CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, blind.Faces, [], 20);

        CamOperationSpec a = job.Operations[0], b = job.Operations[1];
        Assert.True(a.Drill!.TipThrough);
        Assert.Contains(CamJobInfo.DrillExitField, CamJobInfo.MissingFields(a));
        Assert.Contains(CamJobInfo.TipAngleField, CamJobInfo.MissingFields(a));
        Assert.False(b.Drill!.TipThrough);
        Assert.DoesNotContain(CamJobInfo.DrillExitField, CamJobInfo.MissingFields(b));
        Assert.DoesNotContain(CamJobInfo.TipAngleField, CamJobInfo.MissingFields(b));
    }

    private static CamJob DrillJob(DrillSpec drill)
    {
        var job = new CamJob { Name = "FURO", ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy };
        job.Contours.Add(CamJobPart.Circle(new Point2(20, 20), 4.5));
        CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Drilling, ContourSide.Outside, 0);
        job.Operations.Add(s with
        {
            Tool = new CamTool(4, 9, 1000, 100, 80, "Broca"), Levels = new CamLevels(10, 2, 0, -12, 13), Drill = drill,
            MissingFields = [], InvalidFields = [],
        });
        return job;
    }

    [Fact]
    public void Ponta_passa_fura_ate_fundo_menos_ponta_menos_saida()
    {
        // Ø9 de 118°: ponta 4,5 ÷ tan 59° = 2,704; saída 1 → Z −15,704
        JobBuild through = CamJobBuilder.Build(DrillJob(new DrillSpec() { TipThrough = true, Exit = 1, TipAngle = 118 }), null);
        Assert.True(through.Ok, string.Join("; ", through.Errors));
        Assert.Contains("Z-15.704", through.Program);
        Assert.Contains(through.Warnings, w => w.Contains("passa 3,704 mm abaixo do fundo", StringComparison.Ordinal));

        JobBuild atBottom = CamJobBuilder.Build(DrillJob(new DrillSpec()), null);
        Assert.Contains("Z-12.", atBottom.Program);
        Assert.DoesNotContain("Z-15.704", atBottom.Program);
        Assert.DoesNotContain(atBottom.Warnings, w => w.Contains("Furação passante", StringComparison.Ordinal));
    }

    [Fact]
    public void Ligar_ponta_passa_deixa_saida_e_angulo_vazios_e_trava_o_gerar()
    {
        CamJob job = DrillJob(new DrillSpec());
        job.Operations[0] = CamJobInfo.WithTipThrough(job.Operations[0], true);
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.False(b.Ok);
        Assert.Contains(b.Errors, e => e.Contains(CamJobInfo.DrillExitField, StringComparison.Ordinal));

        // desligado, os dois campos não contam
        job.Operations[0] = CamJobInfo.WithTipThrough(job.Operations[0], false);
        Assert.True(CamJobBuilder.Build(job, null).Ok);
    }

    [Fact]
    public void Macho_com_ponta_passa_da_erro()
    {
        CamJob job = DrillJob(new DrillSpec(DrillCycleKind.Tap) { TipThrough = true, Exit = 1, TipAngle = 118 });
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.False(b.Ok);
        Assert.Contains(b.Errors, e => e.Contains("macho", StringComparison.Ordinal));
    }

    [Fact]
    public void Ferramenta_do_banco_traz_o_angulo_da_ponta()
    {
        CamJob job = DrillJob(new DrillSpec());
        CamOperationSpec s = CamJobInfo.WithTipThrough(job.Operations[0], true);
        Assert.Contains(CamJobInfo.TipAngleField, CamJobInfo.MissingFields(s));
        s = ToolBankPick.Apply(s, new BankTool(4) { Name = "Broca 9", Diameter = 9, TipAngle = 118 });
        Assert.Equal(118, s.Drill!.TipAngle);
        Assert.DoesNotContain(CamJobInfo.TipAngleField, CamJobInfo.MissingFields(s));
        Assert.Contains(CamJobInfo.DrillExitField, CamJobInfo.MissingFields(s));
    }

    [Fact]
    public void Salvar_e_abrir_guarda_ponta_passa()
    {
        CamJob job = DrillJob(new DrillSpec(DrillCycleKind.Peck, 2) { TipThrough = true, Exit = 0.5, TipAngle = 135 });
        JobLoadResult again = CamJobJson.FromJson(CamJobJson.ToJson(job));
        Assert.True(again.Ok, again.Error);
        DrillSpec d = again.Job!.Operations[0].Drill!;
        Assert.True(d.TipThrough);
        Assert.Equal(0.5, d.Exit);
        Assert.Equal(135, d.TipAngle);
        Assert.Equal(CamJobBuilder.Build(job, null).Program, CamJobBuilder.Build(again.Job, null).Program);
    }
}
