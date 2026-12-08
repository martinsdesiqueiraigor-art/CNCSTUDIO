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

    // ── F2: operação, arquivo e pós ──

    /// <summary>O trabalho da T1 com a compensação dada nas operações de torneamento (desbaste T1 R0,8 e acabamento T2 R0,4).</summary>
    private static LatheJob T1With(NoseCompensation c, CamDialect dialect = CamDialect.Fanuc, bool externalOnly = false)
    {
        LatheJob job = T1Part.Job();
        job.Dialect = dialect;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            if (job.Operations[i].Turning is { } t && !(externalOnly && t.Internal))
            {
                job.Operations[i] = job.Operations[i] with { Turning = t with { Compensation = c } };
            }
        }

        return job;
    }

    private static string[] Lines(LatheBuild b) => b.Program.Split('\n');

    [Fact]
    public void No_computador_o_ciclo_leva_o_perfil_deslocado_da_ponta_teorica()
    {
        // TORNO-PERFIL-01 (autorizado pelo Igor em 29/11): só o desbaste e o acabamento externos; o INTERNO D18 fica como está
        LatheBuild none = LatheJobBuilder.Build(T1With(NoseCompensation.None, externalOnly: true));
        LatheBuild comp = LatheJobBuilder.Build(T1With(NoseCompensation.Computer, externalOnly: true));
        Assert.True(comp.Ok, string.Join("; ", comp.Errors));
        LatheCycle finish = comp.Operations.Select(o => o.Cycle).OfType<LatheCycle>().Single(c => !c.Rough);
        LatheProfile expected = LatheNoseCompensation.Apply(T1Part.Profile(), 0.4, false, LatheToolReference.TheoreticalTip).Profile!;
        Assert.Equal(expected.Segments.Count, finish.Profile.Segments.Count);
        Assert.NotEqual(none.Program, comp.Program);
        Assert.DoesNotContain(comp.Warnings, w => w.Contains("Sem compensação", StringComparison.Ordinal));
        Assert.DoesNotContain(Lines(comp), l => l.StartsWith("G4", StringComparison.Ordinal) && l.Length == 3);
        // só o desbaste e o acabamento mudam: faceamento, canal, rosca, furos e sangramento ficam iguais
        string Rest(LatheBuild b) => string.Join("\n", Lines(b).SkipWhile(l => !l.Contains("CANAL", StringComparison.OrdinalIgnoreCase) && !l.Contains("ALIVIO", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(Rest(none), Rest(comp));
    }

    [Fact]
    public void No_computador_sem_raio_ou_referencia_nao_gera_e_diz_o_motivo()
    {
        LatheJob job = T1With(NoseCompensation.Computer);
        int i = job.Operations.FindIndex(o => o.Tool.Number == 2);
        job.Operations[i] = job.Operations[i] with { Tool = job.Operations[i].Tool with { NoseRadius = null } };
        LatheBuild b = LatheJobBuilder.Build(job);
        Assert.False(b.Ok);
        Assert.Contains(b.Errors, e => e.Contains("Falta o raio da ponta", StringComparison.Ordinal));
    }

    [Fact]
    public void No_comando_Fanuc_G42_so_no_acabamento_e_linha_do_corretor()
    {
        LatheBuild b = LatheJobBuilder.Build(T1With(NoseCompensation.Controller));
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        string[] l = Lines(b);
        int g71 = Array.FindIndex(l, x => x.StartsWith("G71 P", StringComparison.Ordinal));
        Assert.DoesNotContain(l.Take(g71), x => x == "G42");
        // acabamento só (T2) em movimentos simples: G42 antes do perfil, G40 depois
        int on = Array.IndexOf(l, "G42"), off = Array.IndexOf(l, "G40");
        Assert.True(on > g71 && off > on, b.Program);
        Assert.Contains("(T2 COMPENSACAO NO COMANDO: R0.4 NO CORRETOR, PONTA 3)", l);
        Assert.DoesNotContain(l, x => x.StartsWith("(T1 COMPENSACAO", StringComparison.Ordinal)); // T1 só desbasta
        // o perfil sai igual ao "Nenhuma" (o comando compensa)
        Assert.Equal(LatheJobBuilder.Build(T1With(NoseCompensation.None)).Program.Split('\n').Count(x => x.StartsWith("G01", StringComparison.Ordinal)),
            l.Count(x => x.StartsWith("G01", StringComparison.Ordinal)));
    }

    [Fact]
    public void No_comando_G70_fica_entre_G42_e_G40_e_o_interno_usa_G41()
    {
        LatheJob job = T1With(NoseCompensation.Controller);
        int i = job.Operations.FindIndex(o => o.Turning is { Rough: true });
        job.Operations[i] = job.Operations[i] with { Turning = job.Operations[i].Turning! with { Finish = true } };
        string[] l = Lines(LatheJobBuilder.Build(job));
        int g70 = Array.FindIndex(l, x => x.StartsWith("G70", StringComparison.Ordinal));
        Assert.Equal(("G42", "G40"), (l[g70 - 1], l[g70 + 1]));

        var cycle = new LatheCycle(T1Part.Profile(), true, true, true, 2, 5, 1, 0.5, 0.2, 0, 0.2, 0.1) { ControllerCompensation = true };
        string internalProgram = LathePost.Generate([new LatheOperation("I", new LatheTool(7), 50, 2, [], cycle, [])], new LathePostOptions(CamDialect.Fanuc, Coolant: false));
        Assert.Contains("G41", internalProgram.Split('\n'));
    }

    [Fact]
    public void No_comando_Siemens_desbaste_e_acabamento_separados()
    {
        LatheJob job = T1With(NoseCompensation.Controller, CamDialect.Siemens);
        int i = job.Operations.FindIndex(o => o.Turning is { Rough: true });
        job.Operations[i] = job.Operations[i] with { Turning = job.Operations[i].Turning! with { Finish = true } };
        string[] l = Lines(LatheJobBuilder.Build(job));
        int on = Array.IndexOf(l, "G42");
        Assert.Contains(",1,,,", l[on - 1]);
        Assert.StartsWith("CYCLE95", l[on - 1]);
        Assert.Contains(",5,,,", l[on + 1]);
        Assert.Equal("G40", l[on + 2]);
    }

    [Fact]
    public void Nenhuma_gera_o_programa_de_antes_com_aviso_so_com_cone_ou_arco()
    {
        LatheBuild b = LatheJobBuilder.Build(T1With(NoseCompensation.None));
        // o perfil sai como está no desenho (o arco R2 do ombro sem deslocar), como antes da TNR-01
        Assert.Contains("N104 G02 X34. Z-25. I2. K0.", b.Program.Split('\n'));
        Assert.Contains("G02 X34. Z-25. I2. K0.", b.Program.Split('\n'));
        Assert.Contains(b.Warnings, w => w.StartsWith("Sem compensação do raio da ponta", StringComparison.Ordinal));

        LatheProfile cylinder = LatheProfile.From([Segment2.Line(P(0, 30), P(-20, 30)), Segment2.Line(P(-20, 30), P(-20, 40))], out _)!;
        LatheResult r = LatheOperations.Turning(cylinder, new LatheTool(1), 50, 40, new TurningParams(50));
        Assert.DoesNotContain(r.Operation!.Warnings, w => w.StartsWith("Sem compensação", StringComparison.Ordinal));
    }

    [Fact]
    public void Ferramenta_esquerda_avisa()
    {
        var tool = new LatheTool(1) { NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Left };
        LatheResult r = LatheOperations.Turning(T1Part.Profile(), tool, 50, 40, new TurningParams(50) { Compensation = NoseCompensation.Computer });
        Assert.Contains(r.Operation!.Warnings, w => w.Contains("Ferramenta esquerda", StringComparison.Ordinal));
    }

    [Fact]
    public void Arquivo_grava_a_compensacao_e_o_antigo_abre_nenhuma()
    {
        LatheJob job = T1With(NoseCompensation.Computer);
        string json = LatheJobJson.ToJson(job);
        Assert.Contains("\"compensation\": \"computador\"", json);
        LatheJob back = LatheJobJson.FromJson(json).Job!;
        Assert.All(back.Operations.Where(o => o.Turning is not null), o => Assert.Equal(NoseCompensation.Computer, o.Turning!.Compensation));
        Assert.Equal(json, LatheJobJson.ToJson(back));

        string old = LatheJobJson.ToJson(T1With(NoseCompensation.None));
        Assert.DoesNotContain("compensation", old);
        Assert.All(LatheJobJson.FromJson(old).Job!.Operations.Where(o => o.Turning is not null), o => Assert.Equal(NoseCompensation.None, o.Turning!.Compensation));
        Assert.False(LatheJobJson.FromJson(json.Replace("\"computador\"", "\"talvez\"")).Ok);
    }

    [Fact]
    public void Operacao_nova_da_tela_nasce_no_computador()
    {
        Assert.Equal(NoseCompensation.Computer, LatheJobInfo.NewBlank(LatheOpKind.Turning, false).Turning!.Compensation);
        Assert.Equal(NoseCompensation.None, LatheJobInfo.NewOperation(LatheOpKind.Turning, false).Turning!.Compensation);
    }

    [Fact]
    public void Linha_Info_da_operacao()
    {
        var t2 = new LatheTool(2) { NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip };
        Assert.Equal("compensação no computador R0,4 (ponta teórica)", NoseCompensations.Info(NoseCompensation.Computer, t2, false));
        Assert.Equal("compensação no comando (G41, R0,4 no corretor, só no acabamento)", NoseCompensations.Info(NoseCompensation.Controller, t2, true));
        Assert.StartsWith("sem compensação", NoseCompensations.Info(NoseCompensation.None, t2, false));
        Assert.Contains("falta o raio", NoseCompensations.Info(NoseCompensation.Computer, new LatheTool(2), false));
    }
}
