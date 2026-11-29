using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-TNR-01: compensação do raio da ponta no torneamento de perfil (no computador, no comando ou nenhuma).</summary>
public class TornoTnr01Tests
{
    private static Point2 P(double z, double d) => new(z, d / 2);

    /// <summary>Menor distância do ponto ao perfil (todos os trechos).</summary>
    private static double Dist(LatheProfile profile, Point2 p) => profile.Segments.Min(s => Contour.ClosestOnSegment(s, p).DistanceTo(p));

    private static List<Point2> Inside(LatheProfile path, LatheProfile profile) =>
        [.. path.Segments.SelectMany(s => s.Sample(0.02)).Where(p => p.X <= profile.Start.X + 1e-9 && p.X >= profile.End.X - 1e-9)];

    // ── F1: deslocamento ──

    [Theory]
    [InlineData(0.4)]
    [InlineData(0.8)]
    public void Centro_do_raio_anda_sempre_a_R_do_perfil_da_T1(double r)
    {
        LatheProfile profile = T1Part.Profile();
        NoseCompensationResult res = LatheNoseCompensation.Apply(profile, r, false, LatheToolReference.NoseCenter);
        Assert.True(res.Profile is not null, res.Error);
        foreach (Point2 p in Inside(res.Profile!, profile))
        {
            Assert.InRange(Dist(profile, p), r - 2e-3, r + 2e-3);
            Assert.True(p.Y > profile.Segments.SelectMany(s => s.Sample(0.02)).Where(q => Math.Abs(q.X - p.X) < 0.05).DefaultIfEmpty(p).Min(q => q.Y) - 1e-6,
                $"o centro passou para dentro do material em Z{p.X}");
        }
    }

    [Fact]
    public void Ponta_teorica_mantem_retas_paralelas_e_faces_e_muda_o_cone()
    {
        LatheProfile profile = T1Part.Profile();
        LatheProfile tip = LatheNoseCompensation.Apply(profile, 0.4, false, LatheToolReference.TheoreticalTip).Profile!;
        // cilindros: a ponta teórica corre no mesmo raio do perfil
        foreach (double d in new[] { 30.0, 40, 46 })
        {
            Assert.Contains(tip.Segments, s => !s.IsArc && Math.Abs(s.Start.Y - d / 2) < 1e-6 && Math.Abs(s.End.Y - d / 2) < 1e-6);
        }

        // face do ombro (Ø34 → Ø40 em Z−25): no mesmo Z
        Assert.Contains(tip.Segments, s => !s.IsArc && Math.Abs(s.Start.X + 25) < 1e-6 && Math.Abs(s.End.X + 25) < 1e-6);
        // cone Ø40 → Ø46 (Z−45 a Z−55): sai do lugar (no perfil ele não seria compensado)
        Segment2 cone = profile.Segments.Single(s => !s.IsArc && s.Start.X > s.End.X && s.Start.Y < s.End.Y && s.End.Y - s.Start.Y < 4 && s.Start.Y > 19);
        Assert.DoesNotContain(tip.Segments, s => !s.IsArc && s.Start.DistanceTo(cone.Start) < 1e-6 && s.End.DistanceTo(cone.End) < 1e-6);
        // no cone, a ponta teórica fica fora do perfil (é o centro deslocado de R para a placa e para dentro)
        Segment2 tipCone = tip.Segments.Single(s => !s.IsArc && Math.Abs((s.End - s.Start).Normalized().Cross((cone.End - cone.Start).Normalized())) < 1e-9 && s.Start.X < -44);
        Assert.True(Dist(profile, Mid(tipCone)) > 0.05);
    }

    private static Point2 Mid(Segment2 s) => new((s.Start.X + s.End.X) / 2, (s.Start.Y + s.End.Y) / 2);

    [Fact]
    public void Interno_desloca_para_o_raio_menor()
    {
        // furo Ø20 → cone até Ø24 → Ø24
        LatheProfile bore = LatheProfile.From([Segment2.Line(P(0, 20), P(-10, 20)), Segment2.Line(P(-10, 20), P(-14, 24)), Segment2.Line(P(-14, 24), P(-30, 24))], out _)!;
        LatheProfile center = LatheNoseCompensation.Apply(bore, 0.4, true, LatheToolReference.NoseCenter).Profile!;
        foreach (Point2 p in Inside(center, bore))
        {
            Assert.InRange(Dist(bore, p), 0.398, 0.402);
        }

        Assert.Contains(center.Segments, s => !s.IsArc && Math.Abs(s.Start.Y - 9.6) < 1e-6);
        LatheProfile tip = LatheNoseCompensation.Apply(bore, 0.4, true, LatheToolReference.TheoreticalTip).Profile!;
        Assert.Contains(tip.Segments, s => !s.IsArc && Math.Abs(s.Start.Y - 10) < 1e-6 && Math.Abs(s.End.Y - 10) < 1e-6);
    }

    [Fact]
    public void Raio_zero_devolve_o_mesmo_perfil()
    {
        LatheProfile profile = T1Part.Profile();
        Assert.Same(profile, LatheNoseCompensation.Apply(profile, 0, false, LatheToolReference.TheoreticalTip).Profile);
    }

    [Fact]
    public void Arco_concavo_menor_que_o_raio_da_ponta_da_erro_com_motivo()
    {
        LatheProfile profile = T1Part.Profile(); // arco R2 côncavo no ombro
        NoseCompensationResult res = LatheNoseCompensation.Apply(profile, 2.5, false, LatheToolReference.TheoreticalTip);
        Assert.Null(res.Profile);
        Assert.Contains("R2", res.Error);
        Assert.Contains("R2,5", res.Error);
    }

    [Fact]
    public void Referencia_de_bedame_nao_vale_na_compensacao()
    {
        Assert.NotNull(LatheNoseCompensation.Apply(T1Part.Profile(), 0.4, false, LatheToolReference.FrontEdge).Error);
    }
}
