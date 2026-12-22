using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-BANCO-01: o plano só usa ferramenta do armário ativo (F); nada é inventado.</summary>
public class PlanCabinetTests
{
    private static readonly MaterialEntry Aluminum = AssistLibrary.Defaults().Materials[3];

    private static List<Contour> Plate(double hole = 8) =>
    [
        Contour.Rectangle(0, 0, 100, 60),
        Contour.Circle(new Point2(15, 15), hole / 2),
        Contour.Circle(new Point2(85, 45), hole / 2),
        Contour.Rectangle(30, 20, 40, 20),
    ];

    private static PlanInput Input(IReadOnlyList<Contour> contours, params BankTool[] tools) => new(contours, 10, Aluminum, tools);

    private static PlanResult Plan(double hole, params BankTool[] tools) => AssistPlanner.Plan(Input(Plate(hole), tools));

    private static BankTool Of(int f, BankToolType type, double d) => PlanBank.Mill(f, d) with { Type = type, TipAngle = 118, CornerRadius = 1 };

    [Fact]
    public void Furo_usa_broca_e_fresamento_usa_so_fresa_de_topo()
    {
        PlanResult plan = Plan(8,
            Of(1, BankToolType.CenterDrill, 8), Of(2, BankToolType.Tap, 8), Of(3, BankToolType.BallEndMill, 10), Of(4, BankToolType.BullNoseEndMill, 10),
            Of(5, BankToolType.FaceMill, 10), Of(6, BankToolType.Reamer, 8), PlanBank.Drill(7, 8), PlanBank.Mill(8, 6));
        Assert.Empty(plan.LeftOut);
        Assert.All(plan.Operations, o => Assert.Equal(o.Kind == JobOpKind.Drilling ? 7 : 8, o.Tool.F));
    }

    [Fact]
    public void Ferramenta_inativa_nao_entra()
    {
        PlanResult plan = Plan(8, PlanBank.Mill(1, 10) with { Active = false }, PlanBank.Mill(2, 6), PlanBank.Drill(3, 8) with { Active = false }, PlanBank.Drill(4, 8.02));
        Assert.Equal([4, 2], plan.Operations.Select(o => o.Tool.F!.Value).Distinct());
    }

