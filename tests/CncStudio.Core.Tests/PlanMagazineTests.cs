using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-BANCO-01: o T é só a posição no magazine nesta peça; duas ferramentas do armário não dividem um T.</summary>
public class PlanMagazineTests
{
    private static readonly PlanHeights Z = new(50, 2, 0);

    private static List<Contour> Plate() =>
        [Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(15, 15), 4), Contour.Rectangle(30, 20, 40, 20)];

    private static CamOperationSpec Op(int t, int? f, bool enabled = true) =>
        new(JobOpKind.Facing, new CamTool(t, 20, 1000, 100, 50) { F = f }, new CamLevels(50, 2, 0, -1, 1)) { Enabled = enabled };

    private static PlanInput Input(params CamOperationSpec[] job) =>
        new(Plate(), 10, AssistLibrary.Defaults().Materials[3], PlanBank.Basic) { JobOperations = job };

    private static Dictionary<int, int> Ts(PlanInput input) => PlanValidity.ToolsOf(AssistPlanner.Plan(input)).ToDictionary(t => t.F, t => t.T);

    private static PlanReviewResult Review(PlanInput input, Dictionary<int, int>? positions)
    {
        PlanResult plan = AssistPlanner.Plan(input);
        return PlanReview.Review(plan, input, positions, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed), ReleaseStrategy.HeldBySetup, Z, exit: 1);
    }

    [Fact]
    public void Trabalho_vazio_comeca_no_T1_na_ordem_de_uso() => Assert.Equal(new() { [2] = 1, [1] = 2 }, Ts(Input()));

    [Fact]
    public void Repete_o_T_que_o_mesmo_F_ja_usa_no_trabalho_e_pula_os_ocupados()
    {
        // broca F2 (primeira) não pode pegar o T1 da F9 nem o T3 reservado da F1
        Assert.Equal(new() { [2] = 2, [1] = 3 }, Ts(Input(Op(1, 9), Op(3, 1))));
        Assert.Equal(new() { [2] = 1, [1] = 3 }, Ts(Input(Op(2, 9, enabled: false)))); // desligada também ocupa: pode ser religada
        Assert.Equal(new() { [2] = 2, [1] = 3 }, Ts(Input(Op(1, null)))); // digitada, sem F: ocupa a posição
    }

    [Fact]
    public void T_do_mesmo_F_ja_dividido_com_outra_ferramenta_no_trabalho_nao_e_repetido() =>
        Assert.Equal(2, Ts(Input(Op(1, 9), Op(1, 2)))[2]);

    [Fact]
    public void Dois_F_no_mesmo_T_bloqueiam_com_o_motivo()
    {
        PlanInput input = Input();
        PlanReviewResult r = Review(input, new() { [1] = 1 });
        Assert.False(r.Ok);
        Assert.Equal("T1: F1 e F2 na mesma posição do magazine. Troque o T de uma delas.", r.Error);
        PlanTError e = PlanMagazine.Check(AssistPlanner.Plan(input), input, new Dictionary<int, int> { [1] = 1 })[1];
        Assert.Equal([2], e.SharedWith);
    }

    [Fact]
    public void T_ocupado_por_operacao_ligada_do_trabalho_bloqueia()
    {
        Assert.Contains("F1 e F9", Review(Input(Op(5, 9)), new() { [1] = 5 }).Error);
        Assert.True(Review(Input(Op(5, 9, enabled: false)), new() { [1] = 5 }).Ok);
        Assert.True(Review(Input(Op(5, 1)), new() { [1] = 5 }).Ok);
    }

    [Fact]
    public void Trabalho_mudado_depois_da_sugestao_e_conferido_na_hora_de_aplicar()
    {
        PlanInput before = Input();
        PlanResult plan = AssistPlanner.Plan(before);
        PlanInput after = before with { JobOperations = [Op(1, 9)] };
        Assert.Null(PlanValidity.CheckApply(plan, after));
        Assert.Contains("T1: F2 e F9", Assert.Single(PlanMagazine.Messages(plan, after, null)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void T_invalido_bloqueia(int t)
    {
        Assert.Contains("T da F1", Review(Input(), new() { [1] = t }).Error);
    }

    [Fact]
    public void T_trocado_vai_para_todas_as_operacoes_da_ferramenta()
    {
        PlanReviewResult r = Review(Input(), new() { [1] = 12 });
        Assert.True(r.Ok, r.Error);
        Assert.All(r.Operations!, o => Assert.Equal(o.Tool.F == 1 ? 12 : 1, o.Tool.Number));
    }

    [Fact]
    public void Lista_do_que_falta_mostra_o_T_repetido()
    {
        PlanInput input = Input();
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Contains(PlanReview.Missing(plan, input, new Dictionary<int, int> { [1] = 1 }, new Dictionary<int, double>()), m => m.StartsWith("T1: F1 e F2", StringComparison.Ordinal));
    }

    [Fact]
    public void Plano_aplicado_gera_no_CAM_sem_pedir_ferramenta()
    {
        PlanInput input = Input();
        PlanReviewResult r = Review(input, null);
        var job = new CamJob { ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy, Name = "PLANO" };
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange(r.Operations!);
        var bank = new ToolBank("b", "B", ToolBankMachine.Mill) { Tools = PlanBank.Basic };
        Assert.Empty(ToolBankPick.OutsideCabinet(job, bank));
        JobBuild build = CamJobBuilder.Build(job, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
    }
}
