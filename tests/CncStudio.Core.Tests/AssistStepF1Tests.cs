using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-STEP-01: o Assist lê a peça-teste F1 (furos cegos, bolsão com furo no fundo, bolsão aberto, canal, calota).</summary>
public class AssistStepF1Tests
{
    private static StepPlanDrawing? _f1;

    private static StepPlanDrawing F1 => _f1 ??= StepPlanSource.FromMesh(MeshFeatures.Analyze(F1Part.Mesh), F1Part.Mesh.Bounds);

    private static (double W, double H) Size(Contour c)
    {
        (double x0, double y0, double x1, double y1) = c.BoundsXY();
        return (x1 - x0, y1 - y0);
    }

    private static int Find(StepPlanDrawing d, double w, double h) =>
        Enumerable.Range(0, d.Contours.Count).Single(i => Math.Abs(Size(d.Contours[i]).W - w) < 0.1 && Math.Abs(Size(d.Contours[i]).H - h) < 0.1);

    [Fact]
    public void Contornos_da_F1_nao_se_cruzam()
    {
        // os contornos do degrau repetem o da peça e o plano não os confere (ASSIST-FRESA-02)
        HashSet<int> step = [.. F1.Pockets.Values.Where(p => p.Border == PocketBorder.Open).SelectMany(p => p.Owned)];
        Assert.Equal(2, step.Count);
        Assert.Empty(ContourAudit.Check([.. F1.Contours.Where((_, i) => !step.Contains(i))]).Errors);
    }

    [Fact]
    public void Fundo_de_furo_cego_e_do_furo_e_nao_vira_outro_bolsao()
    {
        // 2 furos Ø6,8 cegos e o rebaixo Ø40: um contorno cada
        Assert.Equal(2, F1.Contours.Count(c => Math.Abs(Size(c).W - 6.8) < 0.1));
        int recess = Find(F1, 40, 40);
        Assert.Equal(10, F1.Depths[recess], 2);
        Assert.Equal(2, F1.Pockets[recess].Owned.Count); // o rebaixo e a base da calota
        Assert.Contains(F1.Notes, n => n.Contains("1 ilha(s) com superfície curva"));
    }

    [Fact]
    public void So_a_borda_que_sobe_vira_ilha()
    {
        GeoSource pocket = F1.Pockets[Find(F1, 50, 40)];
        int island = Assert.Single(pocket.Owned.Skip(1)); // o boss Ø16; a boca do furo Ø20 desce e não conta
        Assert.Equal(16, Size(F1.Contours[island]).W, 1);
        Assert.Equal(LoopFilter.Auto, pocket.Loops);
        Assert.DoesNotContain(F1.Contours, c => Math.Abs(Size(c).W - 22) < 0.1);
    }

    [Fact]
    public void Bolsao_aberto_de_um_lado_entra_com_a_borda_mista()
    {
        int open = Find(F1, 20, 15);
        Assert.Equal(PocketBorder.Mixed, F1.Pockets[open].Border);
        Assert.Equal(8, F1.Depths[open], 2);
        Assert.DoesNotContain(open, F1.Steps);
        Assert.DoesNotContain(F1.Notes, n => n.Contains("aberto(s)"));
    }

    [Fact]
    public void Operacao_deslocada_leva_junto_os_contornos_da_geometria()
    {
        var op = new CamOperationSpec(JobOpKind.Pocket, new CamTool(1, 6, 1000, 100, 50), new CamLevels(50, 2, 0, -5, 1))
        {
            ContourIndex = 2, Geometry = new GeoSource([], LoopFilter.Auto, [2, 3]),
        };
        CamOperationSpec moved = StepPlanSource.Shift(op, 4);
        Assert.Equal(6, moved.ContourIndex);
        Assert.Equal([6, 7], moved.Geometry!.Owned);
    }
}

