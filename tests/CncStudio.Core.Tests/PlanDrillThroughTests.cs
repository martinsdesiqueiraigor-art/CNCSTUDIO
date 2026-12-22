using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-FURO-01: no furo passante a ponta da broca desce além do fundo, com a saída digitada na revisão.</summary>
public class PlanDrillThroughTests
{
    private static readonly PlanHeights Std = new(50, 2, 0);

    /// <summary>Altura da ponta de 118° da broca Ø8: 4 ÷ tan 59°.</summary>
    private const double Tip8 = 2.403;

    /// <summary>Placa de 20 mm com um furo Ø8 (F2, ponta de 118°).</summary>
    private static PlanInput Input(double drillReach = 80) => new(
        [Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(15, 15), 4)], 20, AssistLibrary.Defaults().Materials[3],
        [PlanBank.Mill(1, 10), PlanBank.Drill(2, 8) with { CuttingLength = drillReach }]);

    private static CamOperationSpec Hole(IEnumerable<CamOperationSpec> ops) => ops.Single(o => o.Kind == JobOpKind.Drilling);

    private static PlanReviewResult Review(PlanInput input, double depth, double? exit)
    {
        PlanResult plan = AssistPlanner.Plan(input);
        return PlanReview.Review(plan, input, null, Depths(plan, depth), ReleaseStrategy.HeldBySetup, Std, exit: exit);
    }

    private static Dictionary<int, double> Depths(PlanResult plan, double hole) =>
        PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Kind == JobOpKind.Drilling ? hole : d.Presumed);

    /// <summary>Z mais fundo a que o CAM leva a ponta.</summary>
    private static double Deepest(PlanInput input, PlanReviewResult r)
    {
        Assert.True(r.Ok, r.Error);
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = new JobStock(0, 0, 100, 60, 20) };
        job.Contours.AddRange(input.Contours);
        job.Operations.Add(Hole(r.Operations!));
        JobBuild build = CamJobBuilder.Build(job, null, new ToolBank("t", "t", ToolBankMachine.Mill) { Tools = input.Tools });
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return System.Text.RegularExpressions.Regex.Matches(System.Text.RegularExpressions.Regex.Replace(build.Program, @"\([^)]*\)", ""), @"Z(-[\d.]+)").Min(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Plano_com_passante_avisa_e_a_revisao_pede_a_saida()
    {
        PlanInput input = Input();
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.True(PlanReview.NeedsExit(plan, input, new Dictionary<int, double>()));
        Assert.Contains(plan.Notes, n => n.StartsWith("Furo passante", StringComparison.Ordinal));
    }

    [Fact]
    public void Passante_desce_a_ponta_e_a_saida_digitada()
    {
        PlanInput input = Input();
        PlanReviewResult r = Review(input, 20, 1);
        Assert.Empty(Hole(r.Operations!).MissingFields);
        Assert.Equal(-20 - Tip8 - 1, Deepest(input, r), 3);
    }

    [Fact]
    public void Cego_para_no_fundo_e_nao_pede_saida()
    {
        PlanInput input = Input();
        PlanReviewResult r = Review(input, 12, null);
        Assert.False(Hole(r.Operations!).Drill!.TipThrough);
        Assert.Equal(-12, Deepest(input, r), 3);
    }

    [Fact]
    public void Mais_fundo_que_a_peca_fica_como_digitado()
    {
        PlanInput input = Input();
        Assert.Equal(-23.5, Deepest(input, Review(input, 23.5, null)), 3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void Sem_saida_valida_nao_aplica_e_diz_o_que_falta(double? exit)
    {
        PlanInput input = Input();
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Contains(PlanReview.ExitField, Review(input, 20, exit).Error);
        Assert.Equal([PlanReview.ExitField + " (mm)"], PlanReview.Missing(plan, input, null, Depths(plan, 20), ReleaseStrategy.HeldBySetup, Std, exit: exit));
        Assert.Empty(PlanReview.Missing(plan, input, null, Depths(plan, 12), ReleaseStrategy.HeldBySetup, Std, exit: exit));
    }

    [Fact]
    public void Ponta_e_saida_contam_no_comprimento_de_corte()
    {
        // 20 + 2,4 de ponta: a de 22 não entra no plano; a de 23 entra e só aceita saída até 0,6
        Assert.Contains(AssistPlanner.Plan(Input(22)).LeftOut, n => n.StartsWith("Furo Ø8", StringComparison.Ordinal) && n.Contains("faltam 0,4 mm") && n.Contains("ponta da broca"));
        PlanInput input = Input(23);
        Assert.True(Review(input, 20, 0.5).Ok);
        Assert.Contains("passa do comprimento de corte de F2 (23 mm)", Review(input, 20, 1).Error);
    }

    [Fact]
    public void STEP_com_bruto_mais_alto_continua_passante()
    {
        PlanInput input = Input() with { Thickness = 25, Depths = new Dictionary<int, double> { [1] = 20 }, PartThickness = 20 };
        Assert.True(Hole(Review(input, 20, 1).Operations!).Drill!.TipThrough);
        Assert.False(Hole(Review(input with { PartThickness = 25 }, 20, 1).Operations!).Drill!.TipThrough);
        Assert.NotEqual(PlanStamp.Of(input).Drawing, PlanStamp.Of(input with { PartThickness = 25 }).Drawing);
    }
}
