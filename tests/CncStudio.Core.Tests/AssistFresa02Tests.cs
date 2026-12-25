using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-FRESA-02: flange Ø100 com cubo Ø44 × 16 e furo Ø24 (a peça do teste do Igor em 25/12), sem os seis furos Ø9.</summary>
public class AssistFresa02Tests
{
    private static readonly MaterialEntry Aluminum = new("Alumínio", MaterialGroup.Aluminum, 300, 0.2, 1.0);

    private static BankTool Mill(int f, double diameter, double cut, double? stickOut = null) =>
        new(f) { Name = $"Topo D{diameter}", Type = BankToolType.EndMill, Diameter = diameter, Flutes = 3, CuttingLength = cut, StickOut = stickOut };

    private static readonly BankTool D16 = Mill(1, 16, 45), D2 = Mill(8, 2, 60), D50 = Mill(9, 50, 12, 60), B22 = PlanBank.Drill(10, 22);

    /// <summary>Peça de revolução: raio e altura de cada ponto do perfil, do centro do fundo até voltar a ele.</summary>
    private static TriangleMesh Revolve(params (double R, double Z)[] profile)
    {
        const int n = 96;
        var t = new List<(Point3, Point3, Point3)>();
        for (int i = 0; i < n; i++)
        {
            double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
            static Point3 At((double R, double Z) p, double a) => new(p.R * Math.Cos(a), p.R * Math.Sin(a), p.Z);
            for (int k = 0; k < profile.Length; k++)
            {
                (double R, double Z) p = profile[k], q = profile[(k + 1) % profile.Length];
                t.Add((At(p, a0), At(p, a1), At(q, a1)));
                t.Add((At(p, a0), At(q, a1), At(q, a0)));
            }
        }

        return new TriangleMesh(t);
    }

    private static readonly TriangleMesh FlangeMesh = Revolve((12, 0), (50, 0), (50, 10), (22, 10), (22, 26), (12, 26));

    private static PlanInput Input(TriangleMesh mesh, params BankTool[] tools)
    {
        StepPlanDrawing d = StepPlanSource.FromMesh(MeshFeatures.Analyze(mesh), mesh.Bounds);
        Assert.True(d.Ok);
        return new PlanInput(d.Contours, d.Thickness, Aluminum, tools) { Depths = d.Depths, Pockets = d.Pockets, PartThickness = d.Thickness };
    }

    [Fact]
    public void Degrau_sai_com_a_fresa_de_50_e_o_furo_com_broca_e_interpolacao()
    {
        PlanInput input = Input(FlangeMesh, D16, D2, D50, B22);
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal(["Degrau F9 -16", "Furo Ø24: broca Ø22 F10 -26", "Furo Ø24: interpolar F1 -26", "Contorno da peça F1 -26"],
            plan.Operations.Select(o => FormattableString.Invariant($"{o.Label} F{o.Tool.F} {o.Levels.BottomZ:0.##}")));
        Assert.Empty(plan.LeftOut);
        Assert.Equal(12, plan.Operations[0].Levels.StepDown, 3); // nunca mais que o comprimento de corte
        Assert.Equal(PocketEntry.PreDrill, plan.Operations[2].PocketParams!.Entry);

        // a revisão aceita a Ø50 que corta 12 mm (desce em passes) e a peça solta no contorno, nunca no degrau
        PlanReviewResult review = PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(d => d.Key, d => d.Presumed),
            ReleaseStrategy.OmitContour, new PlanHeights(50, 2, 0), exit: 1);
        Assert.True(review.Ok, review.Error);
        Assert.DoesNotContain(review.Operations!, o => o.Label == "Contorno da peça");
        Assert.Contains(review.Operations!, o => o.Label == "Degrau");