/// <summary>ASSIST-STEP-01 S4: o plano da F1 inteira, com o banco da peça-teste, até o G-code e o bruto simulado.</summary>
public class AssistStepF1PlanTests
{
    private static readonly Lazy<(PlanInput Input, PlanResult Plan)> F1 = new(() =>
    {
        StepPlanDrawing d = StepPlanSource.FromMesh(MeshFeatures.Analyze(F1Part.Mesh), F1Part.Mesh.Bounds);
        var input = new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], F1Part.Bank().Tools) { Depths = d.Depths, Pockets = d.Pockets };
        return (input, AssistPlanner.Plan(input));
    });

    /// <summary>PECA-EXATA-01B: com a malha da peça, como no programa: o bolsão aberto também entra.</summary>
    private static readonly Lazy<(PlanInput Input, PlanResult Plan)> F1Open = new(() =>
    {
        PlanInput input = F1.Value.Input with { PartMesh = F1Part.Mesh };
        return (input, AssistPlanner.Plan(input));
    });

    [Fact]
    public void Plano_da_F1_usa_as_ferramentas_do_armario_na_ordem_certa()
    {
        PlanResult plan = F1Open.Value.Plan;
        Assert.Equal(
            ["Degrau F1 -10", "Furo Ø6,8 F4 -15", "Furo Ø6,8 F4 -15", "Furo Ø9 F3 -40", "Furo Ø9 F3 -40", "Furo Ø9 F3 -40", "Furo Ø9 F3 -40",
             "Bolsão 1 F2 -6", "Bolsão 2 F2 -8", "Bolsão 3 F1 -12", "Bolsão 3 F2 -12", "Contorno da peça F1 -40"],
            plan.Operations.Select(o => FormattableString.Invariant($"{o.Label} F{o.Tool.F} {Math.Round(o.Levels.BottomZ, 2):0.##}")));
        Assert.True(plan.Operations[10].PocketParams!.Rest);
        Assert.Contains(plan.LeftOut, n => n.StartsWith("Furo Ø20, sem ferramenta", StringComparison.Ordinal));
        Assert.Contains(plan.LeftOut, n => n.StartsWith("Rebaixo Ø40 (40 × 40)", StringComparison.Ordinal)); // rebaixo com a calota
        Assert.Equal(2, plan.LeftOut.Count);
    }

    [Fact]
    public void Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo()
    {
        (PlanInput input, PlanResult plan) = F1Open.Value;
        Bounds3 box = F1Part.Mesh.Bounds;
        var job = new CamJob
        {
            Name = "F1", ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy,
            Stock = new JobStock(box.Min.X - 2, box.Min.Y - 2, 124, 94, 40), PartMesh = F1Part.Mesh,
        };
        job.Contours.Add(Contour.Rectangle(500, 500, 10, 10)); // o trabalho já tinha um contorno
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange(plan.Operations.Select(o => StepPlanSource.Shift(o, 1)));

        ToolBank bank = F1Part.Bank();
        Assert.Empty(ToolBankPick.OutsideCabinet(job, bank));
        CamStockTimeline material = CamStockTimeline.Compute(job, null, bank);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, material, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Empty(material.RapidNotes);

        // depois do resto: fundo limpo até a parede, ilha inteira
        Assert.True(material.ShowAfter(10));
        float At(double x, double y) => material.Map!.GetHeightAt(x, y);
        Assert.Equal(-12, At(-49.7, 0), 2); // junto da parede esquerda (X−50)
        Assert.Equal(-12, At(-25, 19.7), 2); // junto da parede de cima (Y20)
        CamOperationSpec pocket = job.Operations[10];
        (double x0, double y0, double x1, double y1) = job.Contours[pocket.Geometry!.Owned[1]].BoundsXY();
        Assert.Equal(0, At((x0 + x1) / 2, (y0 + y1) / 2), 2);

        // PECA-EXATA-01B: o bolsão aberto (20 × 15 × 8) limpo no meio
        (double ox0, double oy0, double ox1, double oy1) = job.Contours[job.Operations[8].ContourIndex].BoundsXY();
        Assert.Equal(-8, At((ox0 + ox1) / 2, (oy0 + oy1) / 2), 2);
    }

    [Fact]
    public void Furo_passante_sai_com_o_diametro_cheio_e_o_cego_para_no_fundo()
    {
        (PlanInput input, PlanResult plan) = F1.Value;
        PlanReviewResult review = PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed),
            ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 1);
        Assert.True(review.Ok, review.Error);
        double[] Tips(int f) => [.. review.Operations!.Where(o => o.Kind == JobOpKind.Drilling && o.Tool.F == f)
            .Select(o => Math.Round(o.Levels.BottomZ - o.Drill!.BelowBottom(o.Tool.Diameter), 3))];
        Assert.Equal([-43.704, -43.704, -43.704, -43.704], Tips(3)); // Ø9: 40 + 2,704 de ponta + 1 de saída, como no F1.nc
        Assert.Equal([-15, -15], Tips(4)); // Ø6,8 cego

        Bounds3 box = F1Part.Mesh.Bounds;
        var job = new CamJob
        {
            Name = "F1", ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy,
            Stock = new JobStock(box.Min.X - 2, box.Min.Y - 2, 124, 94, 40),
        };
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange(review.Operations!);
        ToolBank bank = F1Part.Bank();
        CamStockTimeline material = CamStockTimeline.Compute(job, null, bank);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, material, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Empty(material.RapidNotes);
        Assert.Contains("Z-43.704", build.Program);
    }

    [Fact]
    public void Furo_dentro_do_bolsao_entra_depois_dele_quando_ha_broca()
    {
        PlanInput input = F1.Value.Input;
        BankTool drill = new(8) { Name = "Broca D20", Type = BankToolType.Drill, Diameter = 20, TipAngle = 118, CuttingLength = 36, Rpm = 1500, FeedXY = 200 };
        PlanInput with20 = input with { Tools = [.. input.Tools, drill] };
        PlanResult plan = AssistPlanner.Plan(with20);
        List<string> labels = [.. plan.Operations.Select(o => o.Label)];
        int hole = labels.IndexOf("Furo Ø20");
        // 40 de fundo com 12 já abertos pelo bolsão: a broca de 36 alcança, com 6 de ponta e 1 de saída
        Assert.True(hole > labels.LastIndexOf("Bolsão 3"), string.Join(", ", labels) + " | " + string.Join("; ", plan.LeftOut));
        Assert.Equal("Contorno da peça", labels[^1]);

        var depths = PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed);
        PlanReviewResult review = PlanReview.Review(plan, with20, null, depths, ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 1);
        Assert.True(review.Ok, review.Error);
    }

    [Fact]
    public void Mesmo_diametro_com_fundos_diferentes_tem_uma_revisao_para_cada()
    {
        List<Contour> contours = [Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new(20, 20), 4), Contour.Circle(new(60, 20), 4)];
        var input = new PlanInput(contours, 20, AssistLibrary.Defaults().Materials[3], PlanBank.Basic)
        {
            Depths = new Dictionary<int, double> { [1] = 8, [2] = 15 }, Pockets = new Dictionary<int, GeoSource>(),
        };
        IReadOnlyList<PlanDepth> depths = PlanReview.DepthsOf(AssistPlanner.Plan(input));
        Assert.Contains(depths, d => d.Label == "Furo Ø8 × 8" && d.Presumed == 8);
        Assert.Contains(depths, d => d.Label == "Furo Ø8 × 15" && d.Presumed == 15);
    }
}
