using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-TORNO-01 S2: operações e ordem tiradas do perfil do torno.</summary>
public class LathePlanShapeTests
{
    private static LatheJob T1()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        job.Operations.Clear();
        return job;
    }

    private static LatheProfile Lines(params (double Z, double D)[] p) =>
        new([.. p.Skip(1).Select((q, i) => Segment2.Line(new Point2(p[i].Z, p[i].D / 2), new Point2(q.Z, q.D / 2)))]);

    [Fact]
    public void T1_da_as_oito_operacoes_na_ordem_de_maquina()
    {
        LathePlanShape shape = LathePlanShapes.Read(T1());

        Assert.Empty(shape.Missing);
        Assert.Equal(
            [LathePlanKind.Facing, LathePlanKind.RoughOutside, LathePlanKind.FinishOutside, LathePlanKind.CenterDrill, LathePlanKind.Drill, LathePlanKind.Inside, LathePlanKind.FaceGroove, LathePlanKind.Parting],
            shape.Steps.Select(s => s.Kind));
        Assert.Equal([LathePlanShapes.ThreadNote], shape.LeftOut);
    }

    [Fact]
    public void T1_tira_as_medidas_do_perfil()
    {
        LathePlanStep[] s = [.. LathePlanShapes.Read(T1()).Steps];

        Assert.Equal((50.0, 1.0, 0.0), (s[0].Diameter, s[0].TopZ, s[0].BottomZ));
        Assert.Equal((12.0, -33.605, LatheHoleEnd.Cone), (s[4].Diameter, s[4].BottomZ, s[4].HoleEnd));
        Assert.Equal(118, s[4].TipAngle!.Value, 0.1);
        Assert.Equal((12.0, -15.0), (s[5].Diameter, s[5].BottomZ));
        Assert.Equal(new LatheRegion(1, 3), s[5].Region);
        Assert.Equal((27.0, 21.0, -3.0), (s[6].Diameter, s[6].InnerDiameter, s[6].BottomZ));
        Assert.Equal((50.0, -70.0), (s[7].Diameter, s[7].BottomZ));
    }

    [Fact]
    public void Sem_perfil_ou_sem_barra_diz_o_que_falta()
    {
        LatheJob job = T1();
        job.Stock = null;
        LathePlanShape noBar = LathePlanShapes.Read(job);
        Assert.Empty(noBar.Steps);
        Assert.Equal(3, noBar.Missing.Count);

        job.Profile = null;
        Assert.Contains("Perfil", Assert.Single(LathePlanShapes.Read(job).Missing));
    }

    [Theory]
    [InlineData(45, 90, 1, "menor que a peça")]
    [InlineData(50, 90, -2, "atrás da face")]
    [InlineData(50, 60, 1, "antes do fim da peça")]
    public void Barra_que_nao_serve_para_a_peca_impede_o_plano(double diameter, double length, double face, string text)
    {
        LatheJob job = T1();
        job.Stock = new LatheJobStock(diameter, length, face);
        LathePlanShape shape = LathePlanShapes.Read(job);
        Assert.Empty(shape.Steps);
        Assert.Contains(text, Assert.Single(shape.Missing));
    }

    [Fact]
    public void Tubo_fica_fora()
    {
        LatheJob job = T1();
        job.Stock = job.Stock! with { Tube = true, InnerDiameter = 20 };
        Assert.Contains("tubo", Assert.Single(LathePlanShapes.Read(job).Missing));
    }

    [Fact]
    public void Peca_macica_na_face_do_bruto_e_barra_no_tamanho_so_torneia_por_fora()
    {
        LatheJob job = T1();
        (job.Bore, job.FaceProfile, job.Stock) = (null, null, new LatheJobStock(50, 70, 0));
        LathePlanShape shape = LathePlanShapes.Read(job);
        Assert.Equal([LathePlanKind.RoughOutside, LathePlanKind.FinishOutside], shape.Steps.Select(s => s.Kind));
        Assert.Contains(shape.LeftOut, t => t.StartsWith("Sangramento"));
    }

    [Fact]
    public void Furo_passante_reto_so_leva_broca()
    {
        LatheJob job = T1();
        (job.Bore, job.FaceProfile) = (Lines((0, 12), (-70, 12)), null);
        LathePlanStep[] holes = [.. LathePlanShapes.Read(job).Steps.Where(s => s.Kind is LathePlanKind.Drill or LathePlanKind.Inside)];
        LathePlanStep drill = Assert.Single(holes);
        Assert.Equal((LatheHoleEnd.Through, -70.0), (drill.HoleEnd, drill.BottomZ));
    }

    [Fact]
    public void Furo_de_fundo_plano_avisa_que_sobra_o_cone()
    {
        LatheJob job = T1();
        job.Bore = Lines((0, 12), (-30, 12), (-30, 0));
        LathePlanShape shape = LathePlanShapes.Read(job);
        Assert.Equal((LatheHoleEnd.Flat, -30.0), shape.Steps.Where(s => s.Kind == LathePlanKind.Drill).Select(s => (s.HoleEnd, s.BottomZ)).Single());
        Assert.Contains(shape.LeftOut, t => t.Contains("deixa o cone"));
    }

    [Fact]
    public void Furo_que_abre_para_dentro_fica_para_o_CAM()
    {
        LatheJob job = T1();
        job.Bore = Lines((0, 12), (-10, 12), (-10, 16), (-20, 16), (-20, 0));
        LathePlanShape shape = LathePlanShapes.Read(job);
        Assert.DoesNotContain(shape.Steps, s => s.Kind is LathePlanKind.CenterDrill or LathePlanKind.Drill or LathePlanKind.Inside);
        Assert.Contains(shape.LeftOut, t => t.Contains("rebaixo"));
    }

    [Fact]
    public void Canal_de_face_de_parede_inclinada_fica_para_o_CAM()
    {
        LatheJob job = T1();
        job.FaceProfile = Lines((0, 28), (0, 27), (-3, 25), (-3, 21), (0, 21), (0, 19));
        LathePlanShape shape = LathePlanShapes.Read(job);
        Assert.DoesNotContain(shape.Steps, s => s.Kind == LathePlanKind.FaceGroove);
        Assert.Contains(shape.LeftOut, t => t.StartsWith("Face:"));
    }
}