        // aplicado no CAM: gera, sem rápido no material, com o degrau e o furo limpos e o cubo inteiro
        var job = new CamJob { Name = "FLANGE", ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = new JobStock(-52, -52, 104, 104, 26) };
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange(plan.Operations);
        var bank = new ToolBank("b", "b", ToolBankMachine.Mill) { Tools = [D16, D2, D50, B22] };
        CamStockTimeline material = CamStockTimeline.Compute(job, null, bank);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, material, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Empty(material.RapidNotes);
        Assert.True(material.ShowAfter(2));
        float At(double x, double y) => material.Map!.GetHeightAt(x, y);
        Assert.Equal(-16, At(23, 0), 2);
        Assert.Equal(-16, At(51, 51), 2); // até o canto do bruto
        Assert.Equal(0, At(17, 0), 2);
        Assert.True(At(11.5, 0) <= -26 + 0.01);
    }

    [Fact]
    public void Fresa_fina_nao_e_escolhida_quando_ha_outra_e_avisa_quando_e_a_unica()
    {
        PlanResult both = AssistPlanner.Plan(Input(FlangeMesh, D16, D2));
        Assert.Equal(3, both.Operations.Count);
        Assert.All(both.Operations, o => Assert.Equal(1, o.Tool.F));
        Assert.Contains(both.Notes, n => n.StartsWith("Furo Ø24: sem broca no armário", StringComparison.Ordinal));

        PlanResult only = AssistPlanner.Plan(Input(FlangeMesh, D2));
        Assert.All(only.Operations, o => Assert.Equal(8, o.Tool.F));
        Assert.Contains(only.Notes, n => n.StartsWith("Atenção: F8", StringComparison.Ordinal));
    }

    [Fact]
    public void Avanco_por_dente_acompanha_o_diametro_da_fresa()
    {
        Assert.Equal(0.016, Aluminum.ToothFeed(2), 6);
        Assert.Equal(0.128, Aluminum.ToothFeed(16), 6);
        Assert.Equal(0.2, Aluminum.ToothFeed(50), 6);
        PlanResult plan = AssistPlanner.Plan(Input(FlangeMesh, D16));
        CamTool tool = plan.Operations[^1].Tool;
        Assert.Equal(tool.SpindleRpm * 0.128 * 3, tool.FeedXY, 0);
        Assert.Contains(plan.Notes, n => n.StartsWith("Avanço de F1", StringComparison.Ordinal));
    }

    [Fact]
    public void Degrau_estreito_sai_com_uma_volta_da_fresa_grande()
    {
        // 4 mm de largura: a Ø16 não cabe como bolsão, mas cobre tudo por fora da parede
        PlanInput input = Input(Revolve((0, 0), (50, 0), (50, 10), (46, 10), (46, 20), (0, 20)), Mill(1, 30, 45), Mill(2, 3, 30));
        CamOperationSpec step = AssistPlanner.Plan(input).Operations[0];
        Assert.Equal("Degrau", step.Label);
        Assert.Equal(JobOpKind.Contour, step.Kind);
        Assert.Equal(1, step.Tool.F);
        Assert.Equal(-10, step.Levels.BottomZ, 3);
        PlanResult plan = AssistPlanner.Plan(input);
        Assert.Equal("Contorno da peça", plan.Operations[PlanReview.ReleaseOperationIndex(plan)].Label);
    }

    [Fact]
    public void Degrau_com_parte_mais_alta_em_volta_continua_fora_com_aviso()
    {
        // anel de fora mais alto que o rebaixo do meio: a borda de fora sobe, é bolsão fechado e nunca degrau aberto
        StepPlanDrawing groove = StepPlanSource.FromMesh(MeshFeatures.Analyze(Revolve((0, 0), (50, 0), (50, 20), (40, 20), (40, 10), (20, 10), (20, 20), (0, 20))),
            new Bounds3(new(-50, -50, 0), new(50, 50, 20)));
        Assert.DoesNotContain(groove.Pockets.Values, p => p.Border == PocketBorder.Open);
    }

    [Fact]
    public void Sem_fresa_que_alcance_o_degrau_fica_na_lista_do_que_falta()
    {
        PlanResult plan = AssistPlanner.Plan(Input(FlangeMesh, Mill(1, 16, 10)));
        Assert.Contains(plan.LeftOut, x => x.StartsWith("Degrau:", StringComparison.Ordinal));
    }

    [Fact]
    public void Material_e_espessura_do_Assist_entram_no_trabalho_sem_trocar_o_bruto_definido()
    {
        var job = new CamJob { Name = "A", ProgramNumber = 1, WorkOffset = 54 };
        CamJobStock.FillFromPlan(job, "Alumínio 6061", 26);
        Assert.Equal("Alumínio 6061", job.Material);
        Assert.Equal(26, job.PartHeight);
        Assert.Equal((0d, 0d), (job.StockShape!.ZTop, job.StockShape.ZBottom));
        Assert.Null(job.StockShape.XMinus); // a sobra em X e Y não foi informada: fica vazia
        Assert.Equal("Alumínio 6061", CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!.Material);

        var known = new CamJob { Stock = new JobStock(0, 0, 10, 10, 5) };
        CamJobStock.FillFromPlan(known, null, 26);
        Assert.Equal(5, known.Stock!.Thickness);
        Assert.Null(known.StockShape);
        Assert.Null(known.Material);
    }
}
