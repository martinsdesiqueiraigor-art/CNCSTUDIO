using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-STEP-01 S2: o plano só usa ferramenta cujo comprimento de corte alcança o fundo.</summary>
public class PlanReachTests
{
    private static PlanInput Input(double thickness, IReadOnlyList<Contour> contours, params BankTool[] tools) =>
        new(contours, thickness, AssistLibrary.Defaults().Materials[3], tools);

    private static readonly Contour Plate = Contour.Rectangle(0, 0, 100, 60);

    [Fact]
    public void Contorno_fundo_troca_a_fresa_curta_pela_que_alcanca()
    {
        PlanResult plan = AssistPlanner.Plan(Input(40, [Plate], PlanBank.Mill(2, 6) with { CuttingLength = 18 }, PlanBank.Mill(1, 16) with { CuttingLength = 45 }));
        Assert.Equal(1, Assert.Single(plan.Operations).Tool.F);
    }

    [Fact]
    public void Sem_ferramenta_que_alcance_fica_fora_e_diz_quanto_falta()
    {
        PlanResult plan = AssistPlanner.Plan(Input(40, [Plate, Contour.Circle(new(20, 20), 4), Contour.Rectangle(40, 10, 40, 40)],
            PlanBank.Mill(1, 10) with { CuttingLength = 18 }, PlanBank.Drill(2, 8) with { CuttingLength = 30 }));
        Assert.Empty(plan.Operations);
        Assert.Contains(plan.LeftOut, n => n.StartsWith("Furo Ø8", StringComparison.Ordinal) && n.Contains("faltam 12,4 mm"));
        Assert.Contains(plan.LeftOut, n => n.StartsWith("Bolsão 1", StringComparison.Ordinal) && n.Contains("faltam 2 mm")); // metade da espessura: 20
        Assert.Contains(plan.LeftOut, n => n.StartsWith("Contorno da peça", StringComparison.Ordinal) && n.Contains("faltam 22 mm"));
    }

    [Fact]
    public void Comprimento_igual_a_profundidade_serve() =>
        Assert.Single(AssistPlanner.Plan(Input(18, [Plate], PlanBank.Mill(1, 10) with { CuttingLength = 18 })).Operations);

    [Fact]
    public void Profundidade_digitada_maior_que_o_corte_da_ferramenta_e_recusada()
    {
        PlanInput input = Input(10, [Plate], PlanBank.Mill(1, 10) with { CuttingLength = 12 });
        PlanResult plan = AssistPlanner.Plan(input);
        PlanReviewResult Review(double depth) => PlanReview.Review(plan, input, null, new Dictionary<int, double> { [0] = depth }, ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0));
        Assert.True(Review(12).Ok, Review(12).Error);
        Assert.Contains("passa do comprimento de corte de F1 (12 mm)", Review(12.5).Error);
    }
}
