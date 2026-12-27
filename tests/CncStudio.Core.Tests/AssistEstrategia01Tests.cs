using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-ESTRATEGIA-01: escolha de estratégia por parte e banco da peça, na flange do Igor (cubo Ø44 × 16, furo Ø24, seis furos Ø9).</summary>
public class AssistEstrategia01Tests
{
    private static readonly MaterialEntry Aluminum = new("Alumínio", MaterialGroup.Aluminum, 300, 0.2, 1.0);

    private static BankTool Mill(int f, double d, double cut) => new(f) { Name = $"Topo D{d}", Type = BankToolType.EndMill, Diameter = d, Flutes = 3, CuttingLength = cut };

    private static BankTool Center(int f) => new(f) { Name = "Centro D6", Type = BankToolType.CenterDrill, Diameter = 6, CuttingLength = 10, TipAngle = 90, Rpm = 2000, FeedXY = 100 };

    private static readonly BankTool D16 = Mill(1, 16, 45), D2 = Mill(8, 2, 60), D50 = Mill(9, 50, 60), B22 = PlanBank.Drill(10, 22), B9 = PlanBank.Drill(3, 9), C6 = Center(5);

    private static readonly Dictionary<string, string> None = [];

    private static Contour Circle(double x, double y, double r) => new([Segment2.Arc(new Point2(x + r, y), new Point2(x + r, y), new Point2(x, y), true)]);

    /// <summary>Contornos: 0 peça, 1 limite do degrau, 2 cubo, 3 furo Ø24, 4 a 9 furos Ø9 no degrau.</summary>
    private static PlanInput Flange(IReadOnlyDictionary<string, string>? choices, params BankTool[] tools)
    {
        Contour[] small = [.. Enumerable.Range(0, 6).Select(k => Circle(36 * Math.Cos(k * Math.PI / 3), 36 * Math.Sin(k * Math.PI / 3), 4.5))];
        List<Contour> c = [Circle(0, 0, 50), Circle(0, 0, 50), Circle(0, 0, 22), Circle(0, 0, 12), .. small];
        var depths = new Dictionary<int, double> { [1] = 16, [3] = 26 };
        foreach (int i in Enumerable.Range(4, 6))
        {
            depths[i] = 26;
        }

        return new PlanInput(c, 26, Aluminum, tools)
        {
            Depths = depths, PartThickness = 26, Choices = choices, Stock = new JobStock(-52, -52, 104, 104, 26),
            Pockets = new Dictionary<int, GeoSource> { [1] = new GeoSource([], LoopFilter.Auto, [1, 2]) { Border = PocketBorder.Open } },
        };
    }

    private static readonly BankTool[] All = [D16, D2, D50, B22, B9, C6];

    private static PlanChoice Part(PlanResult plan, string title) => plan.Strategies.Single(s => s.Title.StartsWith(title, StringComparison.Ordinal));

    private static List<string> Labels(PlanResult plan) => [.. plan.Operations.Select(o => $"{o.Label} F{o.Tool.F}").Distinct()];

    [Fact]
    public void Cada_parte_traz_as_estrategias_e_a_recomendada_ja_vem_escolhida()
    {
        PlanResult plan = AssistPlanner.Plan(Flange(None, All));
        Assert.Equal(["Degrau Ø44, 16 mm de altura", "6 furos Ø9 passantes", "Furo Ø24 passante"], plan.Strategies.Select(s => s.Title));
        Assert.All(plan.Strategies, s => Assert.True(s.Options.Single(o => o.Id == s.Chosen).Recommended));
        Assert.Equal(["Bolsão aberto, fresa Ø50", "Desbaste adaptativo, fresa Ø16", "Bolsão aberto, fresa Ø16"], plan.Strategies[0].Options.Select(o => o.Title));
        Assert.False(plan.Strategies[2].Options.Single(o => o.Id == PlanOptionIds.Bore).Available);
        Assert.Equal(["Degrau F9", "Centro dos furos Ø9 F5", "Furo Ø9 F3", "Furo Ø24: broca Ø22 F10", "Furo Ø24: interpolar F1", "Contorno da peça F1"], Labels(plan));
    }

