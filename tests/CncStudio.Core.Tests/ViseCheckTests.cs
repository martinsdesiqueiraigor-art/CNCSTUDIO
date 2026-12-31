using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-FIXAR-01: a morsa escolhida contra o bruto e o plano da F1.</summary>
public class ViseCheckTests
{
    private static readonly ViseEntry Vise4 = AssistLibrary.Defaults().Vises[0], Vise5 = AssistLibrary.Defaults().Vises[1];

    private static readonly Lazy<(PlanInput Input, PlanResult Plan)> F1 = new(() =>
    {
        StepPlanDrawing d = StepPlanSource.FromMesh(MeshFeatures.Analyze(F1Part.Mesh), F1Part.Mesh.Bounds);
        var input = new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], F1Part.Bank().Tools) { Depths = d.Depths, Pockets = d.Pockets };
        return (input, AssistPlanner.Plan(input));
    });

    private static StockSolid Stock(double margin = 2)
    {
        Bounds3 b = F1Part.Mesh.Bounds;
        return new StockSolid(StockSolidKind.Box, b.Min.X - margin, b.Max.X + margin, b.Min.Y - margin, b.Max.Y + margin, -40, 0);
    }

    private static ViseReport Run(ViseEntry? vise, ViseAxis? axis = ViseAxis.Y, double? grip = 10, double contourDepth = 40,
        ReleaseStrategy release = ReleaseStrategy.HeldBySetup, StockSolid? stock = null, double? top = 0)
    {
        PlanResult plan = F1.Value.Plan;
        var depths = PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed);
        depths[PlanReview.ReleaseOperationIndex(plan)] = contourDepth;
        return ViseCheck.Run(vise, axis, grip, stock ?? Stock(), plan, F1.Value.Input.Contours, depths, release, top);
    }

    private static string Text(ViseReport r) => string.Join("\n", r.Lines.Select(l => l.Kind + " " + l.Text));

    [Theory]
    [InlineData(ViseAxis.Y)]
    [InlineData(ViseAxis.X)]
    public void Contorno_da_F1_entra_no_mordente_nos_dois_sentidos(ViseAxis axis)
    {
        ViseReport r = Run(Vise5, axis);
        ViseLine hit = Assert.Single(r.Lines, l => l.Text.Contains("no mordente.") && l.Kind == "pending");
        Assert.Equal("\"Contorno da peça\" entra 10 mm no mordente. Digite até 30 mm de profundidade, diminua a pega ou tire o contorno do plano.", hit.Text);
    }

    [Fact]
    public void Contorno_mais_raso_ou_fora_do_plano_nao_entra()
    {
        Assert.Contains("pending Entrada no mordente: não conferida", Text(Run(Vise5, contourDepth: 30)));
        Assert.Contains("pending Entrada no mordente: não conferida", Text(Run(Vise5, release: ReleaseStrategy.OmitContour)));
        Assert.Contains("entra 0,5 mm", Text(Run(Vise5, contourDepth: 30.5)));
        // com sobra maior que a fresa e a entrada dela, o contorno passa antes da face
        Assert.Contains("pending Entrada no mordente: não conferida", Text(Run(new ViseEntry("Grande", 300, 40, 300, 300, 60), stock: Stock(60))));
    }

    [Fact]
    public void Medidas_da_morsa_contra_o_bruto()
    {
        Assert.Contains("pending Comprimento: o bruto de 124 mm sobra para fora do mordente de 100 mm.", Text(Run(Vise4)));
        Assert.DoesNotContain("Comprimento", Text(Run(Vise5)));
        Assert.Contains("bad Abertura: o bruto de 124 mm não cabe (máxima 100 mm).", Text(Run(Vise4, ViseAxis.X)));
        Assert.Contains("bad Pega: 36 mm passa da altura do mordente (35 mm).", Text(Run(Vise5, grip: 36)));
        Assert.Contains("O topo do mordente fica em Z-30.", Text(Run(Vise5)));
    }

    [Fact]
    public void Sem_um_dado_nao_ha_resultado()
    {
        ViseReport none = ViseCheck.Run(null, null, null, null, F1.Value.Plan, F1.Value.Input.Contours, new Dictionary<int, double>(), ReleaseStrategy.NotReviewed, null);
        Assert.Empty(none.Lines);
        Assert.Equal(6, none.Missing.Count);
        Assert.Contains("bloco", Assert.Single(Run(Vise5, stock: Stock() with { Kind = StockSolidKind.Cylinder }).Missing));
        Assert.Equal(["o topo da peça, nas alturas Z"], Run(Vise5, top: null).Missing);
    }

    [Fact]
    public void Fixacao_que_vai_para_o_Trabalho_cabe_na_descricao()
    {
        JobFixture fx = ViseCheck.Fixture(Vise5, ViseAxis.Y, 10);
        Assert.Equal("Morsa 5\" (125 mm), aperto em Y, pega 10 mm", fx.Description);
        Assert.Null(fx.Validate());
        Assert.Null(ViseCheck.Fixture(Vise5 with { Name = new string('M', 100) }, ViseAxis.X, 12.5).Validate());
    }
}
