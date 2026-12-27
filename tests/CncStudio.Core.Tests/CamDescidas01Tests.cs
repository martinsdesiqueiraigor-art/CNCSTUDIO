using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESCIDAS-01: corte da broca no Assist, pré-furo que não abre espaço para a fresa e rápido entre operações da mesma ferramenta.</summary>
public class CamDescidas01Tests
{
    private static readonly CamTool Mill = new(1, 10, 3000, 1000, 300, "Fresa D10");
    private static readonly MaterialEntry Aluminum = new("Alumínio", MaterialGroup.Aluminum, 300, 0.2, 1.0);

    private static CamJob Job(CamDialect dialect = CamDialect.Fanuc)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Name = "D", Dialect = dialect };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 40));
        job.Contours.Add(Contour.Circle(new Point2(30, 20), 5));
        job.Contours.Add(Contour.Rectangle(100, 0, 20, 20));
        job.Contours.Add(Contour.Circle(new Point2(110, 10), 4));
        return job;
    }

    // ---------------------------------------------------------------- pré-furo

    private static CamOperationSpec Hole(double diameter, double bottom, DrillSpec? drill = null) =>
        new(JobOpKind.Drilling, new CamTool(2, diameter, 1000, 100, 80, "Broca"), new CamLevels(20, 2, 0, bottom, 5)) { ContourIndex = 1, Drill = drill ?? new DrillSpec { TipAngle = 118 } };

    private static OperationResult PocketAfter(CamOperationSpec[] holes, PocketParams? p = null, params CamOperationSpec[] later)
    {
        CamJob job = Job();
        job.Operations.AddRange(holes);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, Mill, new CamLevels(20, 2, 0, -10, 10)) { ContourIndex = 0, PocketParams = p ?? new PocketParams { Entry = PocketEntry.PreDrill } });
        job.Operations.AddRange(later);
        return CamJobBuilder.BuildOperations(job, null)[holes.Length].Result!;
    }

    [Theory]
    [InlineData(3, -1, "Ø3 da operação 1 é menor que a fresa Ø10")] // o caso da auditoria (A6)
    [InlineData(9.5, -30, "menor que a fresa")]
    [InlineData(10, -5, "só até Z-2")]
    [InlineData(12, -10, "só até Z-7")] // a ponta chega ao fundo, mas o cone dela sobra
    public void Pre_furo_que_nao_abre_espaco_e_recusado_com_o_motivo(double diameter, double bottom, string why)
    {
        OperationResult r = PocketAfter([Hole(diameter, bottom)]);
        Assert.False(r.Ok);
        Assert.Contains(why, r.Error);
        Assert.Contains("hélice", r.Error);
    }

    [Fact]
    public void Pre_furo_que_abre_espaco_continua_valendo()
    {
        foreach (CamOperationSpec hole in new[]
        {
            Hole(10, -13.01), Hole(12, -13.01),
            Hole(12, -10, new DrillSpec { TipThrough = true, TipAngle = 118 }),
            Hole(10, -10, new DrillSpec(DrillCycleKind.BoreFeed)), // mandrilhar não tem ponta
        })
        {
            OperationResult r = PocketAfter([hole]);
            Assert.True(r.Ok, r.Error);
            Assert.Contains(r.Operation!.Moves, m => m.Kind == MoveKind.Feed && m.X == 30 && m.Y == 20 && m.Z == -10);
        }
    }

    [Fact]
    public void Furo_de_centro_antes_da_broca_nao_atrapalha_e_furo_depois_nao_conta()
    {
        Assert.True(PocketAfter([Hole(3, -1), Hole(10, -14)]).Ok);
        Assert.Equal(CamJobBuilder.NoPreDrill, PocketAfter([], null, Hole(10, -14)).Error);
    }

    [Fact]
    public void Furo_desligado_ou_de_onde_nao_se_chega_ao_primeiro_passe_e_recusado()
    {
        Assert.Equal(CamJobBuilder.NoPreDrill, PocketAfter([Hole(10, -14) with { Enabled = false }]).Error);
        CamJob job = Job();
        job.Contours[1] = Contour.Circle(new Point2(2, 38), 5); // encostado no canto: a fresa não cabe ali
        job.Operations.Add(Hole(10, -14));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, Mill, new CamLevels(20, 2, 0, -10, 10)) { ContourIndex = 0, PocketParams = new PocketParams { Entry = PocketEntry.PreDrill } });
        Assert.Contains("sai do bolsão", CamJobBuilder.BuildOperations(job, null)[1].Error);
    }

    [Fact]
    public void Sem_o_angulo_da_ponta_pede_o_dado_e_ele_vai_no_arquivo()
    {
        Assert.Contains("falta o ângulo da ponta", PocketAfter([Hole(10, -14, new DrillSpec())]).Error);
        CamJob job = Job();
        job.Operations.Add(Hole(10, -14));
        Assert.Equal(118, CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!.Operations[0].Drill!.TipAngle);
    }

    [Fact]
    public void Adaptativo_recusa_o_furo_pequeno_ou_entra_em_helice_e_avisa()
    {
        var p = new PocketParams(60, 0, 2) { Strategy = PocketStrategy.Adaptive, Entry = PocketEntry.PreDrill, OptimalLoad = 1.5 };
        Assert.Contains("menor que a fresa", PocketAfter([Hole(3, -1)], p).Error);
        OperationResult helix = PocketAfter([Hole(3, -1)], p with { HelixDiameter = 12, HelixPitch = 1 });
        Assert.True(helix.Ok, helix.Error);
        Assert.Contains(helix.Operation!.Warnings, w => w.Contains("menor que a fresa") && w.Contains("saiu em hélice"));
        Assert.True(FirstCutIsNotStraight(helix.Operation!.Moves));
    }

    [Fact]
    public void Com_ilha_so_o_primeiro_anel_desce_reto()
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Name = "I" };
        job.Contours.AddRange([Contour.Rectangle(0, 0, 160, 120), Contour.Circle(new Point2(80, 90), 5), Contour.Rectangle(70, 40, 10, 10)]);
        job.Operations.Add(Hole(10, -14));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, Mill, new CamLevels(20, 2, 0, -10, 10))
        {
            ContourIndex = 0, Geometry = new GeoSource([], LoopFilter.Auto, [0, 2]), PocketParams = new PocketParams { Entry = PocketEntry.PreDrill },
        });
        OperationResult r = CamJobBuilder.BuildOperations(job, null)[1].Result!;
        Assert.True(r.Ok, r.Error);
        CamOperation op = r.Operation!;
        ToolMove[] straight = [.. StraightPlunges(op.Moves).Where(m => m.Z < -1)];
        Assert.Equal((80, 90), (straight[0].X, straight[0].Y));
        // as outras descidas retas caem em cima do caminho já cortado nesta altura, nunca no material cheio
        List<ToolMove> all = [.. op.Moves];
        Assert.All(straight.Skip(1), m => Assert.True(CutBefore(all, m) < 0.5, $"desce reto a {CutBefore(all, m):0.##} mm do caminho já cortado"));
    }

    /// <summary>Distância de <paramref name="plunge"/> ao caminho já cortado antes dele na mesma altura.</summary>
    private static double CutBefore(List<ToolMove> moves, ToolMove plunge)
    {
        double best = double.PositiveInfinity;
        int end = moves.FindIndex(m => ReferenceEquals(m, plunge) || m.Equals(plunge));
        for (int i = 1; i < end; i++)
        {
            ToolMove a = moves[i - 1], b = moves[i];
            if (Math.Abs(a.Z - plunge.Z) > 1e-6 || Math.Abs(b.Z - plunge.Z) > 1e-6)
            {
                continue;
            }

            Contour path = new([b.IsArc ? Segment2.Arc(a.XY, b.XY, b.Center, b.Kind == MoveKind.ArcCcw) : Segment2.Line(a.XY, b.XY)]);
            List<Point2> points = path.Sample();
            for (int k = 1; k < points.Count; k++)
            {
                for (int t = 0; t <= 200; t++)
                {
                    best = Math.Min(best, plunge.XY.DistanceTo(points[k - 1] + ((points[k] - points[k - 1]) * (t / 200.0))));
                }
            }
        }

        return best;
    }

    private static IEnumerable<ToolMove> StraightPlunges(IReadOnlyList<ToolMove> moves) =>
        moves.Zip(moves.Skip(1)).Where(t => t.Second.Kind == MoveKind.Feed && t.Second.Z < t.First.Z - 1e-6 && t.Second.XY.DistanceTo(t.First.XY) < 1e-6).Select(t => t.Second);

    /// <summary>A primeira descida abaixo do topo anda em X/Y (hélice ou rampa); o acabamento depois desce reto no que já está limpo.</summary>
    private static bool FirstCutIsNotStraight(IReadOnlyList<ToolMove> moves)
    {
        int i = Enumerable.Range(1, moves.Count - 1).First(k => moves[k].Z < -1e-6);
        return moves[i].XY.DistanceTo(moves[i - 1].XY) > 0.1 && moves[i].Z > -5;
    }

    // ---------------------------------------------------------------- Assist

    private static readonly BankTool[] Cabinet =
    [
        new(1) { Name = "Topo 16", Type = BankToolType.EndMill, Diameter = 16, Flutes = 3, CuttingLength = 45 },
        new(2) { Name = "Broca 22", Type = BankToolType.Drill, Diameter = 22, CuttingLength = 80, TipAngle = 118 },
    ];

    private static PlanInput Plate(MaterialEntry material, double holeDepth, params BankTool[] tools) =>
        new([Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(40, 30), 12)], 20, material, tools) { Depths = new Dictionary<int, double> { [1] = holeDepth } };

    [Fact]
    public void Broca_sem_dado_de_corte_nao_usa_a_velocidade_da_fresa_e_o_Assist_pede_o_dado()
    {
        PlanResult plan = AssistPlanner.Plan(Plate(Aluminum, 20, Cabinet));
        Assert.DoesNotContain(plan.Operations, o => o.Kind == JobOpKind.Drilling); // antes: 4341 rpm
        Assert.Contains(plan.Notes, n => n.Contains("F2 Broca 22 não tem rotação nem avanço no armário") && n.Contains("biblioteca do Assist"));
        Assert.Contains(plan.Strategies.SelectMany(s => s.Options), o => o.Missing == "Falta rotação e avanço de F2 Broca 22");

        // com o dado no material ou no cadastro, a broca volta
        CamTool byMaterial = AssistPlanner.Plan(Plate(Aluminum with { DrillSpeed = 30, DrillFeed = 0.13 }, 20, Cabinet)).Operations.Single(o => o.Kind == JobOpKind.Drilling).Tool;
        Assert.Equal((434, 56), (byMaterial.SpindleRpm, byMaterial.FeedXY));
        Assert.Contains(AssistPlanner.Plan(Plate(Aluminum, 20, Cabinet[0], Cabinet[1] with { Rpm = 400, FeedZ = 50 })).Operations, o => o.Tool.SpindleRpm == 400);
    }

    [Fact]
    public void Furo_pequeno_sem_dado_da_broca_fica_fora_com_o_que_falta_ou_usa_a_broca_completa()
    {
        BankTool bare = PlanBank.BareDrill(3, 8);
        PlanInput Input(params BankTool[] drills) => new([Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(15, 15), 4)], 10, Aluminum, [Cabinet[0], .. drills]);
        Assert.Contains("F3 Broca 8 não tem rotação nem avanço", Assert.Single(AssistPlanner.Plan(Input(bare)).LeftOut));
        Assert.Contains("não tem avanço no armário", Assert.Single(AssistPlanner.Plan(Input(bare with { Rpm = 900 })).LeftOut));
        PlanResult other = AssistPlanner.Plan(Input(bare, bare with { Number = 4, Rpm = 900, FeedZ = 90 }));
        Assert.Empty(other.LeftOut);
        Assert.Equal(4, other.Operations[0].Tool.F);
    }

    [Fact]
    public void Furo_cego_grande_entra_em_helice_e_o_passante_desce_no_furo()
    {
        MaterialEntry ready = Aluminum with { DrillSpeed = 30, DrillFeed = 0.13 };
        PlanInput blind = Plate(ready, 10, Cabinet), through = Plate(ready, 20, Cabinet);
        PlanResult plan = AssistPlanner.Plan(blind);
        CamOperationSpec bore = plan.Operations.Single(o => o.Label == "Furo Ø24: interpolar");
        Assert.Equal(PocketEntry.Helix, bore.PocketParams!.Entry);
        Assert.Contains(plan.Notes, n => n.Contains("deixa um cone no fundo"));
        CamJob job = new() { ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Name = "C" };
        job.Contours.AddRange(blind.Contours);
        job.Operations.AddRange(plan.Operations);
        CamOperation built = CamJobBuilder.BuildOperations(job, null)[1].Result!.Operation!;
        Assert.DoesNotContain(built.Warnings, w => w.StartsWith("A hélice não cabe", StringComparison.Ordinal));
        Assert.True(FirstCutIsNotStraight(built.Moves));

        PlanResult open = AssistPlanner.Plan(through);
        Assert.Equal(PocketEntry.PreDrill, open.Operations.Single(o => o.Label == "Furo Ø24: interpolar").PocketParams!.Entry);
        PlanReviewResult Typed(double drill, double mill) => PlanReview.Review(open, through, null,
            PlanReview.DepthsOf(open).ToDictionary(d => d.Key, d => d.Kind == JobOpKind.Drilling ? drill : d.Kind == JobOpKind.Pocket ? mill : d.Presumed), ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 1);
        PocketEntry Entry(PlanReviewResult r) => r.Operations!.Single(o => o.Kind == JobOpKind.Pocket).PocketParams!.Entry;
        Assert.Equal(PocketEntry.PreDrill, Entry(Typed(20, 20)));
        PlanReviewResult shallow = Typed(5, 20); // broca rasa e fresa funda (C4)
        Assert.Equal(PocketEntry.Helix, Entry(shallow));
        Assert.Contains(shallow.Notes, n => n.Contains("entra em hélice"));
    }

    // ---------------------------------------------------------------- mesma ferramenta em seguida

    private static CamOperationSpec Outline(int contour, CamLevels levels, string label, int tool = 1) =>
        new(JobOpKind.Contour, Mill with { Number = tool }, levels) { ContourIndex = contour, ContourParams = new ContourParams(ContourSide.Outside), Label = label };

    private static CamOperationSpec Drill(CamLevels levels, string label) => new(JobOpKind.Drilling, Mill, levels) { ContourIndex = 3, Drill = new DrillSpec(), Label = label };

    private static readonly CamLevels Low = new(5, 2, 0, -5, 5), High = new(40, 32, 30, 20, 5);

    /// <summary>Blocos em G0 depois do nome da operação, até o primeiro corte.</summary>
    private static string[] Approach(CamDialect dialect, CamOperationSpec first, CamOperationSpec second)
    {
        CamJob job = Job(dialect);
        job.Operations.AddRange([first, second]);
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        return [.. b.Program.Split('\n').SkipWhile(l => !l.Contains("SEGUNDA")).Skip(1).TakeWhile(l => !l.StartsWith("G1") && !l.StartsWith("G98") && !l.StartsWith('F') && l != "M8")];
    }

    [Theory]
    [InlineData(CamDialect.Fanuc, "G0 Z40.", "Z40.")]
    [InlineData(CamDialect.Siemens, "G0 Z40", "Z40")]
    public void Mesma_ferramenta_sobe_antes_de_andar_para_a_operacao_mais_alta(CamDialect dialect, string raise, string high)
    {
        foreach (CamOperationSpec first in new[] { Outline(0, Low, "PRIMEIRA"), Drill(Low, "PRIMEIRA") })
        {
            foreach (CamOperationSpec second in new[] { Outline(2, High, "SEGUNDA"), Drill(High, "SEGUNDA") })
            {
                string[] lines = Approach(dialect, first, second);
                Assert.Equal(raise, lines[0]);
                Assert.DoesNotContain(lines, l => l.Contains('X') && l.Contains('Z') && !l.Contains(high));
            }
        }
    }

    [Fact]
    public void Mesma_ferramenta_anda_no_alto_antes_de_descer_para_a_mais_baixa()
    {
        string[] mill = Approach(CamDialect.Fanuc, Outline(2, High, "PRIMEIRA"), Outline(0, Low, "SEGUNDA"));
        Assert.StartsWith("X", mill[0]);
        Assert.DoesNotContain("Z", mill[0]);
        Assert.Equal("Z5.", mill[1]);
        string[] afterDrill = Approach(CamDialect.Fanuc, Drill(High, "PRIMEIRA"), Outline(0, Low, "SEGUNDA"));
        Assert.EndsWith("Z40.", afterDrill[0]);
        Assert.Equal("Z5.", afterDrill[1]);
        string[] drill = Approach(CamDialect.Fanuc, Outline(0, High, "PRIMEIRA"), Drill(Low, "SEGUNDA"));
        Assert.Equal(["G0 X110. Y10.", "G43 H1 Z5."], drill);
    }

    [Fact]
    public void Mesma_altura_e_troca_de_ferramenta_nao_ganham_bloco()
    {
        Assert.DoesNotContain("G0 Z5.", Approach(CamDialect.Fanuc, Outline(0, Low, "PRIMEIRA"), Outline(2, Low, "SEGUNDA")));
        Assert.Equal("M9", Approach(CamDialect.Fanuc, Outline(0, Low, "PRIMEIRA"), Outline(2, High, "SEGUNDA", tool: 3))[0]);
    }
}
