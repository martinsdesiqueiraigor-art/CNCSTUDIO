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
    public void Contornos_da_F1_nao_se_cruzam() => Assert.Empty(ContourAudit.Check(F1.Contours).Errors);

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
    public void Bolsao_aberto_fica_fora_com_aviso()
    {
        Assert.DoesNotContain(F1.Contours, c => Math.Abs(Size(c).W - 20) < 0.1 && Math.Abs(Size(c).H - 15) < 0.1);
        Assert.Contains(F1.Notes, n => n.StartsWith("1 bolsão(ões) aberto(s)", StringComparison.Ordinal));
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
