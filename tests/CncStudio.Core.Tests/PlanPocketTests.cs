using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-STEP-01 S3: bolsão de canto pequeno e canal com o desbaste adaptativo (uma fresa, ou desbaste mais resto).</summary>
public class PlanPocketTests
{
    private static readonly Contour Plate = Contour.Rectangle(0, 0, 100, 60);

    private static PlanResult Plan(Contour pocket, params BankTool[] tools) =>
        AssistPlanner.Plan(new PlanInput([Plate, pocket], 10, AssistLibrary.Defaults().Materials[3], tools));

    private static List<CamOperationSpec> Pockets(PlanResult plan) => [.. plan.Operations.Where(o => o.Kind == JobOpKind.Pocket)];

    [Fact]
    public void Canto_pequeno_usa_a_fresa_grande_no_desbaste_e_a_que_entra_no_canto_so_no_resto()
    {
        PlanResult plan = Plan(F1Part.Rounded(30, 15, 60, 40, 3.01), PlanBank.Mill(1, 12), PlanBank.Mill(2, 6));
        List<CamOperationSpec> ops = Pockets(plan);
        Assert.Equal([1, 2], ops.Select(o => o.Tool.F!.Value));
        Assert.All(ops, o => Assert.Equal(PocketStrategy.Adaptive, o.PocketParams!.Strategy));
        Assert.Equal([false, true], ops.Select(o => o.PocketParams!.Rest));
        Assert.Equal([1.8, 0.9], ops.Select(o => o.PocketParams!.OptimalLoad)); // 15% do Ø
        Assert.Contains(plan.Notes, n => n.Contains("limpa só o resto") && n.Contains("0,9 mm"));

        // uma profundidade só para revisar: os dois passos são o mesmo bolsão
        Assert.Equal(2, Assert.Single(PlanReview.DepthsOf(plan), d => d.Kind == JobOpKind.Pocket).OperationIndexes.Count);
    }

    [Fact]
    public void Canal_mais_estreito_que_a_fresa_grande_sai_com_uma_fresa()
    {
        CamOperationSpec op = Assert.Single(Pockets(Plan(F1Part.Rounded(20, 20, 50, 28, 3.9), PlanBank.Mill(1, 12), PlanBank.Mill(2, 6))));
        Assert.Equal(2, op.Tool.F);
        Assert.False(op.PocketParams!.Rest);
    }

    [Fact]
    public void Bolsao_que_os_aneis_ja_faziam_continua_igual()
    {
        CamOperationSpec op = Assert.Single(Pockets(Plan(Contour.Rectangle(30, 15, 30, 25), PlanBank.Mill(1, 12), PlanBank.Mill(2, 6))));
        Assert.Equal(1, op.Tool.F);
        Assert.Equal(PocketStrategy.Rings, op.PocketParams!.Strategy);
    }

    [Fact]
    public void Sem_fresa_para_o_canto_fica_fora_e_diz_o_diametro()
    {
        PlanResult plan = Plan(F1Part.Rounded(30, 15, 60, 40, 3), PlanBank.Mill(1, 12));
        Assert.Empty(Pockets(plan));
        Assert.Contains("os cantos R3 pedem fresa até Ø6", Assert.Single(plan.LeftOut));
    }

    [Fact]
    public void Raio_do_canto_em_facetas_e_lido_e_volta_a_ser_arco()
    {
        List<Point2> v = [];
        (double X, double Y, double From)[] centers = [(27, 3, -90), (27, 17, 0), (3, 17, 90), (3, 3, 180)];
        foreach ((double x, double y, double from) in centers)
        {
            v.AddRange(Enumerable.Range(0, 9).Select(k => (from + (k * 11.25)) * Math.PI / 180).Select(a => new Point2(x + (3 * Math.Cos(a)), y + (3 * Math.Sin(a)))));
        }

        var faceted = new Contour([.. v.Select((p, i) => Segment2.Line(p, v[(i + 1) % v.Count]))]);
        Assert.Equal(3, PlanPocket.CornerRadius(faceted, [])!.Value, 3);
        Assert.False(faceted.OffsetOutside(-2.9).Ok && faceted.OffsetOutside(-3).Ok);

        Contour restored = StepCorners.Restore(faceted);
        Assert.Equal(8, restored.Segments.Count);
        Assert.Equal(4, restored.Segments.Count(s => s.IsArc && Math.Abs(s.Radius - 3.01) < 1e-6));
        Assert.True(restored.OffsetOutside(-3).Ok); // a fresa Ø6 faz a volta na parede
        Assert.Equal(faceted.BoundsXY().MaxX, restored.BoundsXY().MaxX, 6);

        // sem canto arredondado nada muda
        Contour square = Contour.Rectangle(0, 0, 10, 10);
        Assert.Same(square, StepCorners.Restore(square));
        Assert.Null(PlanPocket.CornerRadius(square, []));
    }
}
