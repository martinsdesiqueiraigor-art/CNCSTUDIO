using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>
/// PR 2 da auditoria (A-04), refeito na ASSIST-BANCO-01: o planejador não cria mais ferramenta, então não há o que confirmar. Todo plano
/// sai do armário ativo e mudar o armário obriga a sugerir de novo.
/// </summary>
public class PlanToolOriginTests
{
    private static readonly MaterialEntry Steel = AssistLibrary.Defaults().Materials[3];

    private static List<Contour> Plate() =>
    [
        Contour.Rectangle(0, 0, 100, 60),
        Contour.Circle(new Point2(15, 15), 4),
        Contour.Circle(new Point2(85, 45), 4),
        Contour.Rectangle(30, 20, 40, 20),
    ];

    private static readonly BankTool BankMill = PlanBank.Mill(1, 10);
    private static readonly BankTool BankDrill = PlanBank.Drill(2, 8);

    private static PlanInput Input(params BankTool[] tools) => new(Plate(), 10, Steel, tools);

    [Fact]
    public void Ferramentas_do_plano_saem_do_armario_na_ordem_de_uso()
    {
        PlanInput input = Input(BankMill, BankDrill);
        PlanResult plan = AssistPlanner.Plan(input);
        IReadOnlyList<PlannedTool> tools = PlanValidity.ToolsOf(plan);
        Assert.Equal([2, 1], tools.Select(t => t.F));
        Assert.Equal(["Furo Ø8", "Furo Ø8"], tools[0].UsedIn);
        Assert.Equal(["Bolsão 1", "Contorno da peça"], tools[1].UsedIn);
        Assert.Null(PlanValidity.CheckApply(plan, input));
    }

    [Fact]
    public void Armario_vazio_nao_cria_ferramenta()
    {
        PlanResult plan = AssistPlanner.Plan(Input());
        Assert.False(plan.Ok);
        Assert.Empty(PlanValidity.ToolsOf(plan));
    }

    [Fact]
    public void Armario_parcial_planeja_so_o_que_tem_ferramenta()
    {
        PlanInput input = Input(BankMill);
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal(1, Assert.Single(PlanValidity.ToolsOf(plan)).F);
        Assert.Single(plan.LeftOut);
        Assert.Null(PlanValidity.CheckApply(plan, input));
    }

    [Fact]
    public void Mudar_o_diametro_no_armario_invalida_o_plano()
    {
        PlanResult plan = AssistPlanner.Plan(Input(BankMill, BankDrill));
        Assert.Contains("ferramentas", PlanValidity.CheckApply(plan, Input(BankMill with { Diameter = 10.5 }, BankDrill)));
    }

    [Fact]
    public void Cadastrar_a_ferramenta_depois_exige_sugerir_de_novo_e_ai_a_operacao_entra()
    {
        PlanResult first = AssistPlanner.Plan(Input(BankMill));
        PlanInput registered = Input(BankMill, BankDrill);
        Assert.Contains("ferramentas", PlanValidity.CheckApply(first, registered));
        PlanResult second = AssistPlanner.Plan(registered);
        Assert.Empty(second.LeftOut);
        Assert.Contains(second.Operations, o => o.Kind == JobOpKind.Drilling);
        Assert.Null(PlanValidity.CheckApply(second, registered));
    }

    [Fact]
    public void Plano_sem_operacoes_nao_tem_ferramentas()
    {
        PlanResult plan = AssistPlanner.Plan(new PlanInput([], 10, Steel, []));
        Assert.Empty(PlanValidity.ToolsOf(plan));
    }
}
