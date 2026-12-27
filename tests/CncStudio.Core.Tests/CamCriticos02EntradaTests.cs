using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-02, defeito 2 (A2): o arco de entrada e de saída não pode entrar na peça.</summary>
public class CamCriticos02EntradaTests
{
    private static readonly CamTool D10 = new(1, 10, 3000, 600, 200, "TOPO D10");
    private static readonly CamTool V = new(7, 10, 8000, 800, 300, "Fresa V 90");
    private static readonly CamLevels Levels = new(20, 2, 0, -5, 5);

    /// <summary>Quanto o corte abaixo do topo entra na parede (mm), medido no percurso gerado, com o centro a <paramref name="r"/> dela.</summary>
    private static double Invasion(CamOperation op, Contour wall, double r, bool inside, double below = 0)
    {
        List<Point2> polygon = wall.Sample(0.001);
        double worst = 0;
        ToolMove from = op.Moves[0];
        foreach (ToolMove m in op.Moves.Skip(1))
        {
            if (m.Z < below - 1e-6 && m.Kind != MoveKind.Rapid)
            {
                Segment2 s = m.Kind == MoveKind.Feed ? Segment2.Line(from.XY, m.XY) : Segment2.Arc(from.XY, m.XY, m.Center, m.Kind == MoveKind.ArcCcw);
                var points = new List<Point2> { from.XY };
                points.AddRange(s.Sample(0.0005));
                points.Add(m.XY);
                foreach (Point2 p in points)
                {
                    double d = wall.ClosestPoint(p).Point.DistanceTo(p);
                    worst = Math.Max(worst, CamOperations.PointInside(polygon, p) == inside || d < 0.002 ? r - d : r + d);
                }
            }

            from = m;
        }

        return worst;
    }

    [Theory]
    [InlineData(40, 12, 3, "1", "2")] // o caso da auditoria: 1 mm dentro da parede oposta
    [InlineData(40, 16, 8, "2", "6")]
    public void Contorno_por_dentro_recusa_a_entrada_que_nao_cabe_e_diz_a_que_cabe(double w, double h, double lead, string deep, string fits)
    {
        Contour slot = Contour.Rectangle(0, 0, w, h);
        OperationResult r = CamOperations.Contour(slot, D10, Levels, new ContourParams(ContourSide.Inside, LeadRadius: lead));
        Assert.False(r.Ok);
        Assert.Contains($"entraria {deep} mm", r.Error);
        Assert.Contains($"até {fits} mm", r.Error);

        // a que a mensagem manda usar passa e não invade
        OperationResult ok = CamOperations.Contour(slot, D10, Levels, new ContourParams(ContourSide.Inside, LeadRadius: double.Parse(fits)));
        Assert.True(ok.Ok, ok.Error);
        Assert.InRange(Invasion(ok.Operation!, slot, 5, inside: true), 0, 0.011);
    }

    [Theory]
    [InlineData(PocketStrategy.Rings)]
    [InlineData(PocketStrategy.ZigZag)]
    [InlineData(PocketStrategy.Parallel)]
    public void Acabamento_do_bolsao_recusa_a_entrada_que_nao_cabe(PocketStrategy strategy)
    {
        Contour slot = Contour.Rectangle(0, 0, 40, 12);
        PocketParams p = new PocketParams(60, 0.2, 3) with { Strategy = strategy, Entry = strategy == PocketStrategy.Parallel ? PocketEntry.Plunge : PocketEntry.Default };
        OperationResult r = CamOperations.Pocket(slot, D10, Levels, p);
        Assert.False(r.Ok);
        Assert.Contains("raio de entrada", r.Error);
        OperationResult ok = CamOperations.Pocket(slot, D10, Levels, p with { LeadRadius = 2 });
        Assert.True(ok.Ok, ok.Error);
        Assert.InRange(Invasion(ok.Operation!, slot, 5, inside: true), 0, 0.011);
    }

    [Fact]
    public void Furo_pouco_maior_que_a_fresa_tambem_e_conferido()
    {
        // Ø12 com fresa Ø10: o centro anda num círculo de raio 1, e só cabe entrada até 1
        Contour hole = Contour.Circle(new Point2(30, 30), 6);
        Assert.Contains("até 1 mm", CamOperations.Contour(hole, D10, Levels, new ContourParams(ContourSide.Inside, LeadRadius: 2)).Error);
        OperationResult ok = CamOperations.Contour(hole, D10, Levels, new ContourParams(ContourSide.Inside, LeadRadius: 1));
        Assert.True(ok.Ok, ok.Error);
        Assert.InRange(Invasion(ok.Operation!, hole, 5, inside: true), 0, 0.011);
    }

    [Fact]
    public void Contorno_por_fora_confere_o_outro_braco_da_peca()
    {
        // U com vão de 12: o trecho mais longo é a parede de dentro do vão
        Contour u = Contour.FromPoints([new(0, 0), new(32, 0), new(32, 60), new(22, 60), new(22, 2), new(10, 2), new(10, 60), new(0, 60)]);
        Contour longInside = Contour.FromPoints([new(0, 0), new(32, 0), new(32, 50), new(22, 60), new(22, 2), new(10, 2), new(10, 60), new(0, 50)]);
        Assert.True(CamOperations.Contour(u, D10, Levels, new ContourParams(ContourSide.Outside)).Ok); // entra pelo lado de fora
        OperationResult r = CamOperations.Contour(longInside, D10, Levels, new ContourParams(ContourSide.Outside));
        Assert.Contains("até 2 mm", r.Error);
    }