    [Fact]
    public void Broca_e_a_mais_perto_do_furo_com_menos_de_0_05_de_diferenca()
    {
        Assert.Equal(3, Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8.04), PlanBank.Drill(3, 7.99)).Operations[0].Tool.F);
        Assert.DoesNotContain(Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8.05)).Operations, o => o.Kind == JobOpKind.Drilling);
    }

    [Fact]
    public void Furo_sem_broca_fica_fora_e_o_plano_pede_o_cadastro()
    {
        PlanResult plan = Plan(7, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8));
        Assert.Equal([JobOpKind.Pocket, JobOpKind.Contour], plan.Operations.Select(o => o.Kind));
        string left = Assert.Single(plan.LeftOut);
        Assert.StartsWith("Furo Ø7", left);
        Assert.Contains("adastre uma broca Ø7", left);
    }

    [Fact]
    public void Contorno_usa_a_maior_fresa_ate_12_e_so_com_maiores_a_menor_delas()
    {
        static int F(params BankTool[] mills) => AssistPlanner.Plan(Input([Contour.Rectangle(0, 0, 100, 60)], mills)).Operations.Single().Tool.F!.Value;
        Assert.Equal(2, F(PlanBank.Mill(1, 16), PlanBank.Mill(2, 12), PlanBank.Mill(3, 6)));
        Assert.Equal(3, F(PlanBank.Mill(1, 20), PlanBank.Mill(3, 16)));
    }

    [Fact]
    public void Bolsao_menor_que_todas_as_fresas_fica_fora_e_diz_o_diametro_que_cabe()
    {
        PlanResult plan = AssistPlanner.Plan(Input([Contour.Rectangle(0, 0, 100, 60), Contour.Rectangle(40, 25, 6, 6)], PlanBank.Mill(1, 10)));
        Assert.Equal(JobOpKind.Contour, Assert.Single(plan.Operations).Kind);
        Assert.Contains("até Ø3", Assert.Single(plan.LeftOut));
    }

    [Fact]
    public void Avanco_da_fresa_usa_os_dentes_do_cadastro()
    {
        CamTool two = Plan(8, PlanBank.Mill(1, 10, flutes: 2), PlanBank.Drill(2, 8)).Operations[^1].Tool;
        (double rpm, double feed) = Aluminum.SuggestMill(10, 2)!.Value;
        Assert.Equal((rpm, feed), (two.SpindleRpm, two.FeedXY));
    }

    [Theory]
    [InlineData("dentes")]
    [InlineData("comprimento de corte")]
    public void Fresa_incompleta_nao_e_escolhida_e_o_plano_diz_o_que_completar(string missing)
    {
        BankTool bad = missing == "dentes" ? PlanBank.Mill(1, 10, flutes: null) : PlanBank.Mill(1, 10) with { CuttingLength = null };
        PlanResult plan = Plan(8, bad, PlanBank.Mill(2, 6), PlanBank.Drill(3, 8));
        Assert.DoesNotContain(plan.Operations, o => o.Tool.F == 1);
        Assert.Contains(plan.Notes, n => n.Contains("F1") && n.Contains(missing) && n.Contains("omplete"));
    }

    [Fact]
    public void Broca_certa_mas_incompleta_pede_para_completar_a_ficha_dela()
    {
        PlanResult plan = Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8) with { TipAngle = null });
        string left = Assert.Single(plan.LeftOut);
        Assert.Contains("F2", left);
        Assert.Contains("ângulo da ponta", left);
        Assert.DoesNotContain("adastre", left);
    }

    [Fact]
    public void Armario_vazio_nao_gera_plano_e_explica()
    {
        PlanResult plan = Plan(8);
        Assert.False(plan.Ok);
        Assert.Equal([AssistPlanner.EmptyCabinet], plan.Notes);
        Assert.Equal([AssistPlanner.EmptyCabinet], Plan(8, PlanBank.Mill(1, 10) with { Active = false }).Notes);
    }

    [Fact]
    public void Broca_usa_rotacao_e_avanco_do_cadastro()
    {
        PlanResult plan = Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8) with { Rpm = 4500, FeedXY = 400, FeedZ = 380 });
        CamTool t = plan.Operations[0].Tool;
        Assert.Equal((4500, 400, 380), (t.SpindleRpm, t.FeedXY, t.FeedZ));
        Assert.DoesNotContain(plan.Notes, n => n.Contains("calculad") && n.Contains("F2"));
        Assert.Equal(118, plan.Operations[0].Drill!.TipAngle);
    }

    [Fact]
    public void Broca_sem_corte_no_cadastro_e_calculada_com_aviso()
    {
        PlanResult plan = Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8));
        Assert.Equal(Aluminum.SuggestMill(8, 2)!.Value.Rpm, plan.Operations[0].Tool.SpindleRpm);
        Assert.Contains(plan.Notes, n => n.Contains("F2") && n.Contains("não tem rotação nem avanço"));
    }

    [Fact]
    public void Broca_so_com_rotacao_mantem_a_rotacao_e_calcula_o_avanco_nela()
    {
        PlanResult plan = Plan(8, PlanBank.Mill(1, 10), PlanBank.Drill(2, 8) with { Rpm = 4000 });
        (double rpm, double feed) = Aluminum.SuggestMill(8, 2)!.Value;
        CamTool t = plan.Operations[0].Tool;
        Assert.Equal(4000, t.SpindleRpm);
        Assert.Equal(Math.Round(feed / 4 * 4000 / rpm), t.FeedXY);
        Assert.Contains(plan.Notes, n => n.Contains("F2") && n.Contains("não tem avanço"));
    }
}
