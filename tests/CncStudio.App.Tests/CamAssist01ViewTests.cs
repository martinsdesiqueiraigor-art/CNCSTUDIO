using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;
using CncStudio.App.Graphics;
using CncStudio.App.Modules;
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
}