    [Fact]
    public void Compensacao_no_controle_confere_o_centro_da_fresa_e_a_reta_de_entrada()
    {
        var p = new ContourParams(ContourSide.Inside, ControllerComp: true, LeadRadius: 6);
        Assert.Contains("compensação no controle", CamOperations.Contour(Contour.Rectangle(0, 0, 60, 12), D10, Levels, p).Error);
        Assert.True(CamOperations.Contour(Contour.Rectangle(0, 0, 60, 40), D10, Levels, p).Ok);
    }

    [Fact]
    public void Entrada_em_rampa_confere_o_arco_de_saida()
    {
        var p = new ContourParams(ContourSide.Inside) { RampAngle = 3 };
        Assert.Contains("até 2 mm", CamOperations.Contour(Contour.Rectangle(0, 0, 40, 12), D10, Levels, p).Error);
    }

    [Fact]
    public void Acabamento_com_ilha_confere_a_ilha_perto_da_entrada()
    {
        Contour box = Contour.Rectangle(0, 0, 80, 60);
        Contour island = Contour.Rectangle(30, 11.5, 20, 20); // vão de 11,5 com a parede de baixo, onde a fresa entra
        PocketParams p = new(60, 0.2, 5);
        OperationResult r = CamOperations.PocketWithIslands(box, [island], D10, Levels, p);
        Assert.Contains("raio de entrada", r.Error);
        OperationResult ok = CamOperations.PocketWithIslands(box, [island], D10, Levels, p with { LeadRadius = 1.5 });
        Assert.True(ok.Ok, ok.Error);
        Assert.InRange(Invasion(ok.Operation!, island, 5, inside: false), 0, 0.011);
    }

    [Theory]
    [InlineData(ContourSide.Outside, true)]
    [InlineData(ContourSide.Outside, false)]
    [InlineData(ContourSide.Inside, true)]
    [InlineData(ContourSide.Inside, false)]
    public void Chanfro_com_o_eixo_na_aresta_entra_pelo_lado_sem_material(ContourSide side, bool ccw)
    {
        // V 90°, largura = profundidade (o caso comum): o eixo anda na aresta e a entrada tem de vir de fora da peça
        Contour box = Contour.Rectangle(0, 0, 60, 40);
        OperationResult r = CamOperations.Chamfer(ccw ? box : box.Reversed(), V, Levels, new ChamferParams(side, 90, 1, 1, 3));
        Assert.True(r.Ok, r.Error);
        Assert.InRange(Invasion(r.Operation!, box, 0, side == ContourSide.Inside), 0, 0.011);
    }

    [Fact]
    public void Chanfro_num_rasgo_estreito_confere_a_aresta_oposta()
    {
        OperationResult r = CamOperations.Chamfer(Contour.Rectangle(0, 0, 40, 4), V, Levels, new ChamferParams(ContourSide.Inside, 90, 1, 2, 3));
        Assert.Contains("até 2 mm", r.Error);
    }

    [Fact]
    public void Assist_propoe_o_raio_que_cabe_e_diz()
    {
        // furo Ø24: broca Ø22 e fresa Ø21, o centro anda num círculo de raio 1,5
        var bank = new BankTool[]
        {
            new(1) { Name = "Topo 21", Type = BankToolType.EndMill, Diameter = 21, Flutes = 3, CuttingLength = 40 },
            new(2) { Name = "Broca 22", Type = BankToolType.Drill, Diameter = 22, CuttingLength = 80, TipAngle = 118, Rpm = 430, FeedXY = 55 },
        };
        var input = new PlanInput([Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(40, 30), 12)], 20, new MaterialEntry("Alumínio", MaterialGroup.Aluminum, 300, 0.2, 1.0), bank);
        PlanResult plan = AssistPlanner.Plan(input);
        CamOperationSpec bore = Assert.Single(plan.Operations, o => o.Kind == JobOpKind.Pocket);
        Assert.Equal(1.5, bore.PocketParams!.LeadRadius, 2);
        Assert.Contains(plan.Notes, n => n.Contains("raio de entrada do acabamento em 1,5 mm"));
        OperationResult r = CamOperations.Pocket(input.Contours[1], bore.Tool, bore.Levels, bore.PocketParams with { PreDrillPoint = new Point2(40, 30) });
        Assert.True(r.Ok, r.Error);
        Assert.InRange(Invasion(r.Operation!, input.Contours[1], 10.5, inside: true), 0, 0.011);
    }

    [Fact]
    public void Cam_rapido_diminui_a_entrada_que_nao_tem_campo_e_avisa()
    {
        var v = new System.Text.Json.Nodes.JsonObject();
        foreach (System.Text.Json.Nodes.JsonNode? f in System.Text.Json.Nodes.JsonNode.Parse(CamQuickJson.Catalog())!.AsArray())
        {
            v[(string)f!["id"]!] = f["def"]!.DeepClone();
        }

        v["op"] = 1; // contorno por dentro
        Assert.DoesNotContain("Raio de entrada", CamQuickJson.Generate(v.ToJsonString()));
        v["RH"] = 12;
        System.Text.Json.Nodes.JsonNode r = System.Text.Json.Nodes.JsonNode.Parse(CamQuickJson.Generate(v.ToJsonString()))!;
        Assert.True((bool)r["ok"]!, r.ToJsonString());
        Assert.Contains(r["warnings"]!.AsArray(), w => ((string)w!).Contains("Raio de entrada diminuído"));
    }
}
