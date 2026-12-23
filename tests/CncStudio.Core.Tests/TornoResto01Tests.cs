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

    // ---------- S2: operação, arquivo e builder ----------

    /// <summary>Rebaixo de 45°: a DCMT (30°) deixa resto, a VCMT (50°) alcança.</summary>
    internal static LatheProfile Undercut45() => P((0, 14), (-1, 15), (-20, 15), (-25, 10), (-30, 10), (-30, 18), (-60, 18));

    internal static LatheTool Dcmt => new(1, "Desbaste DCMT", 250, 3000) { Type = BankToolType.TurnExternal, IsoCode = "DCMT 11T308", HolderCode = "SDJCR 2525M11", NoseRadius = 0.8, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Right };

    internal static LatheTool Vcmt => new(2, "Resto VCMT", 300, 3000) { Type = BankToolType.TurnExternal, IsoCode = "VCMT 160404", HolderCode = "SVJCR 2525M16", NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Right };

    private static LatheOperationSpec Turn(LatheTool tool, LatheUndercut mode, bool restOnly = false) =>
        new(LatheOpKind.Turning, tool)
        {
            Label = restOnly ? "RESTO" : "DESBASTE",
            Turning = new TurningParams(40, false, true, true, 2, 1.5, 0.5, 0.2, 0.1, 0.25, 0.1) { Compensation = NoseCompensation.Computer, Undercut = mode, RestOnly = restOnly },
        };

    internal static LatheJob Job(LatheUndercut first = LatheUndercut.Reach, bool withRest = true)
    {
        var job = new LatheJob { Name = "EIXO REBAIXO", Profile = Undercut45(), Stock = new LatheJobStock(40, 64, 1) };
        job.Operations.Add(Turn(Dcmt, first));
        if (withRest)
        {
            job.Operations.Add(Turn(Vcmt, LatheUndercut.Reach, restOnly: true));
        }

        return job;
    }

    [Fact]
    public void Parar_onde_alcanca_segue_o_envelope_e_avisa_o_resto()
    {
        LatheOpResult r = LatheJobBuilder.BuildOperations(Job())[0];
        LatheOperation op = r.Result!.Operation!;
        Assert.Contains(op.Warnings, w => w.StartsWith("Fica resto em Z-20 a Z-28,7", StringComparison.Ordinal));
        // o ciclo (já compensado) não desce mais íngreme que 30°: nenhum trecho com queda > tan 30° (folga para os arcos da compensação)
        foreach (Segment2 g in op.Cycle!.Profile.Segments.Where(g => !g.IsArc && g.Start.X - g.End.X > 1e-6))
        {
            Assert.True((g.Start.Y - g.End.Y) / (g.Start.X - g.End.X) <= Tan30 + 1e-6, $"{g.Start} → {g.End}");
        }
    }

    [Fact]
    public void Mergulhar_avisa_a_aresta_de_tras_e_gera_como_antes()
    {
        LatheJob job = Job(LatheUndercut.Plunge, withRest: false);
        LatheOperation op = LatheJobBuilder.BuildOperations(job)[0].Result!.Operation!;
        Assert.Contains(op.Warnings, w => w.StartsWith("Rebaixo mais íngreme que a pastilha alcança (30°) em Z-20 a Z-28,7", StringComparison.Ordinal));
        LatheOperation old = LatheOperations.Turning(Undercut45(), Dcmt with { IsoCode = null }, 50, 40, job.Operations[0].Turning! with { Clearance = 2 }).Operation!;
        Assert.Equal(old.Cycle!.Profile.Segments, op.Cycle!.Profile.Segments);
    }

    [Fact]
    public void So_o_resto_corta_so_a_faixa_do_rebaixo()
    {
        LatheOpResult r = LatheJobBuilder.BuildOperations(Job())[1];
        Assert.True(r.Ok, r.Error);
        LatheCycle c = r.Result!.Operation!.Cycle!;
        Assert.Equal(-20 + 2, c.StartZ, 6);
        Assert.Equal(15 + 2, c.StartR, 6);
        Assert.DoesNotContain(r.Result.Operation!.Warnings, w => w.StartsWith("Fica resto", StringComparison.Ordinal));
        LatheRestPlan plan = LatheRest.Of(Job(), 1, Undercut45());
        Assert.Equal(30, plan.Angle, 6);
        Assert.Equal([0], plan.From);
        Assert.Equal(-20, plan.Region!.ZFront!.Value, 6);
        Assert.Equal(-20 - (5 / Tan30), plan.Region.ZBack!.Value, 3);
    }

    [Fact]
    public void So_o_resto_sem_resto_ou_sem_anterior_e_erro()
    {
        Assert.Equal(LatheRest.NothingLeft, LatheJobBuilder.BuildOperations(Job(LatheUndercut.Plunge))[1].Error);
        var job = new LatheJob { Profile = Undercut45() };
        job.Operations.Add(Turn(Vcmt, LatheUndercut.Reach, restOnly: true));
        Assert.Equal(LatheRest.NoPrevious, LatheJobBuilder.BuildOperations(job)[0].Error);
    }

    [Fact]
    public void Programa_com_resto_gera_e_a_pastilha_nao_corta_alem_da_ponta()
    {
        // SIM-TORNO-01: barra já faceada (este trabalho não tem faceamento); com a face em Z1 a simulação agora vê o sobremetal
        LatheJob job = Job();
        job.Stock = new LatheJobStock(40, 63, 0);
        LatheBuild build = LatheJobBuilder.Build(job);
        Assert.Empty(build.Errors);
        Assert.Contains("G71", build.Program, StringComparison.Ordinal);
        Simulation.TurningCheckResult shape = LatheJobValidation.ShapeChecks(build.Program)!;
        Assert.Empty(shape.BackEdge);

        // mergulhando com a DCMT, a simulação pela forma acusa a aresta de trás
        Simulation.TurningCheckResult plunge = LatheJobValidation.ShapeChecks(LatheJobBuilder.Build(Job(LatheUndercut.Plunge, withRest: false)).Program)!;
        Assert.NotEmpty(plunge.BackEdge);
    }

    [Fact]
    public void Arquivo_guarda_rebaixo_e_so_o_resto()
    {
        LatheJob job = Job();
        string json = LatheJobJson.ToJson(job);
        Assert.Contains("\"undercut\": \"alcance\"", json, StringComparison.Ordinal);
        Assert.Contains("\"restOnly\": true", json, StringComparison.Ordinal);
        LatheJob back = LatheJobJson.FromJson(json).Job!;
        Assert.Equal(LatheUndercut.Reach, back.Operations[0].Turning!.Undercut);
        Assert.False(back.Operations[0].Turning!.RestOnly);
        Assert.True(back.Operations[1].Turning!.RestOnly);
        Assert.Equal(json, LatheJobJson.ToJson(back));
    }

    [Fact]
    public void Arquivo_sem_os_campos_mergulha_como_antes()
    {
        LatheJob job = Job(LatheUndercut.Plunge, withRest: false);
        string json = LatheJobJson.ToJson(job);
        Assert.DoesNotContain("undercut", json, StringComparison.Ordinal);
        Assert.DoesNotContain("restOnly", json, StringComparison.Ordinal);
        Assert.Equal(LatheUndercut.Plunge, LatheJobJson.FromJson(json).Job!.Operations[0].Turning!.Undercut);
    }

    [Fact]
    public void Operacao_nova_da_tela_nasce_parando_onde_alcanca()
    {
        Assert.Equal(LatheUndercut.Reach, LatheJobInfo.NewBlank(LatheOpKind.Turning, false).Turning!.Undercut);
    }

    [Fact]
    public void T1_gera_o_mesmo_programa()
    {
        LatheJob job = LatheJobJson.FromJson(PecasTeste.T1Part.Read("T1.casillas-job")).Job!;
        Assert.Equal(PecasTeste.T1Part.Read("T1.nc").Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd(),
            LatheJobBuilder.Build(job, null, PecasTeste.T1Part.Bank()).Program.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd());
    }

    // ---------- S3: Validar ----------

    private static IReadOnlyList<LatheCheckItem> Lines(LatheJob job)
    {
        IReadOnlyList<LatheOpResult> items = LatheJobBuilder.BuildOperations(job);
        return [.. LatheJobValidation.Reach(job, items), .. LatheJobValidation.ThreadRelief(job, items), .. LatheJobValidation.BoringBar(job, items)];
    }

    private static LatheJob T1() => LatheJobJson.FromJson(PecasTeste.T1Part.Read("T1.casillas-job")).Job!;

    [Fact]
    public void T1_tem_as_tres_linhas_novas_certas()
    {
        IReadOnlyList<LatheCheckItem> lines = Lines(T1());
        Assert.All(lines, l => Assert.Equal(LatheCheckState.Ok, l.State));
        Assert.Equal(
            ["Alcance da pastilha: nenhum rebaixo fora do alcance", "Rosca com alívio: o fim do passe não bate em ressalto", "Balanço da barra interna: até 1,9×Ø (aço até 4×Ø)"],
            lines.Select(l => l.Text));
    }

    [Fact]
    public void Resto_cortado_por_operacao_seguinte_e_certo()
    {
        LatheCheckItem l = Assert.Single(LatheJobValidation.Reach(Job(), LatheJobBuilder.BuildOperations(Job())));
        Assert.Equal(LatheCheckState.Ok, l.State);
        Assert.Equal("Alcance: op. 2 corta o resto da op. 1 (Z-20 a Z-28,7 (9,2 mm²))", l.Text);
    }

    [Fact]
    public void Resto_sem_operacao_de_resto_avisa()
    {
        LatheJob job = Job(withRest: false);
        LatheCheckItem l = Assert.Single(LatheJobValidation.Reach(job, LatheJobBuilder.BuildOperations(job)));
        Assert.Equal(LatheCheckState.Warning, l.State);
        Assert.Equal("Op. 1: fica resto em Z-20 a Z-28,7 (9,2 mm²) sem operação \"Só o resto\" depois", l.Text);
        Assert.Equal(0, l.Operation);
    }

    [Fact]
    public void Mergulhar_avisa_a_aresta_e_sem_codigo_nao_confere()
    {
        LatheJob job = Job(LatheUndercut.Plunge, withRest: false);
        Assert.StartsWith("Op. 1: rebaixo mais íngreme que a pastilha (30°)", Assert.Single(LatheJobValidation.Reach(job, LatheJobBuilder.BuildOperations(job))).Text, StringComparison.Ordinal);
        job.Operations[0] = job.Operations[0] with { Tool = Dcmt with { IsoCode = null } };
        Assert.Equal("Op. 1: alcance da pastilha no rebaixo não conferido (falta o código da pastilha ou do suporte)",
            Assert.Single(LatheJobValidation.Reach(job, LatheJobBuilder.BuildOperations(job))).Text);
    }

    [Fact]
    public void Rosca_sem_alivio_avisa_o_ressalto()
    {
        LatheJob job = T1();
        int groove = job.Operations.FindIndex(o => o.Kind == LatheOpKind.Grooving);
        int thread = job.Operations.FindIndex(o => o.Kind == LatheOpKind.Threading);
        job.Operations[thread] = job.Operations[thread] with { Thread = job.Operations[thread].Thread! with { EndZ = -22 } };
        Assert.Equal(LatheCheckState.Ok, Assert.Single(LatheJobValidation.ThreadRelief(job, LatheJobBuilder.BuildOperations(job))).State);
        job.Operations[groove] = job.Operations[groove] with { Enabled = false };
        LatheCheckItem l = Assert.Single(LatheJobValidation.ThreadRelief(job, LatheJobBuilder.BuildOperations(job)));
        Assert.Equal(LatheCheckState.Warning, l.State);
        Assert.StartsWith($"Op. {thread + 1}: rosca sem alívio: o fim do passe (Z-24,3) bate no ressalto Ø", l.Text, StringComparison.Ordinal);
        Assert.EndsWith("Faça um canal de alívio ou encurte a rosca", l.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Barra_de_aco_acima_de_4_vezes_avisa()
    {
        var job = new LatheJob { Profile = P((0, 20), (-40, 20)), Bore = P((0, 8), (-40, 8)) };
        LatheTool bar = new(7, "Barra") { Type = BankToolType.TurnInternal, IsoCode = "CCMT 060204", HolderCode = "S08H-SCLCR06", NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Right };
        job.Operations.Add(new LatheOperationSpec(LatheOpKind.Turning, bar)
        {
            Turning = new TurningParams(12, true, true, true, 1, 1, 0.5, 0.2, 0.1, 0.15, 0.08) { Compensation = NoseCompensation.Computer },
        });
        LatheCheckItem l = Assert.Single(LatheJobValidation.BoringBar(job, LatheJobBuilder.BuildOperations(job)));
        Assert.Equal(LatheCheckState.Warning, l.State);
        Assert.Matches(@"^Op\. 1: balanço da barra 5(,\d)?×Ø \(S08H, até Z-40", l.Text);
        Assert.EndsWith("); barra de aço até 4×Ø", l.Text, StringComparison.Ordinal);
        job.Operations[0] = job.Operations[0] with { Tool = bar with { HolderCode = "E08H-SCLCR06" } };
        Assert.Contains("metal duro", Assert.Single(LatheJobValidation.BoringBar(job, LatheJobBuilder.BuildOperations(job))).Text, StringComparison.Ordinal);
    }
}
