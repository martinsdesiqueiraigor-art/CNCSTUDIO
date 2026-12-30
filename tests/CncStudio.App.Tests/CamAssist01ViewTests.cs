using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;
using CncStudio.App.Graphics;
using CncStudio.App.Modules;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Tests;

/// <summary>CAM-ASSIST-01 na tela, com a peça F3: o clique escolhe a região inteira, as cores dizem a situação e cada fixação lembra a escolha.</summary>
public class CamAssist01ViewTests
{
    private static string Folder()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "tests", "pecas-teste", "F3", "F3.step")))
        {
            root = Path.GetDirectoryName(root);
        }

        return Path.Combine(root!, "tests", "pecas-teste", "F3");
    }

    private static string Texts(Control root) => string.Join("\n", root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)
        .Select(t => t.Text is { Length: > 0 } s ? s : string.Concat(t.Inlines?.OfType<Run>().Select(r => r.Text) ?? [])));

    private static async Task<(JobView View, RealWindow Window)> Open()
    {
        string folder = Folder();
        ToolBank bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(folder, "F3.casillas-ferramentas"))).Bank!;
        var machine = new MachineProfile { Name = "CENTRO", ParkY = 0 };
        var view = new JobView { MachineSource = () => machine, BanksSource = () => [bank], ActiveBankId = () => bank.Id, JobPath = Path.Combine(folder, "F3.casillas-job") };
        var window = new RealWindow(view);
        await (Task)window.Call("ImportPartStep", Path.Combine(folder, "F3.step"))!;
        await RealWindow.Until(() => view.StepPlan is not null, "peça lida");
        return (view, window);
    }

    private static PartRegion Region(JobView view, string name) => view.NamedRegions.Regions.Single(r => r.Name == name);

    /// <summary>Um clique de verdade no 3D: o raio sai de perto da face, de frente para ela.</summary>
    private static void Click(RealWindow w, int face, bool ctrl = false)
    {
        MeshFeatures features = w.Get<MeshFeatures>("_partFeatures");
        MeshFace f = features.Faces[face];
        TriangleMesh mesh = features.Mesh;
        int t = f.Triangles[0];
        (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
        Point3 u = b - a, v = c - a;
        var n = new Point3((u.Y * v.Z) - (u.Z * v.Y), (u.Z * v.X) - (u.X * v.Z), (u.X * v.Y) - (u.Y * v.X));
        double size = n.DistanceTo(default);
        n = new Point3(n.X / size, n.Y / size, n.Z / size);
        var at = new Point3((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
        var from = new Point3(at.X + (n.X * 0.4), at.Y + (n.Y * 0.4), at.Z + (n.Z * 0.4));
        w.Call("OnPartClicked", null, new SceneClickEventArgs(from, new Point3(-n.X, -n.Y, -n.Z), 0.001, ctrl));
    }

    private static int[] Orange(RealWindow w) => [.. ((IEnumerable<int>)w.Call("PaintedFaces")!).Order()];

    private static HashSet<int> Chosen(RealWindow w) => w.Get<HashSet<int>>("_partSelection");

    private static int Wall(RealWindow w, PartRegion r) =>
        r.Faces.First(f => w.Get<MeshFeatures>("_partFeatures").Faces[f] is { Kind: FaceKind.Plane } p && Math.Abs(p.Normal.Z) < 0.01);

    [Fact]
    public Task Um_clique_escolhe_a_regiao_inteira_e_o_segundo_so_a_face() => RealWindow.Run(async () =>
    {
        (JobView view, RealWindow w) = await Open();
        PartRegion pocket = Region(view, "Bolsão 1");
        int wall = Wall(w, pocket);

        Click(w, wall);
        Assert.Equal(pocket.Faces.Order(), Orange(w));
        Assert.Equal(PartRegions.PickFaces(w.Get<MeshFeatures>("_partFeatures"), pocket).Order(), Chosen(w).Order());
        await Task.Delay(300);
        Assert.Contains("Bolsão 1", Texts((Control)w.Get<TreeView>("SetupTree").SelectedItem!), StringComparison.Ordinal);
        Assert.Contains("Bolsão 1 · ", Texts(w.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);

        Click(w, wall);
        Assert.Equal([wall], Orange(w));
        Assert.Empty(w.Get<HashSet<int>>("_pickedRegions"));
        await Task.Delay(300);
        Assert.DoesNotContain("Bolsão 1 · ", Texts(w.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);

        Click(w, wall); // o terceiro limpa, como antes
        Assert.Empty(Orange(w));

        // o fundo sozinho não é a região: a linha dela não fica marcada
        int floor = PartRegions.PickFaces(w.Get<MeshFeatures>("_partFeatures"), pocket)[0];
        Click(w, floor);
        Assert.Equal(pocket.Faces.Order(), Orange(w));
        Click(w, floor);
        Assert.Equal([floor], Orange(w));
        Assert.False(w.Get<Dictionary<TreeViewItem, int>>("_regionRows").ContainsKey((TreeViewItem)w.Get<TreeView>("SetupTree").SelectedItem!)); // a árvore vai para a linha da face
        Assert.Empty(w.Get<HashSet<int>>("_pickedRegions"));
        w.Close();
    });

    [Fact]
    public Task O_Ctrl_soma_e_tira_regioes_e_a_arvore_mostra_a_mesma_escolha() => RealWindow.Run(async () =>
    {
        (JobView view, RealWindow w) = await Open();
        PartRegion pocket = Region(view, "Bolsão 1"), one = Region(view, "Degrau 1"), two = Region(view, "Degrau 2");
        Click(w, Wall(w, pocket));
        Click(w, Wall(w, one), ctrl: true);
        Click(w, Wall(w, two), ctrl: true);
        Assert.Equal(pocket.Faces.Concat(one.Faces).Concat(two.Faces).Distinct().Order(), Orange(w));
        await Task.Delay(300);
        Assert.Contains("3 regiões: Degrau 1, Degrau 2 e Bolsão 1", Texts(w.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);

        // pela árvore: a mesma escolha, tirada pela linha da região
        var rows = w.Get<Dictionary<TreeViewItem, (CamGeoRow Row, IReadOnlyList<PartItem> Items)>>("_pickRows");
        TreeViewItem row = w.Get<Dictionary<TreeViewItem, int>>("_regionRows").First(r => view.NamedRegions.Regions[r.Value].Name == "Degrau 1").Key;
        w.Call("Choose", rows[row].Items, true, true);
        Assert.Equal(pocket.Faces.Concat(two.Faces).Distinct().Order(), Orange(w));

        // face fora de região segue como antes: só ela
        MeshFeatures features = w.Get<MeshFeatures>("_partFeatures");
        HashSet<int> inRegion = [.. view.NamedRegions.Regions.SelectMany(r => r.Faces)];
        int free = features.Faces.First(f => f.Kind == FaceKind.Plane && !inRegion.Contains(f.Id) && f.Normal.X < -0.99).Id;
        Click(w, free);
        Assert.Equal([free], Orange(w));
        w.Close();
    });

    [Fact]
    public Task A_operacao_a_mao_continua_saindo_da_escolha() => RealWindow.Run(async () =>
    {
        (JobView view, RealWindow w) = await Open();
        PartRegion pocket = Region(view, "Bolsão 2");
        Click(w, Wall(w, pocket));
        w.Call("AddFrom", new JobFaceItem("bolsao", "Bolsão", JobOpKind.Pocket, ContourSide.Inside), w.Call("SelectedFaces"), Array.Empty<MeshEdge>());
        CamOperationSpec op = Assert.Single(w.Get<CamJob>("_job").Operations);
        Assert.Equal(JobOpKind.Pocket, op.Kind);
        Assert.Equal(-10, op.Levels.BottomZ, 2);
        Assert.Empty(Orange(w));
        w.Close();
    });

    /// <summary>Aplica o plano do Assist na fixação aberta, como a tela: profundidades do modelo e saída de 0,5 mm.</summary>
    private static void Plan(JobView view, RealWindow w, PlanDone done, double contour)
    {
        CamJob job = w.Get<CamJob>("_job");
        ToolBank bank = view.BanksSource!()[0];
        StepPlanDrawing d = view.StepPlan!;
        StockSolid stock = CamJobStock.Check(job).Solid!;
        var input = new PlanInput(d.Contours, d.Thickness, AssistLibrary.Defaults().Materials[3], bank.Tools)
        {
            Depths = d.Depths, PartThickness = d.Thickness, Pockets = d.Pockets, Recesses = d.Recesses, Steps = d.Steps, Windows = d.Windows, PartMesh = d.Mesh,
            OutlineProblem = d.OutlineProblem, Regions = d.Regions, RegionOf = d.RegionOf, Choices = new Dictionary<string, string>(), JobOperations = job.Operations,
            Stock = new JobStock(stock.MinX, stock.MinY, stock.SizeX, stock.SizeY, -stock.MinZ), StockAbove = stock.MaxZ, Done = done, DoneKey = view.PlanDoneKey,
        };
        PlanResult plan = AssistPlanner.Plan(input);
        PlanReviewResult review = PlanReview.Review(plan, input, null, PlanReview.DepthsOf(plan).ToDictionary(x => x.Key, x => x.Label == "Contorno da peça" ? contour : x.Presumed),
            ReleaseStrategy.HeldBySetup, new PlanHeights(50, 2, 0), exit: 0.5);
        Assert.Null(review.Error);
        view.AddStepPlan(plan.WithStock(input.Contours), review.Operations!);
    }

    private static Task Read(RealWindow w) => RealWindow.Until(() => w.Peek("_regionDone") is not null && !(bool)w.Get<object>("_chainPending"), "regiões lidas");

    private static string[] Named(JobView view, RealWindow w, RegionState state) =>
        [.. view.NamedRegions.Regions.Zip(w.Get<IReadOnlyList<RegionMark>>("_marks")).Where(m => m.Second.State == state).Select(m => m.First.Name).Order(StringComparer.Ordinal)];

    private static string Row(JobView view, RealWindow w, string name) =>
        w.Get<Dictionary<TreeViewItem, TextBlock>>("_markTexts")[w.Get<Dictionary<TreeViewItem, int>>("_regionRows").First(r => view.NamedRegions.Regions[r.Value].Name == name).Key].Text!;

    [Fact]
    public Task Verde_e_o_que_a_fixacao_1_usinou_e_amarelo_o_que_abre_por_outro_lado() => RealWindow.Run(async () =>
    {
        (JobView view, RealWindow w) = await Open();
        w.Get<CamJob>("_job").StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 2, ZBottom = 2 };
        w.Get<CamJob>("_job").Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        w.Call("Refresh", null, false, true, null);
        await Read(w);
        Assert.Equal(["Furo Ø6", "Rebaixo Ø16 nº 1"], Named(view, w, RegionState.OtherSide));
        Assert.Empty(Named(view, w, RegionState.Done));
        Click(w, Wall(w, Region(view, "Bolsão 1"))); // abre a lista de regiões
        Assert.Equal("abre por baixo", Row(view, w, "Rebaixo Ø16 nº 1"));
        Assert.Equal("abre pelo lado X−", Row(view, w, "Furo Ø6"));

        Plan(view, w, PlanDone.None, 23);
        await Read(w);
        string[] cut = Named(view, w, RegionState.Done);
        Assert.Equal(10, cut.Length);
        Assert.Contains("Bolsão 1", cut);
        Assert.Equal(["Furo Ø6", "Rebaixo Ø16 nº 1"], Named(view, w, RegionState.OtherSide));

        w.Call("AddFixture");
        await RealWindow.Until(() => view.StepPlan is not null, "peça da fixação 2");
        w.Call("Turn", (IReadOnlyList<ModelTurn>)[ModelTurn.Flip]);
        await RealWindow.Until(() => view.StepPlan is not null, "peça virada");
        CamFixtures.Confirm(w.Get<CamJob>("_job"));
        w.Call("Refresh", null, false, true, null);
        await Read(w);
        Assert.Equal(cut, Named(view, w, RegionState.Done));
        Assert.Equal(["Furo Ø6"], Named(view, w, RegionState.OtherSide));
        w.Close();
    });

    [Fact]
    public Task Cada_fixacao_lembra_as_suas_regioes() => RealWindow.Run(async () =>
    {
        (JobView view, RealWindow w) = await Open();
        string[] Picked() => [.. w.Get<HashSet<int>>("_pickedRegions").Select(r => view.NamedRegions.Regions[r].Name).Order(StringComparer.Ordinal)];
        await Read(w);
        Click(w, Wall(w, Region(view, "Bolsão 1")));
        Click(w, Region(view, "Furo Ø6").Faces[0], ctrl: true); // a amarela pode ser escolhida, e o painel diz por que pede outra fixação
        Assert.Equal(["Bolsão 1", "Furo Ø6"], Picked());
        await Task.Delay(300);
        Assert.Contains("Furo Ø6: abre pelo lado X−: nesta posição a ferramenta não chega nela. Deite a peça noutra fixação.", Texts(w.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);

        w.Call("AddFixture");
        await RealWindow.Until(() => view.StepPlan is not null, "peça da fixação 2");
        Assert.Empty(Picked());
        w.Call("Turn", (IReadOnlyList<ModelTurn>)[ModelTurn.Flip]);
        await RealWindow.Until(() => view.StepPlan is not null, "peça virada");
        CamFixtures.Confirm(w.Get<CamJob>("_job"));
        w.Call("Refresh", null, false, true, null);
        Click(w, Region(view, "Rebaixo Ø16 nº 1").Faces[0]);
        Assert.Equal(["Rebaixo Ø16 nº 1"], Picked());

        w.Call("OpenFixture", 0, null);
        w.Call("OpenFixture", 1, null); // ida e volta antes de a peça ser lida: a escolha da 1 não se perde
        await RealWindow.Until(() => view.StepPlan is not null, "fixação 2 de novo");
        Assert.Equal(["Rebaixo Ø16 nº 1"], Picked());
        w.Call("OpenFixture", 0, null);
        await RealWindow.Until(() => view.StepPlan is not null, "fixação 1 de novo");
        Assert.Equal(["Bolsão 1", "Furo Ø6"], Picked());
        Assert.Equal(Region(view, "Bolsão 1").Faces.Concat(Region(view, "Furo Ø6").Faces).Order(), Orange(w));
        w.Close();
    });
}
