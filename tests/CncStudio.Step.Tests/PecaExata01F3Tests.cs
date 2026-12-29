using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Step.Tests;

/// <summary>PECA-EXATA-01B1: a peça F3, lida do STEP, contra as medidas de projeto (tests/pecas-teste/F3/LEIA-ME.md).</summary>
public class PecaExata01F3Tests
{
    private static readonly TriangleMesh Raw = StepMeshReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "F3", "F3.step"))).Mesh!;

    private static MeshFeatures Placed(params ModelTurn[] turns) => MeshFeatures.Analyze(CamJobPart.Place(Raw, turns, topAtZero: true));

    [Fact]
    public void Cada_regiao_sai_com_o_nome_a_medida_e_o_lado_de_projeto()
    {
        // tamanho em X e Y e altura da caixa de cada região
        (string Name, string Opens, double X, double Y, double Z)[] expected =
        [
            ("Degrau 1", "X−, Y+, Y−, por cima", 20, 75, 8),
            ("Degrau 2", "X+, X−, Y−, por cima", 140, 15, 14),
            ("Bolsão 1", "X+, por cima", 25, 20, 8),
            ("Bolsão 2", "por cima", 30, 22, 10),
            ("Bolsão 3", "por cima", 40, 30, 12),
            ("Janela", "por cima, por baixo", 20, 20, 30),
            ("Rebaixo Ø16 nº 1", "por baixo", 16, 16, 5),
            ("Rebaixo Ø16 nº 2", "por cima", 16, 16, 5),
            ("Furo Ø6", "X−", 16.8, 6, 6),
            ("Furos Ø8 (2), 25 mm", "por cima, por baixo", 26, 30, 30),
            ("Furo Ø8, 30 mm", "por cima, por baixo", 8, 8, 30),
            ("Furo Ø8 inclinado a 5°", "", 8, 10.7, 30),
            ("Furo Ø8 inclinado a 15°", "", 8, 16.3, 30),
            ("Furo Ø24", "por cima, por baixo", 24, 24, 30),
        ];
        IReadOnlyList<PartRegion> read = PartRegions.Read(Placed());
        Assert.Equal(expected.Select(e => (e.Name, e.Opens)), read.Select(r => (r.Name, PartRegions.Text(r.Opens))));
        foreach ((PartRegion r, var e) in read.Zip(expected))
        {
            Point3 s = r.Box.Max - r.Box.Min;
            Assert.True(Math.Abs(s.X - e.X) < 0.1 && Math.Abs(s.Y - e.Y) < 0.1 && Math.Abs(s.Z - e.Z) < 0.1, $"{r.Name}: {s.X:0.##} × {s.Y:0.##} × {s.Z:0.##}");
        }
    }

    [Theory]
    [InlineData(ModelTurn.Flip)]
    [InlineData(ModelTurn.XPlus90)]
    [InlineData(ModelTurn.XMinus90)]
    [InlineData(ModelTurn.YPlus90)]
    [InlineData(ModelTurn.YMinus90)]
    public void Virar_a_peca_nao_troca_nenhum_nome(ModelTurn turn)
    {
        static Dictionary<int, string> Names(MeshFeatures f) =>
            PartRegions.Read(f).SelectMany(r => r.Faces.SelectMany(i => f.Faces[i].Triangles).Select(t => (t, r.Name))).ToDictionary(x => x.t, x => x.Name);
        Assert.Equal(Names(Placed()), Names(Placed(turn)));
    }

    private static BankTool Mill(int n, double dia, double cut) => new(n) { Name = $"Fresa D{dia}", Type = BankToolType.EndMill, Diameter = dia, Flutes = 4, CuttingLength = cut, StickOut = cut + 5 };

    private static BankTool Drill(int n, double dia) => new(n) { Name = $"Broca D{dia}", Type = BankToolType.Drill, Diameter = dia, TipAngle = 118, CuttingLength = 60, Rpm = 2000, FeedXY = 200, FeedZ = 200 };

    [Fact]
    public void O_plano_da_F3_gera_e_simula_sem_rapido_no_material_e_sem_entrar_na_peca()
    {
        MeshFeatures f = Placed();
        TriangleMesh mesh = f.Mesh;
        StepPlanDrawing d = StepPlanSource.FromMesh(f, mesh.Bounds);
        BankTool[] tools = [Mill(1, 16, 35), Mill(2, 10, 35), Mill(3, 8, 32), Mill(4, 6, 20), Drill(5, 8), Drill(6, 16), Drill(7, 20)];
        Bounds3 b = mesh.Bounds;
        var stock = new JobStock(b.Min.X - 2, b.Min.Y - 2, 144, 94, 30);
        PlanResult plan = AssistPlanner.Plan(new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], tools)
        {
            Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh,
            OutlineProblem = d.OutlineProblem, Stock = stock,
        });
        Assert.Empty(plan.LeftOut);
        Assert.Equal(["Degrau 1", "Degrau 2", "Furo Ø8", "Furo Ø8", "Rebaixo Ø16", "Janela", "Bolsão 1", "Bolsão 2", "Bolsão 3", "Furo Ø24: broca Ø20", "Furo Ø24: interpolar", "Furo Ø8", "Contorno da peça"],
            plan.Operations.Select(o => o.Label));
        Assert.Contains(d.Notes, n => n.StartsWith("2 furo(s) inclinado(s) (Ø8 a 5°, Ø8 a 15°)", StringComparison.Ordinal));
        Assert.Contains(d.Notes, n => n.StartsWith("1 furo(s) de lado (Ø6 em X−)", StringComparison.Ordinal));

        var job = new CamJob { Name = "F3", ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = stock, PartMesh = mesh };
        job.Contours.AddRange(d.Contours);
        job.Operations.AddRange(plan.Operations);
        var bank = new ToolBank("f3", "F3", ToolBankMachine.Mill) { Tools = [.. tools] };
        CamStockTimeline material = CamStockTimeline.Compute(job, null, bank);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, material, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Empty(material.RapidNotes);

        // o mesmo conferidor da tela do CAM: nada grave, e o programa inteiro conferido
        PathReport path = PathCheck.Run(job, build, null, bank, material, mesh);
        Assert.Empty(path.Answers.SelectMany(a => a.Findings).Where(x => x.Grave).Select(x => x.Text + " " + x.Detail));
        Assert.Null(path[PathQuestion.Cut]!.Unchecked);

        // no fundo de cada região o bruto simulado bate com a peça, e em nenhum ponto a fresa entrou nela
        Assert.True(material.ShowAfter(job.Operations.Count - 1));
        double At(double x, double y) => material.Map!.GetHeightAt((float)(b.Min.X + x), (float)(b.Max.Y - y)); // X e Y do desenho
        Assert.Equal(-8, At(10, 40), 2);
        Assert.Equal(-14, At(70, 82), 2);
        Assert.Equal(-8, At(130, 18), 2);
        Assert.Equal(-10, At(43, 19), 2);
        Assert.Equal(-12, At(33, 53), 2);
        Assert.Equal(0, At(48, 53), 2); // a ilha
        Assert.Equal(-5, At(120 + 6, 40), 2); // o fundo plano do rebaixo
        Assert.True(At(78, 18) <= -29.9 && At(90, 53) <= -29.9);
        // a janela (X68 a 88, Y8 a 28, R5) está aberta até o fundo da peça, sem película
        for (double x = 68.5; x <= 87.5; x += 0.5)
        {
            for (double y = 8.5; y <= 27.5; y += 0.5)
            {
                double inX = Math.Max(0, Math.Abs(x - 78) - 5), inY = Math.Max(0, Math.Abs(y - 18) - 5);
                if (Math.Sqrt((inX * inX) + (inY * inY)) < 4.4)
                {
                    Assert.Equal(-30, At(x, y), 3);
                }
            }
        }

        NeverCutsThePart(mesh, material);
    }

    /// <summary>
    /// Com fresa comprida nada impede o corte por falta de alcance: a parede de um bolsão, vista de lado, não pode virar um fundo a usinar
    /// quando a peça está por cima dela.
    /// </summary>
    [Theory]
    [InlineData(ModelTurn.Flip)]
    [InlineData(ModelTurn.XPlus90)]
    [InlineData(ModelTurn.XMinus90)]
    [InlineData(ModelTurn.YPlus90)]
    [InlineData(ModelTurn.YMinus90)]
    public void Em_qualquer_posicao_o_plano_nao_corta_a_peca(ModelTurn turn)
    {
        MeshFeatures f = Placed(turn);
        StepPlanDrawing d = StepPlanSource.FromMesh(f, f.Mesh.Bounds);
        BankTool[] tools = [Mill(1, 16, 170), Mill(2, 8, 160), Mill(3, 6, 150), Drill(4, 8), Drill(5, 6), Drill(6, 20)];
        Bounds3 b = f.Mesh.Bounds;
        var stock = new JobStock(b.Min.X - 2, b.Min.Y - 2, b.Max.X - b.Min.X + 4, b.Max.Y - b.Min.Y + 4, b.Max.Z - b.Min.Z);
        PlanResult plan = AssistPlanner.Plan(new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], tools)
        {
            Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh,
            OutlineProblem = d.OutlineProblem, Stock = stock,
        });
        if (plan.Operations.Count == 0)
        {
            return; // nada a fazer por cima nesta posição
        }

        var job = new CamJob { Name = "F3", ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Stock = stock, PartMesh = f.Mesh };
        job.Contours.AddRange(d.Contours);
        job.Operations.AddRange(plan.Operations);
        CamStockTimeline material = CamStockTimeline.Compute(job, null, new ToolBank("f3", "F3", ToolBankMachine.Mill) { Tools = [.. tools] });
        Assert.Empty(material.RapidNotes);
        Assert.True(material.ShowAfter(job.Operations.Count - 1));
        NeverCutsThePart(f.Mesh, material);
    }

    private static void NeverCutsThePart(TriangleMesh mesh, CamStockTimeline material)
    {
        Bounds3 b = mesh.Bounds;
        var part = new DropCutter(mesh, 0.05);
        for (double x = b.Min.X + 1; x < b.Max.X - 1; x += 0.7)
        {
            for (double y = b.Min.Y + 1; y < b.Max.Y - 1; y += 0.7)
            {
                double low = double.MaxValue; // a célula do mapa arredonda a parede: vale o ponto mais baixo em volta
                foreach ((double dx, double dy) in new[] { (0d, 0d), (.6, 0), (-.6, 0), (0, .6), (0, -.6) })
                {
                    low = Math.Min(low, part.TipHeight(x + dx, y + dy) ?? b.Min.Z);
                }

                Assert.True(material.Map!.GetHeightAt((float)x, (float)y) >= low - 0.02, $"a fresa entrou na peça em X{x:0.#} Y{y:0.#}");
            }
        }
    }

    [Fact]
    public void Deitada_o_contorno_fica_fora_e_em_pe_entra()
    {
        static string? Problem(MeshFeatures f) => StepPlanSource.FromMesh(f, f.Mesh.Bounds).OutlineProblem;
        Assert.Null(Problem(Placed()));
        Assert.Null(Problem(Placed(ModelTurn.Flip)));
        Assert.NotNull(Problem(Placed(ModelTurn.YMinus90)));
    }
}