    [Theory]
    [InlineData("anel:1", PocketStrategy.Rings)]
    [InlineData("adaptativo:1", PocketStrategy.Adaptive)]
    public void Degrau_com_a_estrategia_escolhida_sai_no_CAM_com_o_cubo_inteiro(string id, PocketStrategy strategy)
    {
        PlanInput input = Flange(new Dictionary<string, string> { ["degrau:1"] = id }, All);
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal(id, plan.Strategies[0].Chosen);
        Assert.Equal((1, strategy), (plan.Operations[0].Tool.F, plan.Operations[0].PocketParams!.Strategy));

        var job = new CamJob { Name = "FLANGE", ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = input.Stock };
        job.Contours.AddRange(input.Contours);
        job.Operations.Add(plan.Operations[0]);
        var bank = new ToolBank("b", "b", ToolBankMachine.Mill) { Tools = All };
        CamStockTimeline material = CamStockTimeline.Compute(job, null, bank);
        Assert.True(CamJobBuilder.BuildFrom(job, null, material, bank).Ok);
        Assert.True(material.ShowAfter(0));
        Assert.Equal(-16, material.Map!.GetHeightAt(23, 0), 1);
        Assert.Equal(-16, material.Map!.GetHeightAt(51, 51), 1);
        Assert.Equal(0, material.Map!.GetHeightAt(17, 0), 1);
    }

    [Fact]
    public void Furos_seguem_a_escolha()
    {
        PlanResult plan = AssistPlanner.Plan(Flange(new Dictionary<string, string> { ["furos:9"] = PlanOptionIds.Drill, ["bolsao:3"] = PlanOptionIds.Mill }, All));
        Assert.Equal(["Degrau F9", "Furo Ø9 F3", "Bolsão 1 F1", "Contorno da peça F1"], Labels(plan));
        Assert.Equal(PlanOptionIds.Mill, Part(plan, "Furo Ø24").Chosen);
    }

    [Fact]
    public void Sem_a_ferramenta_a_opcao_diz_o_que_falta_e_o_plano_usa_a_que_da()
    {
        PlanResult plan = AssistPlanner.Plan(Flange(None, D16, D50, B9));
        PlanChoice big = Part(plan, "Furo Ø24"), small = Part(plan, "6 furos");
        Assert.StartsWith("Falta no armário: broca Ø12 a Ø23", big.Options[0].Missing, StringComparison.Ordinal);
        Assert.Equal(PlanOptionIds.Mill, big.Chosen);
        Assert.Equal("Falta no armário: broca de centro", small.Options[0].Missing);
        Assert.Equal(PlanOptionIds.Drill, small.Chosen);
        Assert.Null(Part(AssistPlanner.Plan(Flange(None, D16)), "6 furos").Chosen);
    }

    [Fact]
    public void Sem_escolha_ligada_o_plano_nao_sugere_furo_de_centro() =>
        Assert.DoesNotContain(AssistPlanner.Plan(Flange(null, All)).Operations, AssistPlanner.IsCenter);

    [Fact]
    public void Trocar_a_estrategia_descarta_o_plano_antigo()
    {
        PlanResult plan = AssistPlanner.Plan(Flange(None, All));
        Assert.Null(PlanValidity.CheckApply(plan, Flange(None, All)));
        Assert.Contains("estratégia", PlanValidity.CheckApply(plan, Flange(new Dictionary<string, string> { ["furos:9"] = "broca" }, All)));
    }

