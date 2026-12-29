using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>
/// PECA-EXATA-01B1: um reconhecimento só para o CAM e o Assist. A peça de teste F3 (só STEP) tem os testes dela em CncStudio.Step.Tests.
/// </summary>
public class PecaExata01B1Tests
{
    private static readonly ModelTurn[][] Positions = [[], [ModelTurn.Flip], [ModelTurn.XPlus90], [ModelTurn.XMinus90], [ModelTurn.YPlus90], [ModelTurn.YMinus90]];

    private static MeshFeatures Placed(TriangleMesh mesh, params ModelTurn[] turns) => MeshFeatures.Analyze(CamJobPart.Place(mesh, turns, topAtZero: true));

    /// <summary>Nome de cada triângulo que está numa região.</summary>
    private static Dictionary<int, string> ByTriangle(MeshFeatures f) =>
        PartRegions.Read(f).SelectMany(r => r.Faces.SelectMany(i => f.Faces[i].Triangles).Select(t => (t, r.Name))).ToDictionary(x => x.t, x => x.Name);

    private static TriangleMesh Repete() => StlReader.Read(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(F1Part.PathOf("F1.stl"))!, "..", "REPETE", "REPETE.stl"))).Mesh!;

    // ---- fatia 1

    [Fact]
    public void F1_tem_as_nove_regioes_da_imagem_aprovada()
    {
        IReadOnlyList<PartRegion> r = PartRegions.Read(Placed(F1Part.Mesh));
        Assert.Equal(["Degrau", "Bolsão 1", "Bolsão 2", "Bolsão 3", "Rebaixo Ø40", "Furos Ø6 (2)", "Furos Ø6,8 (2)", "Furos Ø9 (4)", "Furo Ø20"], r.Select(x => x.Name));
        Assert.Equal("Y+, por cima", PartRegions.Text(r[2].Opens)); // o bolsão aberto
        Assert.Equal("por cima", PartRegions.Text(r[4].Opens));
        Assert.Equal("X+", PartRegions.Text(r[5].Opens)); // os furos de lado
        Assert.Equal("por cima, por baixo", PartRegions.Text(r[7].Opens));
    }

    [Fact]
    public void Nenhuma_face_fica_em_duas_regioes_e_o_nome_e_o_mesmo_nas_seis_posicoes()
    {
        foreach (TriangleMesh part in (TriangleMesh[])[F1Part.Mesh, Repete()])
        {
            Dictionary<int, string> first = ByTriangle(Placed(part)); // ToDictionary falha se um triângulo sair em duas
            Assert.NotEmpty(first);
            foreach (ModelTurn[] turns in Positions.Skip(1))
            {
                Assert.Equal(first, ByTriangle(Placed(part, turns)));
            }
        }
    }

    [Fact]
    public void O_lado_aberto_acompanha_o_giro_da_peca()
    {
        PartRegion raw = PartRegions.Read(Placed(F1Part.Mesh)).Single(r => r.Name == "Bolsão 2");
        foreach (ModelTurn[] turns in Positions)
        {
            Assert.Equal(PartRegions.Read(Placed(F1Part.Mesh, turns)).Single(r => r.Name == "Bolsão 2").Opens, PartRegions.Turn(raw.Opens, turns));
        }
    }

    [Theory]
    [InlineData(ModelTurn.YMinus90, 40, 90)]
    [InlineData(ModelTurn.XPlus90, 120, 40)]
    public void Peca_deitada_nao_sugere_contorno_menor_que_ela(ModelTurn turn, double width, double height)
    {
        MeshFeatures f = Placed(F1Part.Mesh, turn);
        StepPlanDrawing d = StepPlanSource.FromMesh(f, f.Mesh.Bounds);
        Assert.NotNull(d.OutlineProblem);
        (double x0, double y0, double x1, double y1) = d.Contours[0].BoundsXY();
        Assert.Equal((width, height), (Math.Round(x1 - x0, 1), Math.Round(y1 - y0, 1)));

        // com uma fresa que alcança a altura toda, o plano de antes cortava a peça
        BankTool mill = new(90) { Name = "Fresa longa", Type = BankToolType.EndMill, Diameter = 12, Flutes = 4, CuttingLength = 130, StickOut = 135 };
        PlanResult plan = AssistPlanner.Plan(new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], [mill])
        {
            Depths = d.Depths, Pockets = d.Pockets, OutlineProblem = d.OutlineProblem,
        });
        Assert.DoesNotContain(plan.Operations, o => o.Kind == JobOpKind.Contour && o.ContourIndex == 0);
        Assert.Contains(plan.LeftOut, x => x.StartsWith("Contorno da peça: nesta posição", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Notes, n => n.StartsWith("Contorno da peça por último", StringComparison.Ordinal));
    }

    [Fact]
    public void Peca_em_pe_continua_com_o_contorno_dela()
    {
        foreach (ModelTurn[] turns in (ModelTurn[][])[[], [ModelTurn.Flip]])
        {
            MeshFeatures f = Placed(F1Part.Mesh, turns);
            Assert.Null(StepPlanSource.FromMesh(f, f.Mesh.Bounds).OutlineProblem);
        }
    }

    // ---- fatia 2

    /// <summary>A parede de um bolsão, com a peça deitada, tem a peça em cima: não pode virar um fundo a usinar.</summary>
    [Theory]
    [InlineData(ModelTurn.XPlus90)]
    [InlineData(ModelTurn.XMinus90)]
    [InlineData(ModelTurn.YPlus90)]
    [InlineData(ModelTurn.YMinus90)]
    public void Face_com_a_peca_por_cima_nao_entra_no_plano(ModelTurn turn)
    {
        MeshFeatures f = Placed(F1Part.Mesh, turn);
        StepPlanDrawing d = StepPlanSource.FromMesh(f, f.Mesh.Bounds);
        Assert.Contains(d.Notes, n => n.Contains("face(s) com a peça por cima ficaram de fora"));
        var part = new DropCutter(f.Mesh, 0.05);
        foreach (int i in d.Pockets.Keys)
        {
            (double x0, double y0, double x1, double y1) = d.Contours[i].BoundsXY();
            double floor = f.Mesh.Bounds.Max.Z - d.Depths[i];
            Assert.True((part.TipHeight((x0 + x1) / 2, (y0 + y1) / 2) ?? floor) <= floor + 0.05, $"há peça acima do fundo {floor:0.##}");
        }
    }

    private static Point3 P(double x, double y, double z) => new(x, y, z);

    private static void Quad(List<(Point3, Point3, Point3)> t, Point3 a, Point3 b, Point3 c, Point3 d)
    {
        t.Add((a, b, c));
        t.Add((a, c, d));
    }

    private const int Sides = 64;

    /// <summary>Seção horizontal, na altura z, de um furo de raio r que passa pelo centro em Z 0, inclinado para X+.</summary>
    private static Point3[] Ring(double r, double z, double degrees = 0) => [.. Enumerable.Range(0, Sides).Select(i =>
    {
        double a = 2 * Math.PI * i / Sides, k = degrees * Math.PI / 180;
        return P((r * Math.Cos(a) / Math.Cos(k)) + (z * Math.Tan(k)), r * Math.Sin(a), z);
    })];

    /// <summary>Face plana entre o quadrado da placa (meio lado 30) e o anel.</summary>
    private static void Cap(List<(Point3, Point3, Point3)> t, Point3[] ring, double z, bool up)
    {
        Point3 Corner(int i)
        {
            double a = 2 * Math.PI * i / Sides, c = Math.Cos(a), s = Math.Sin(a), k = 30 / Math.Max(Math.Abs(c), Math.Abs(s));
            return P(k * c, k * s, z);
        }

        Between(t, [.. Enumerable.Range(0, Sides).Select(Corner)], ring, up);
    }

    private static void Between(List<(Point3, Point3, Point3)> t, Point3[] outer, Point3[] inner, bool up)
    {
        for (int i = 0; i < Sides; i++)
        {
            int j = (i + 1) % Sides;
            if (up)
            {
                Quad(t, outer[i], outer[j], inner[j], inner[i]);
            }
            else
            {
                Quad(t, outer[j], outer[i], inner[i], inner[j]);
            }
        }
    }

    private static void Wall(List<(Point3, Point3, Point3)> t, Point3[] low, Point3[] high)
    {
        for (int i = 0; i < Sides; i++)
        {
            Quad(t, low[(i + 1) % Sides], low[i], high[i], high[(i + 1) % Sides]);
        }
    }

    private static void Box(List<(Point3, Point3, Point3)> t)
    {
        Point3[] c = [P(-30, -30, 0), P(30, -30, 0), P(30, 30, 0), P(-30, 30, 0)];
        for (int k = 0; k < 4; k++)
        {
            Point3 a = c[k], b = c[(k + 1) % 4];
            Quad(t, a, b, P(b.X, b.Y, 20), P(a.X, a.Y, 20));
        }
    }

    /// <summary>Placa 60 × 60 × 20 com um furo Ø10 passante no ângulo dado.</summary>
    private static MeshFeatures Tilted(double degrees)
    {
        var t = new List<(Point3, Point3, Point3)>();
        Box(t);
        Point3[] low = Ring(5, 0, degrees), high = Ring(5, 20, degrees);
        Cap(t, high, 20, true);
        Cap(t, low, 0, false);
        Wall(t, low, high);
        return Placed(new TriangleMesh(t));
    }

    /// <summary>Placa 60 × 60 × 20 com furo Ø8 passante e rebaixo Ø16 × 5 por cima.</summary>
    private static TriangleMesh Counterbore()
    {
        var t = new List<(Point3, Point3, Point3)>();
        Box(t);
        Cap(t, Ring(8, 20), 20, true);
        Cap(t, Ring(4, 0), 0, false);
        Wall(t, Ring(8, 15), Ring(8, 20));
        Between(t, Ring(8, 15), Ring(4, 15), true);
        Wall(t, Ring(4, 0), Ring(4, 15));
        return new TriangleMesh(t);
    }

    private static StepPlanDrawing Read(MeshFeatures f) => StepPlanSource.FromMesh(f, f.Mesh.Bounds);

    private static PlanInput Input(StepPlanDrawing d, params BankTool[] tools) => new(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], tools)
    {
        Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh, OutlineProblem = d.OutlineProblem,
    };

    private static BankTool Mill(int f, double d, double cut) => new(f) { Name = $"Fresa Ø{d}", Type = BankToolType.EndMill, Diameter = d, Flutes = 4, CuttingLength = cut, StickOut = cut + 5 };

    private static BankTool Drill(int f, double d) => new(f) { Name = $"Broca Ø{d}", Type = BankToolType.Drill, Diameter = d, TipAngle = 118, CuttingLength = 60, Rpm = 2000, FeedXY = 200, FeedZ = 200 };

    [Fact]
    public void Rebaixo_sobre_furo_e_lido_igual_pelo_CAM_e_pelo_Assist()
    {
        MeshFeatures f = Placed(Counterbore());
        HoleReport cam = HoleRecognizer.Recognize(f, f.Mesh);
        HoleGroup hole = Assert.Single(cam.Groups);
        Assert.Equal((8.0, -5.0, -20.0, true), (Math.Round(hole.Diameter, 2), Math.Round(hole.TopZ, 2), Math.Round(hole.BottomZ, 2), hole.Through));
        Assert.StartsWith("Rebaixo Ø16 × 5 sobre furo Ø8: é da fresa", Assert.Single(cam.Rejected).Reason);

        StepPlanDrawing d = Read(f);
        int recess = Assert.Single(d.Recesses);
        Assert.Equal(5, d.Depths[recess], 2);

        // há broca Ø16 no armário, e mesmo assim o rebaixo é da fresa; a broca Ø8 vem depois, a partir do fundo dele
        PlanResult plan = AssistPlanner.Plan(Input(d, Mill(1, 6, 25), Drill(2, 8), Drill(3, 16)));
        CamOperationSpec[] ops = [.. plan.Operations.Where(o => o.ContourIndex != 0)];
        Assert.Equal([(JobOpKind.Pocket, "Rebaixo Ø16", -5.0), (JobOpKind.Drilling, "Furo Ø8", -20.0)], ops.Select(o => (o.Kind, o.Label, Math.Round(o.Levels.BottomZ, 2))));
        Assert.DoesNotContain(plan.Operations, o => o.Tool.F == 3);
    }

    /// <summary>O caminho do clique na peça: a face no raio do clique, o menu dela, e a operação criada ou trocada. Não só a lista dos furos.</summary>
    [Fact]
    public void Clicar_na_parede_do_rebaixo_recusa_a_furacao_e_no_furo_de_baixo_aceita()
    {
        MeshFeatures f = Placed(Counterbore());
        Point3 c = f.Faces.First(x => x.Kind == FaceKind.Hole).Center;
        MeshFace recess = f.PickFace(new Point3(c.X, c.Y, -2.5), new Point3(1, 0.02, 0)).Face!;
        MeshFace hole = f.PickFace(new Point3(c.X, c.Y, -10), new Point3(1, 0.02, 0)).Face!;
        Assert.Equal((16.0, 8.0), (Math.Round(recess.Diameter, 1), Math.Round(hole.Diameter, 1)));
        Assert.Contains(FaceMenuRules.ForJob(f, recess, 0).Items, i => i.Kind == JobOpKind.Drilling);

        const string why = "Rebaixo Ø16 × 5 sobre furo Ø8: é da fresa";
        var job = new CamJob();
        Assert.StartsWith(why, CamJobFromGeometry.Unavailable(JobOpKind.Drilling, f, [recess], [], 0));
        Assert.StartsWith(why, CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, [recess], [], 0).Error);
        Assert.StartsWith(why, CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, [hole, recess], [], 0).Error);
        Assert.Empty(job.Operations);

        Assert.Null(CamJobFromGeometry.Unavailable(JobOpKind.Drilling, f, [hole], [], 0));
        Assert.Null(CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, [hole], [], 0).Error);
        Assert.StartsWith(why, CamJobFromGeometry.Update(job, 0, f, [recess], [], LoopFilter.All, 0)); // Trocar seleção
        Assert.Equal(8, job.Contours[job.Operations.Single().ContourIndices![0]].Segments[0].Radius * 2, 1);
    }

    [Fact]
    public void Furo_que_termina_no_rebaixo_do_outro_lado_vai_ate_o_fundo_da_peca()
    {
        MeshFeatures f = Placed(Counterbore(), ModelTurn.Flip);
        HoleReport cam = HoleRecognizer.Recognize(f, f.Mesh);
        Assert.Equal((-20.0, true), (Math.Round(cam.Groups.Single().BottomZ, 2), cam.Groups.Single().Through));
        StepPlanDrawing d = Read(f);
        Assert.Equal(20, d.Depths.Single().Value, 2);
        Assert.Contains(d.Notes, n => n.Contains("fechado(s) por cima (Ø16)"));

        var job = new CamJob();
        Assert.Null(CamJobFromGeometry.Add(job, JobOpKind.Drilling, f, cam.Groups.Single().Faces, [], 0).Error);
        Assert.Equal(-20, job.Operations.Single().Levels.BottomZ, 2);
        Assert.True(job.Operations.Single().Drill!.TipThrough);
    }

    [Theory]
    [InlineData(0.3, true)]
    [InlineData(1, false)]
    [InlineData(5, false)]
    [InlineData(9, false)]
    public void Furo_a_mais_de_meio_grau_e_inclinado_para_o_CAM_e_para_o_Assist(double degrees, bool vertical)
    {
        MeshFeatures f = Tilted(degrees);
        MeshFace hole = f.Faces.Single(x => x.Kind == FaceKind.Hole);
        HoleReport cam = HoleRecognizer.Recognize(f, f.Mesh);
        StepPlanDrawing d = Read(f);
        Assert.Equal(vertical ? 1 : 0, cam.Groups.Count);
        Assert.Equal(vertical ? 1 : 0, d.Depths.Count);
        string? button = CamJobFromGeometry.Unavailable(JobOpKind.Drilling, f, [hole], [], 0);
        if (vertical)
        {
            Assert.Null(button);
            return;
        }

        Assert.StartsWith($"Furo inclinado: Ø10 a {degrees}° da vertical", Assert.Single(cam.Rejected).Reason);
        Assert.Contains($"Ø10 a {degrees}°", button);
        Assert.Contains(d.Notes, n => n.StartsWith($"1 furo(s) inclinado(s) (Ø10 a {degrees}°) ficaram de fora", StringComparison.Ordinal));
    }

    [Fact]
    public void Furo_de_lado_diz_o_lado()
    {
        MeshFeatures f = Placed(F1Part.Mesh);
        Assert.Contains(Read(f).Notes, n => n.StartsWith("2 furo(s) de lado (Ø6 em X+) ficaram de fora", StringComparison.Ordinal));
        Assert.Equal(2, HoleRecognizer.Recognize(f, f.Mesh).Rejected.Count(x => x.Reason.StartsWith("Furo de lado: Ø6, abre em X+", StringComparison.Ordinal)));
    }

    // ---- fatia 3

    [Fact]
    public void Janela_de_canto_vivo_entra_no_plano_e_o_cartao_diz_o_que_sobra()
    {
        StepPlanDrawing d = Read(Placed(Repete()));
        int window = Assert.Single(d.Windows);
        Assert.Equal(20, d.Depths[window], 2);
        (double x0, double y0, double x1, double y1) = d.Contours[window].BoundsXY();
        Assert.Equal((20.0, 20.0), (Math.Round(x1 - x0, 2), Math.Round(y1 - y0, 2)));

        PlanResult plan = AssistPlanner.Plan(Input(d, Mill(1, 8, 25)));
        CamOperationSpec op = plan.Operations.Single(o => o.ContourIndex == window);
        Assert.Equal((JobOpKind.Pocket, "Janela", -20.0), (op.Kind, op.Label, Math.Round(op.Levels.BottomZ, 2)));
        PlanChoice card = plan.Strategies.Single(c => c.Title.StartsWith("Janela", StringComparison.Ordinal));
        Assert.Contains("sobra o raio da fresa neles (R4)", card.Check);
    }

    /// <summary>Peça em quadrados de 10 mm: cada número é a altura do topo ali (0 = vazio). Paredes cortadas em todas as alturas, sem vértice solto.</summary>
    private static TriangleMesh Blocks(double[][] rows)
    {
        double[] levels = [0, .. rows.SelectMany(r => r).Where(h => h > 0).Distinct().Order()];
        double H(int i, int j) => j >= 0 && j < rows.Length && i >= 0 && i < rows[j].Length ? rows[j][i] : 0;
        var t = new List<(Point3, Point3, Point3)>();
        for (int j = 0; j < rows.Length; j++)
        {
            for (int i = 0; i < rows[j].Length; i++)
            {
                double h = H(i, j), x = 10 * i, y = 10 * j;
                if (h <= 0)
                {
                    continue;
                }

                Quad(t, P(x, y, h), P(x + 10, y, h), P(x + 10, y + 10, h), P(x, y + 10, h));
                Quad(t, P(x, y, 0), P(x, y + 10, 0), P(x + 10, y + 10, 0), P(x + 10, y, 0));
                foreach ((double other, Point3 a, Point3 b) in new[]
                {
                    (H(i, j - 1), P(x, y, 0), P(x + 10, y, 0)), (H(i + 1, j), P(x + 10, y, 0), P(x + 10, y + 10, 0)),
                    (H(i, j + 1), P(x + 10, y + 10, 0), P(x, y + 10, 0)), (H(i - 1, j), P(x, y + 10, 0), P(x, y, 0)),
                })
                {
                    for (int k = 0; k + 1 < levels.Length; k++)
                    {
                        if (levels[k] >= other && levels[k + 1] <= h)
                        {
                            Quad(t, P(a.X, a.Y, levels[k]), P(b.X, b.Y, levels[k]), P(b.X, b.Y, levels[k + 1]), P(a.X, a.Y, levels[k + 1]));
                        }
                    }
                }
            }
        }

        return new TriangleMesh(t);
    }

    [Fact]
    public void Bolsao_aberto_com_outra_parte_da_peca_na_saida_fica_fora_com_o_motivo()
    {
        // o bolsão de 20 × 20 (altura 10) abre para Y+ num rasgo mais fundo (5), e do outro lado do rasgo a peça sobe de novo
        double[] full = [20, 20, 20, 20, 20, 20], pocket = [20, 20, 10, 10, 20, 20], groove = [5, 5, 5, 5, 5, 5];
        StepPlanDrawing d = Read(Placed(Blocks([full, full, pocket, pocket, groove, groove, full, full])));
        int open = d.Pockets.Single(p => p.Value.Border == PocketBorder.Mixed && Math.Abs(d.Depths[p.Key] - 10) < 0.01).Key;
        PlanResult blocked = AssistPlanner.Plan(Input(d, Mill(1, 8, 25)));
        Assert.DoesNotContain(blocked.Operations, o => o.ContourIndex == open);
        Assert.Contains(blocked.LeftOut, x => x.Contains("do lado aberto há material da peça acima do fundo"));

        // sem a parede do outro lado, entra
        d = Read(Placed(Blocks([full, full, pocket, pocket])));
        PlanResult free = AssistPlanner.Plan(Input(d, Mill(1, 8, 25)));
        Assert.Contains(free.Operations, o => o.Geometry?.Border == PocketBorder.Mixed && o.Label == "Bolsão 1");
    }

    [Fact]
    public void Degrau_de_um_lado_so_entra_como_degrau()
    {
        StepPlanDrawing d = Read(Placed(Blocks([[10, 20, 20, 20], [10, 20, 20, 20], [10, 20, 20, 20]])));
        PlanResult plan = AssistPlanner.Plan(Input(d, Mill(1, 8, 25)));
        Assert.Contains(plan.Operations, o => o.Label == "Degrau" && o.Geometry?.Border == PocketBorder.Mixed && o.Levels.BottomZ == -10);
    }
}
