using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CONFERIDOR-01, PR 2: o conferidor no Revisar do Assist, antes de aplicar (plano da F1).</summary>
public class Conferidor01AssistTests
{
    private static readonly Lazy<(PlanInput Input, PlanResult Plan)> F1 = new(() =>
    {
        StepPlanDrawing d = StepPlanSource.FromMesh(MeshFeatures.Analyze(F1Part.Mesh), F1Part.Mesh.Bounds);
        var input = new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], F1Part.Bank().Tools) { Depths = d.Depths, Pockets = d.Pockets };
        return (input, AssistPlanner.Plan(input));
    });

    private static IReadOnlyList<PlanPathRow> Check(double deeper, bool stock = true)
    {
        (PlanInput input, PlanResult plan) = F1.Value;
        PlanReviewResult review = PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed + (d.Label.StartsWith("Degrau", StringComparison.Ordinal) ? deeper : 0)),
            ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 1);
        Assert.True(review.Ok, review.Error);
        Bounds3 box = F1Part.Mesh.Bounds;
        var job = new CamJob { Name = "F1", Zero = JobZero.Legacy, Stock = stock ? new JobStock(box.Min.X - 2, box.Min.Y - 2, 124, 94, 40) : null };
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange(review.Operations!);
        return PlanPathCheck.Run(job, 0, null, F1Part.Bank(), F1Part.Mesh);
    }

    [Fact]
    public void Profundidade_maior_que_a_peca_aparece_com_o_nome_da_operacao()
    {
        IReadOnlyList<PlanPathRow> rows = Check(2);
        PlanPathRow grave = Assert.Single(rows, r => r.Level == CamWarningLevel.Grave);
        Assert.Equal(("Degrau", "Corta 2 mm abaixo da peça: confira a profundidade digitada"), (grave.Operation, grave.Text));
        Assert.Contains(rows, r => r.Level == CamWarningLevel.Ok && r.Text == "Rápido no material: nenhum");
    }

    [Fact]
    public void Plano_certo_nao_tem_grave_e_sem_bruto_nao_diz_que_conferiu()
    {
        Assert.DoesNotContain(Check(0), r => r.Level == CamWarningLevel.Grave);
        // sem o bruto no Trabalho, o desbaste de resto não sai: as outras operações são conferidas contra a peça, o G00 não
        IReadOnlyList<PlanPathRow> open = Check(2, stock: false);
        Assert.Contains(open, r => r is { Level: CamWarningLevel.Grave, Operation: "Degrau" });
        Assert.Contains(open, r => r.Level == CamWarningLevel.NotChecked && r.Text == "Não conferido em Bolsão 3: complete no CAM (falta o bruto no Trabalho)");
        Assert.DoesNotContain(open, r => r.Level == CamWarningLevel.Ok && r.Text.StartsWith("Rápido", StringComparison.Ordinal));
    }
}