    [Fact]
    public void Furo_de_centro_no_degrau_precisa_passar_do_fundo_dele()
    {
        PlanInput input = Flange(None, All);
        PlanResult plan = AssistPlanner.Plan(input);
        PlanDepth center = PlanReview.DepthsOf(plan).Single(d => d.Label.StartsWith("Centro", StringComparison.Ordinal));
        Assert.Equal(19, center.Presumed, 2); // 16 do degrau + 3 do cone de 90° Ø6
        Dictionary<int, double> depths = PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed);
        PlanReviewResult Review() => PlanReview.Review(plan, input, null, depths, ReleaseStrategy.OmitContour, new PlanHeights(50, 2, 0), exit: 1);
        PlanReviewResult ok = Review();
        Assert.True(ok.Ok, ok.Error);
        Assert.Equal(-19, ok.Operations!.First(AssistPlanner.IsCenter).Levels.BottomZ, 3);
        depths[center.Key] = 3;
        Assert.Contains("não chega no material", Review().Error);
    }

    [Fact]
    public void Broca_de_banco_de_outro_material_nao_passa_na_frente_e_avisa()
    {
        BankTool fast = B9 with { Rpm = 3500, FeedXY = 350 };
        PlanInput input = Flange(None, D16, D50, fast, PlanBank.BareDrill(910, 9)) with { Material = Aluminum with { DrillSpeed = 20, DrillFeed = 0.13 } };
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Contains("Furo Ø9 F910", Labels(plan));
        Assert.DoesNotContain(plan.Notes, n => n.StartsWith("Atenção", StringComparison.Ordinal));
        plan = AssistPlanner.Plan(input with { Tools = [D16, D50, fast] });
        Assert.Equal(3500, plan.Operations.First(o => o.Label == "Furo Ø9").Tool.SpindleRpm);
        Assert.Single(plan.Notes, n => n.StartsWith("Atenção: F3", StringComparison.Ordinal) && n.Contains("20 m/min", StringComparison.Ordinal));
    }

    [Fact]
    public void Bolsao_tem_aneis_e_adaptativo()
    {
        Contour Box(double x, double y, double w) => new([Segment2.Line(new(x, y), new(x + w, y)), Segment2.Line(new(x + w, y), new(x + w, y + w)), Segment2.Line(new(x + w, y + w), new(x, y + w)), Segment2.Line(new(x, y + w), new(x, y))]);
        PlanInput input = new([Box(0, 0, 100), Box(20, 20, 60)], 20, Aluminum, [Mill(1, 12, 30)]) { Choices = None };
        PlanResult rings = AssistPlanner.Plan(input);
        PlanChoice pocket = Assert.Single(rings.Strategies);
        Assert.Equal([PlanOptionIds.Rings, PlanOptionIds.Adaptive], pocket.Options.Select(o => o.Id));
        PlanResult adaptive = AssistPlanner.Plan(input with { Choices = new Dictionary<string, string> { [pocket.Key] = PlanOptionIds.Adaptive } });
        Assert.Equal(PocketStrategy.Adaptive, adaptive.Operations[0].PocketParams!.Strategy);
    }

    [Fact]
    public void Armario_geral_junta_os_bancos_sem_repetir_ferramenta_nem_F()
    {
        ToolBank a = new("a", "A", ToolBankMachine.Mill) { Tools = [D16, B9] }, b = new("b", "B", ToolBankMachine.Mill) { Tools = [Mill(1, 25, 60), B9 with { Number = 7, ToCheck = true }, D50] };
        ToolBank part = new("peca-x", "X", ToolBankMachine.Mill) { Tools = [Mill(1, 40, 60)] }, lathe = new("t", "T", ToolBankMachine.Lathe) { Tools = [new BankTool(2)] };
        IReadOnlyList<CabinetTool> cabinet = PartBank.Cabinet([part, b, lathe, a], a, []);
        Assert.Equal([(1, 16d, "A", 1), (3, 9d, "A", 3), (2, 25d, "B", 1), (9, 50d, "B", 9)], cabinet.Select(c => (c.Tool.Number, c.Tool.Diameter!.Value, c.BankName, c.OriginalF)));
        // banco da peça ativo: só o que o trabalho já usa vem dele, com o F dele
        IReadOnlyList<CabinetTool> again = PartBank.Cabinet([part, b, a], part, [1]);
        Assert.Equal(40, again[0].Tool.Diameter);
        Assert.Equal(1, again[0].Tool.Number);
        Assert.Equal(again.Count, again.Select(c => c.Tool.Number).Distinct().Count());
    }

    [Fact]
    public void Banco_da_peca_leva_so_o_que_usa_e_nao_toca_nos_outros()
    {
        ToolBank general = new("g", "Armário geral", ToolBankMachine.Mill) { Tools = [.. All, Mill(20, 6, 18)] };
        IReadOnlyList<CabinetTool> cabinet = PartBank.Cabinet([general], general, []);
        PlanResult plan = AssistPlanner.Plan(Flange(None, [.. cabinet.Select(c => c.Tool)]));
        ToolBank bank = PartBank.Create("FLANGE", plan, cabinet, [], [20], [general, new ToolBank("peca-1", "Flange", ToolBankMachine.Mill)]);
        Assert.Equal([1, 3, 5, 9, 10, 20], bank.Tools.Select(t => t.Number));
        Assert.Equal("FLANGE (2)", bank.Name);
        Assert.Null(bank.Validate());
        Assert.True(PartBank.IsPartBank(bank));

        Assert.Equal(("Degrau, Furo Ø24, Contorno", true), PartBank.ServesFor(plan, D16));
        Assert.Equal(("Fina demais para esta peça", false), PartBank.ServesFor(plan, D2));
        Assert.Equal(("Furos Ø9", true), PartBank.ServesFor(plan, C6));
        Assert.Equal((true, "Degrau"), (PartBank.ServesFor(plan, Mill(20, 6, 18)).Fits, PartBank.ServesFor(plan, Mill(20, 6, 18)).Text));
        Assert.Equal(("Falta no cadastro: comprimento de corte", false), PartBank.ServesFor(plan, new BankTool(99) { Type = BankToolType.EndMill, Diameter = 10, Flutes = 2 }));
    }
}
