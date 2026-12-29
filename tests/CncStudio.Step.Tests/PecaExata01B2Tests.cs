using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Step.Tests;

/// <summary>PECA-EXATA-01B2: a F3 virada noutra fixação, os nomes iguais no CAM e no Assist, e o porquê de cada escolha.</summary>
public class PecaExata01B2Tests
{
    private static readonly TriangleMesh Raw = StepMeshReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "F3", "F3.step"))).Mesh!;

    private static readonly ToolBank Bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "F3", "F3.casillas-ferramentas"))).Bank!;

    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    private static CamJob First() => new()
    {
        Name = "F3", ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 30, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
        PartStep = CamJobPart.Import("C:/F3.step", Raw, [], true), PartMesh = CamJobPart.Place(Raw, [], true),
        StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 0, ZBottom = 0 },
    };

    private static StepPlanDrawing Drawing(CamJob job)
    {
        TriangleMesh placed = CamJobPart.Place(Raw, job.PartStep!.Turns, job.PartStep.TopAtZero);
        return StepPlanSource.FromMesh(MeshFeatures.Analyze(placed), placed.Bounds, job.PartStep.Turns);
    }

    private static PlanInput Input(CamJob job, StepPlanDrawing d) => new(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], Bank.Tools)
    {
        Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh,
        OutlineProblem = d.OutlineProblem, Regions = d.Regions, RegionOf = d.RegionOf, Stock = CamJobStock.BlockBox(job), JobOperations = job.Operations, Choices = new Dictionary<string, string>(),
    };

    /// <summary>A primeira fixação com o plano aplicado; a ponta da broca passa, como na revisão.</summary>
    private static CamJob Planned(Func<CamOperationSpec, bool>? keep = null)
    {
        CamJob job = First();
        StepPlanDrawing d = Drawing(job);
        job.Contours.AddRange(d.Contours);
        job.Operations.AddRange(AssistPlanner.Plan(Input(job, d)).Operations.Where(keep ?? (_ => true)).Select(o =>
            o.Drill is { } drill && o.Levels.BottomZ <= -29.99 ? o with { Drill = drill with { TipThrough = true, Exit = 0.5 } } : o));
        return job;
    }

    private static CamJob Next(CamJob job, params ModelTurn[] turns)
    {
        job = CamFixtures.Add(job);
        CamFixtures.SetTurns(job, turns);
        CamFixtures.Confirm(job);
        job.WorkOffset = CamFixtures.NextFree(job);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        return job;
    }

    private static PlanResult Plan(CamJob job)
    {
        StepPlanDrawing d = Drawing(job);
        return AssistPlanner.Plan(Input(job, d) with { Done = PlanDone.Read(job, d, Machine, Bank, Raw), DoneKey = PlanDone.KeyOf(job) });
    }

    private static string[] Rows(PlanResult plan) => [.. plan.OtherRegions!.Select(r => $"{r.Name} | {r.Opens} | {r.Text}")];

    // ---- fatia 4

    private const string Tilted = "por nenhum lado reto | Falta usinar: furo inclinado, fora da furação em 3 eixos";

    [Fact]
    public void Virada_mostra_pelo_nome_o_que_ja_foi_feito_e_o_que_falta()
    {
        PlanResult plan = Plan(Next(Planned(), ModelTurn.Flip));
        Assert.Equal(
        [
            "Degrau 1 | por baixo e pelos lados X−, Y+ e Y− | ✓ já usinado na fixação 1, op. 1",
            "Degrau 2 | por baixo e pelos lados X+, X− e Y+ | ✓ já usinado na fixação 1, op. 2",
            "Bolsão 1 | por baixo e pelo lado X+ | ✓ já usinado na fixação 1, op. 7",
            "Bolsão 2 | por baixo | ✓ já usinado na fixação 1, op. 8",
            "Bolsão 3 | por baixo | ✓ já usinado na fixação 1, op. 9",
            "Rebaixo Ø16 nº 2 | por baixo | ✓ já usinado na fixação 1, op. 5",
            "Furo Ø6 | pelo lado X− | Falta usinar: deite a peça noutra fixação",
            "Furo Ø8 inclinado a 5° | " + Tilted,
            "Furo Ø8 inclinado a 15° | " + Tilted,
        ], Rows(plan));
        Assert.Equal("Regiões que não abrem por cima nesta posição", PlanRegions.Title(plan.OtherRegions!));

        // o que falta na revisão e no orçamento sai pelo nome, e o que já foi feito não aparece como falta
        IReadOnlyList<string> left = QuoteProgram.PartsLeftOut(plan, Drawing(Next(Planned(), ModelTurn.Flip)), contourOmitted: false);
        Assert.Contains("Furo Ø6, que abre pelo lado X−", left);
        Assert.DoesNotContain(left, l => l.Contains("Bolsão", StringComparison.Ordinal) || l.Contains("para baixo", StringComparison.Ordinal));
    }

    [Fact]
    public void O_que_nao_foi_feito_na_primeira_continua_faltando()
    {
        PlanResult plan = Plan(Next(Planned(o => o.Label != "Bolsão 2"), ModelTurn.Flip));
        Assert.Contains("Bolsão 2 | por baixo | Falta usinar: vire a peça noutra fixação", Rows(plan));
        Assert.Contains("Bolsão 3 | por baixo | ✓ já usinado na fixação 1, op. 8", Rows(plan));
    }

    [Fact]
    public void Raso_demais_ou_sem_operacao_igual_pede_para_conferir()
    {
        CamJob job = Planned();
        int i = job.Operations.FindIndex(o => o.Label == "Bolsão 2");
        job.Operations[i] = job.Operations[i] with { Levels = job.Operations[i].Levels with { BottomZ = -9 } };
        Assert.Contains("Bolsão 2 | por baixo | Parte já saiu: a fixação 1, op. 8, parou 1 mm antes do fim desta parte", Rows(Plan(Next(job, ModelTurn.Flip))));
    }

    [Theory]
    [InlineData(ModelTurn.XPlus90, 3)]
    [InlineData(ModelTurn.XMinus90, 3)]
    [InlineData(ModelTurn.YPlus90, 3)]
    [InlineData(ModelTurn.YMinus90, 4)]
    public void Deitada_a_lista_tem_os_mesmos_nomes_e_nada_feito_volta_ao_plano(ModelTurn turn, int missing)
    {
        CamJob job = Next(Planned(), turn);
        PlanResult plan = Plan(job);
        Assert.Empty(plan.Operations);
        string[] names = [.. PartRegions.Read(MeshFeatures.Analyze(CamJobPart.Place(Raw, [], true))).Select(r => r.Name)];
        Assert.All(plan.OtherRegions!, r => Assert.Contains(r.Name, names));
        // sobram o rebaixo de baixo, o furo de lado (se não abre por cima) e os dois inclinados
        Assert.Equal(missing + (turn is ModelTurn.YPlus90 or ModelTurn.YMinus90 ? 0 : 1), plan.OtherRegions!.Count(r => r.State == PlanRegionState.Missing));
        Assert.DoesNotContain(plan.OtherRegions!, r => r.State == PlanRegionState.Check);
    }

    [Fact]
    public void O_desenho_em_DXF_nao_ganha_lista()
    {
        CamJob job = First();
        StepPlanDrawing d = Drawing(job);
        Assert.Null(AssistPlanner.Plan(Input(job, d) with { Regions = null, RegionOf = null }).OtherRegions);
    }

    // ---- fatia 5

    private static PlanResult Renamed(CamJob job, params (string From, string To)[] names)
    {
        StepPlanDrawing d = Drawing(job);
        foreach ((string from, string to) in names)
        {
            job.RegionNames = RegionNames.Rename(job.RegionNames, d.Regions, d.Regions.ToList().FindIndex(r => r.Name == from), to);
        }

        return AssistPlanner.Plan(Input(job, d) with { Regions = RegionNames.Apply(d.Regions, job.RegionNames).Regions });
    }

    [Fact]
    public void O_cartao_a_operacao_e_o_CAM_usam_o_mesmo_nome_e_todo_cartao_escolhido_diz_por_que()
    {
        CamJob job = First();
        StepPlanDrawing d = Drawing(job);
        PlanResult plan = AssistPlanner.Plan(Input(job, d));
        Assert.All(plan.Strategies, c =>
        {
            Assert.Equal(d.Regions[c.Region!.Value].Name, c.Name);
            Assert.StartsWith($"{c.Name}, ", c.Title, StringComparison.Ordinal);
            Assert.Contains(plan.Operations, o => o.Label.StartsWith(c.Name!, StringComparison.Ordinal));
            Assert.StartsWith("Abre por cima", c.Opens, StringComparison.Ordinal);
            Assert.NotNull(c.Chosen);
            Assert.EndsWith(".", c.Why, StringComparison.Ordinal);
        });
        string Why(string name) => plan.Strategies.First(c => c.Name == name).Why!;
        Assert.Equal("os cantos R5 pedem fresa até Ø10, e a maior do armário que cabe e alcança os 10 mm é a Ø8.", Why("Bolsão 2"));
        Assert.Equal("com 16 mm de largura, os anéis pedem fresa até Ø8, e a maior do armário que cabe e alcança os 5 mm é a Ø6.", Why("Rebaixo Ø16 nº 2"));
        Assert.Equal("a F4 tem o mesmo Ø do furo e corta 60 mm; com a ponta, o passante pede 32,4 mm.", Why("Furo Ø8, 30 mm"));
        Assert.Equal("25 × 20, 8 mm de fundo", plan.Strategies.First(c => c.Name == "Bolsão 1").Measures);
    }

    [Fact]
    public void Nome_digitado_vai_para_o_plano_e_so_o_nome_muda()
    {
        PlanResult before = AssistPlanner.Plan(Input(First(), Drawing(First())));
        PlanResult after = Renamed(First(), ("Bolsão 2", "Alojamento"), ("Degrau 1", "Encosto"), ("Furo Ø24", "Furo Ø8, guia"));
        string Swap(string label) => label.Replace("Bolsão 2", "Alojamento", StringComparison.Ordinal).Replace("Degrau 1", "Encosto", StringComparison.Ordinal).Replace("Furo Ø24", "Furo Ø8, guia", StringComparison.Ordinal);
        Assert.Equal(before.Operations.Select(o => o with { Label = Swap(o.Label) }).Select(o => (o.Label, o.Kind, o.ContourIndex, o.Levels, o.Tool.F)), after.Operations.Select(o => (o.Label, o.Kind, o.ContourIndex, o.Levels, o.Tool.F)));
        Assert.Equal("Ø24, 30 mm, passante", after.Strategies.First(c => c.Name == "Furo Ø8, guia").Measures); // o Ø saiu do nome
        Assert.Equal(PlanReview.ReleaseOperationIndex(before), PlanReview.ReleaseOperationIndex(after)); // o degrau continua degrau
        Assert.Equal(PlanReview.DepthsOf(before).Select(x => (x.Key, x.Presumed)), PlanReview.DepthsOf(after).Select(x => (x.Key, x.Presumed)));
    }

    [Theory]
    [InlineData(ModelTurn.Flip)]
    [InlineData(ModelTurn.YMinus90)]
    public void Nome_digitado_acompanha_a_peca_girada(ModelTurn turn)
    {
        CamJob job = Planned();
        Renamed(job, ("Bolsão 2", "Alojamento"), ("Furo Ø24", "Guia"));
        CamJob next = Next(job, turn);
        (IReadOnlyList<PartRegion> regions, IReadOnlyList<RegionName> lost) = RegionNames.Apply(Drawing(next).Regions, next.RegionNames);
        Assert.Empty(lost);
        Assert.Equal([("Alojamento", "Bolsão 2"), ("Guia", "Furo Ø24")], regions.Where(r => r.AutoName is not null).Select(r => (r.Name, r.AutoName!)));
    }

    [Fact]
    public void A_regiao_na_arvore_escolhe_o_fundo_e_diz_por_onde_abre()
    {
        MeshFeatures f = MeshFeatures.Analyze(CamJobPart.Place(Raw, [], true));
        IReadOnlyList<PartRegion> regions = PartRegions.Read(f);
        Assert.Equal(["por cima e 3 lados · 8", "por cima e 3 lados · 14", "por cima e X+ · 8", "por cima · 10", "por cima · 12", "passante", "por baixo · 5", "por cima · 5", "lado X− · 15", "passantes", "passante", "inclinado", "inclinado", "passante"],
            regions.Select(r => PartRegions.ShortText(regions, r)));
        PartRegion pocket = regions.Single(r => r.Name == "Bolsão 3");
        MeshFace floor = f.Faces[Assert.Single(PartRegions.PickFaces(f, pocket))]; // com as paredes juntas não haveria "Bolsão" no painel
        Assert.Equal((FaceKind.Plane, -12.0), (floor.Kind, Math.Round(floor.Box.Max.Z, 3)));
        Assert.Null(CamJobFromGeometry.Unavailable(JobOpKind.Pocket, f, [floor], [], 0, default));
        Assert.All(PartRegions.PickFaces(f, regions.Single(r => r.Name == "Janela")), i => Assert.True(Math.Abs(f.Faces[i].Normal.Z) < 0.01));
    }
}
