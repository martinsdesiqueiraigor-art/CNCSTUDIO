using CncStudio.Core.Cam;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-RESTO-01: alcance da pastilha no rebaixo, resto e operação "Só o resto".</summary>
public class TornoResto01Tests
{
    private static readonly double Tan30 = Math.Tan(Math.PI / 6);

    internal static LatheProfile P(params (double Z, double R)[] pts) =>
        new([.. pts.Zip(pts.Skip(1), (a, b) => Segment2.Line(new Point2(a.Z, a.R), new Point2(b.Z, b.R)))]);

    /// <summary>Eixo da imagem de referência: Ø30 até Z-20, rebaixo de 60° até Ø20, fundo até Z-30, ressalto Ø36 até Z-60.</summary>
    internal static LatheProfile Undercut60() =>
        P((0, 14), (-1, 15), (-20, 15), (-20 - (5 / Math.Tan(Math.PI / 3)), 10), (-30, 10), (-30, 18), (-60, 18));

    private static LatheTool Tool(string iso, string holder, double? lead = null) =>
        new(1, "T") { IsoCode = iso, HolderCode = holder, LeadAngle = lead, NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Right };

    [Theory]
    [InlineData("DCMT 11T308", "SDJCR 2525M11", 30)]
    [InlineData("VCMT 160404", "SVJCR 2525M16", 50)]
    [InlineData("CCMT 060204", "S08H-SCLCR06", 3)]
    [InlineData("VCMT 160404", "SVVCN 2525M16", 70.5)]
    public void Angulo_pela_pastilha_e_pelo_suporte(string iso, string holder, double expected)
    {
        LatheReachAngle a = LatheReach.MaxAngle(Tool(iso, holder))!;
        Assert.Equal(expected, a.Degrees, 6);
    }

    [Fact]
    public void Angulo_de_posicao_do_cadastro_vale_mais_que_o_codigo()
    {
        Assert.Equal(180 - 107.5 - 35 - 2, LatheReach.MaxAngle(Tool("VCMT 160404", "SVJCR 2525M16", 107.5))!.Degrees, 6);
    }

    [Fact]
    public void Sem_pastilha_ou_sem_suporte_ou_redonda_nao_confere()
    {
        Assert.Null(LatheReach.MaxAngle(Tool("", "SDJCR 2525M11")));
        Assert.Null(LatheReach.MaxAngle(Tool("DCMT 11T308", "")));
        Assert.Null(LatheReach.MaxAngle(Tool("RCMT 1204M0", "SRDCN 2525M12")));
    }

    [Fact]
    public void Descricao_do_angulo()
    {
        Assert.Equal("30° (DCMT 55°, suporte SDJCR 93°)", LatheReach.MaxAngle(Tool("DCMT 11T308", "SDJCR 2525M11"))!.Describe());
    }

    [Fact]
    public void Rebaixo_de_60_com_pastilha_de_30_deixa_resto_triangular()
    {
        LatheReachResult r = LatheReach.Envelope(Undercut60(), 30, false);
        LatheRestArea rest = Assert.Single(r.Rest);
        double zEnd = -20 - (5 / Tan30);
        Assert.Equal(-20, rest.ZFront, 3);
        Assert.Equal(zEnd, rest.ZBack, 3);
        double expected = 0.5 * 5 * (zEnd - (-20 - (5 / Math.Tan(Math.PI / 3)))) * -1;
        Assert.Equal(expected, rest.Area, 2);
        // envelope: Ø30 até Z-20, reta a 30° até o fundo, fundo, ressalto
        Assert.Contains(r.Envelope.Segments, s => !s.IsArc && s.Start.DistanceTo(new Point2(-20, 15)) < 1e-6 && Math.Abs(s.End.X - zEnd) < 1e-3 && Math.Abs(s.End.Y - 10) < 1e-6);
        Assert.Equal(new Point2(0, 14), r.Envelope.Start);
        Assert.Equal(new Point2(-60, 18), r.Envelope.End);
        Assert.Equal("Z-20 a Z-28,7 (14,4 mm²)", LatheReach.Describe(r.Rest));
    }

    [Fact]
    public void Pastilha_que_alcanca_nao_deixa_resto()
    {
        LatheProfile p = Undercut60();
        LatheReachResult r = LatheReach.Envelope(p, 61, false);
        Assert.Empty(r.Rest);
        Assert.Same(p, r.Envelope);
    }

    [Fact]
    public void Parede_a_90_graus()
    {
        LatheProfile p = P((0, 15), (-20, 15), (-20, 10), (-30, 10), (-30, 18), (-60, 18));
        LatheRestArea rest = Assert.Single(LatheReach.Envelope(p, 30, false).Rest);
        Assert.Equal(0.5 * 5 * (5 / Tan30), rest.Area, 2);
    }

    [Fact]
    public void Perfil_que_termina_descendo_fecha_no_fim()
    {
        LatheProfile p = P((0, 15), (-20, 15), (-25, 10));
        LatheReachResult r = LatheReach.Envelope(p, 30, false);
        LatheRestArea rest = Assert.Single(r.Rest);
        Assert.Equal(0.5 * 5 * (5 - (5 * Tan30)), rest.Area, 2);
        Assert.Equal(-25, r.Envelope.End.X, 6);
        Assert.Equal(15 - (5 * Tan30), r.Envelope.End.Y, 6);
    }

    [Fact]
    public void Interno_o_rebaixo_e_o_raio_crescer()
    {
        LatheProfile p = P((0, 6), (-10, 6), (-10, 9), (-20, 9), (-20, 6), (-30, 6));
        LatheReachResult r = LatheReach.Envelope(p, 3, true);
        LatheRestArea rest = Assert.Single(r.Rest);
        double rise = 10 * Math.Tan(3 * Math.PI / 180);
        Assert.Equal((10 * 3) - (0.5 * 10 * rise), rest.Area, 2);
        Assert.Equal(-10, rest.ZFront, 6);
        Assert.Equal(-20, rest.ZBack, 6);
        // o mesmo perfil por fora não tem rebaixo (o raio só cresce rumo à placa até Z-20, e a descida a 90° fica no fim)
        Assert.Empty(LatheReach.Envelope(P((0, 6), (-10, 6), (-10, 9), (-20, 9)), 3, false).Rest);
    }

    [Fact]
    public void Arco_convexo_parte_onde_a_tangente_passa_do_angulo()
    {
        // quarto de círculo R5 descendo de (−20, 15) a (−25, 10), centro (−20, 10): tangente vai de 0° a 90°
        var arc = Segment2.Arc(new Point2(-20, 15), new Point2(-25, 10), new Point2(-20, 10), true);
        var p = new LatheProfile([Segment2.Line(new Point2(0, 15), new Point2(-20, 15)), arc, Segment2.Line(new Point2(-25, 10), new Point2(-40, 10))]);
        LatheReachResult r = LatheReach.Envelope(p, 30, false);
        LatheRestArea rest = Assert.Single(r.Rest);
        // parte em 30° do arco: z = −20 − 5·sin30 = −22,5
        Assert.InRange(rest.ZFront, -22.6, -22.35);
        Assert.True(r.Envelope.Segments.Count(s => s.IsArc) == 1);
    }

    [Fact]
    public void Perfil_da_T1_nao_tem_resto()
    {
        LatheJob job = LatheJobJson.FromJson(PecasTeste.T1Part.Read("T1.casillas-job")).Job!;
        Assert.Empty(LatheReach.Envelope(job.Profile!, 30, false).Rest);
        Assert.Empty(LatheReach.Envelope(job.Bore!, 3, true).Rest);
    }
}
