using System.Reflection;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Tests;

/// <summary>CAM-FIXACOES-01 na tela: uma morsa, várias fixações. Com CASILLAS_FOTO = pasta, guarda as fotos 1280×720.</summary>
public class FixacoesViewTests
{
    private static T B2<T>(string name, params object?[] args) => (T)typeof(LoteB2ViewTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args)!;

    private static void Photo(RealWindow w, string name) => typeof(LoteB2ViewTests).GetMethod("Photo", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w, name]);

    private static string Card(RealWindow w) => B2<string>("Card", w);

    private static string Bar(RealWindow w) => B2<string>("Bar", w);

    private static Task Press(RealWindow w, string text) => B2<Task>("Press", w, text);

    private static string Tree(RealWindow w) => B2<string>("Text", w.Get<Control>("SetupTree")) + "\n" + B2<string>("Text", w.Get<Control>("Tree"));

    /// <summary>Bloco 80×30×50 em STL de texto.</summary>
    private static string Stl()
    {
        double[] s = [80, 30, 50];
        var text = new StringBuilder("solid bloco\n");
        void Quad(params (int X, int Y, int Z)[] p)
        {
            foreach (int[] t in new[] { new[] { 0, 1, 2 }, [0, 2, 3] })
            {
                text.Append("facet normal 0 0 0\nouter loop\n");
                foreach (int i in t)
                {
                    text.Append(System.Globalization.CultureInfo.InvariantCulture, $"vertex {p[i].X * s[0]} {p[i].Y * s[1]} {p[i].Z * s[2]}\n");
                }

                text.Append("endloop\nendfacet\n");
            }
        }

        Quad((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0));
        Quad((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1));
        Quad((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1));
        Quad((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0));
        Quad((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0));
        Quad((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1));
        return text.Append("endsolid\n").ToString();
    }

    /// <summary>Faceamento do topo na posição de agora.</summary>
    private static void Face(CamJob job)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(Contour.Rectangle(-5, -5, p.SizeX + 10, p.SizeY + 10));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(2, 6, 5000, 800, 200) { F = 2 }, new CamLevels(30, 5, 2.5, 0, 2.5)) { ContourIndex = 0, FacingStepOverPercent = 60 });
    }

    private static Task Calm(RealWindow w) => RealWindow.Until(() => !(bool)w.Call("get_Calculating")!, "cálculo");

    [Fact]
    public Task Da_primeira_fixacao_ao_programa_com_m00() => RealWindow.Run(async () =>
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("fixacoes").FullName, "bloco.stl");
        File.WriteAllText(path, Stl());
        TriangleMesh raw = StlReader.Read(File.ReadAllBytes(path)).Mesh!;
        var first = new CamJob
        {
            Name = "BLOCO", ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 50, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top), Fixture = new JobFixture("morsa", ""),
            PartStep = CamJobPart.Import(path, raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2.5, XPlus = 2.5, YMinus = 2.5, YPlus = 2.5, ZTop = 2.5, ZBottom = 2.5 },
        };
        Face(first);
        var machine = new MachineProfile { Name = "CENTRO", ParkY = 0 };
        RealWindow w = await B2<Task<RealWindow>>("Open", first, machine);
        CamJob job = w.Get<CamJob>("_job");
        await RealWindow.Until(() => w.Peek("_partFeatures") is not null, "faces da peça");
        await Calm(w);
        string one = w.Get<JobBuild>("_build").Program, saved = CamJobJson.ToJson(job);
        Assert.Contains("+ Fixação", Tree(w), StringComparison.Ordinal);
        Assert.DoesNotContain("M00", one, StringComparison.Ordinal);

        w.Call("AddFixture");
        await Calm(w);
        Assert.Contains("Fixação 2", Card(w), StringComparison.Ordinal);
        Assert.Contains(CamFixtures.PlaceMissing, Card(w), StringComparison.Ordinal);
        Assert.Null(job.WorkOffset); // nada suposto
        Assert.Contains("Confirme a posição", Bar(w), StringComparison.Ordinal);
        Photo(w, "f1-fixacao-nova");

        // pela face: a de cima (já usinada) vai para o mordente fixo
        var faces = w.Get<MeshFeatures>("_partFeatures");
        w.Call("PickPlaceFace", faces.Faces.First(f => f.Normal.Z > 0.9));
        await Press(w, "Mordente fixo");
        await RealWindow.Until(() => w.Peek("_partFeatures") is not null, "faces da peça girada");
        await Calm(w);
        Assert.Equal([ModelTurn.XMinus90], CamFixtures.Place(job, 1).Turns);
        Assert.Contains("Face 1 no mordente fixo, face 2 para cima", Card(w), StringComparison.Ordinal);
        Assert.Contains("O que sobrou da fixação 1: 85 × 52,5 × 35 mm", Card(w), StringComparison.Ordinal);
        await RealWindow.Until(() => w.Get<HashSet<int>>("_partSelection").Count == 1, "face em laranja depois do giro");
        Photo(w, "f2-pela-face");
        await Press(w, "Confirmar posição");
        // confirmada: o clique na face volta a ser o de sempre (criar operação); "Pela face" reabre a escolha
        object top = w.Get<MeshFeatures>("_partFeatures").Faces.First(f => f.Normal.Z > 0.9);
        Assert.False((bool)w.Call("PickPlaceFace", top)!);
        await Press(w, "Pela face");
        Assert.Contains(CamFixtures.PlaceMissing, Card(w), StringComparison.Ordinal);
        Assert.True((bool)w.Call("PickPlaceFace", top)!);
        await Press(w, "Confirmar posição");
        await Press(w, "Pelo giro");
        Assert.Contains("✓ Posição confirmada", Card(w), StringComparison.Ordinal);
        Photo(w, "f3-pelo-giro");

        job.WorkOffset = 55;
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        Face(job);
        w.Call("Refresh", null, true, true, null);
        await Calm(w);
        string all = w.Get<TextBox>("Output").Text!;
        Assert.Contains("M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)", all, StringComparison.Ordinal);
        Assert.Contains("G0 G53 Y0.", all, StringComparison.Ordinal);
        Assert.Contains("FIXAÇÃO 1 · G54", Tree(w), StringComparison.Ordinal);
        Assert.Contains("M00 · girar X −90°", Tree(w), StringComparison.Ordinal);
        Photo(w, "f4-programa-pronto");

        // trocar de fixação não muda o programa nem o que vai para o arquivo
        string file = CamJobJson.ToJson(job);
        w.Call("OpenFixture", 0, null);
        await Calm(w);
        Assert.Equal(0, CamFixtures.Index(job));
        Assert.Equal(all, w.Get<TextBox>("Output").Text);
        Assert.Equal(file, CamJobJson.ToJson(job));
        Assert.Equal(one, w.Get<JobBuild>("_build").Program);

        // mudou a primeira: o bruto da segunda acompanha
        job.Operations[0] = job.Operations[0] with { Enabled = false };
        w.Call("Refresh", null, true, true, null);
        await Calm(w);
        w.Call("OpenFixture", 1, null);
        await Calm(w);
        Assert.Contains("85 × 55 × 35 mm", Card(w), StringComparison.Ordinal);
        Assert.Contains("Fixação 1", Bar(w), StringComparison.Ordinal);
        Photo(w, "f5-falta-na-primeira");

        await Press(w, "Um por fixação");
        await Calm(w);
        Assert.DoesNotContain("M00", w.Get<TextBox>("Output").Text!, StringComparison.Ordinal);
        Assert.StartsWith("%", w.Get<TextBox>("Output").Text!, StringComparison.Ordinal);

        // a primeira continua sendo o trabalho de antes
        CamJob back = CamFixtures.Alone(CamFixtures.Open(job, 0));
        back.Operations[0] = back.Operations[0] with { Enabled = true };
        Assert.Equal(saved, CamJobJson.ToJson(back));
        w.Close();
    });

    /// <summary>CAM-FIXACOES-02: o bolsão da face 1 aparece de lado na fixação 2, antes de ter zero ou operação e depois de cada uma.</summary>
    [Fact]
    public Task Bolsao_da_primeira_aparece_na_segunda() => RealWindow.Run(async () =>
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("fixacoes").FullName, "bloco.stl");
        File.WriteAllText(path, Stl());
        TriangleMesh raw = StlReader.Read(File.ReadAllBytes(path)).Mesh!;
        var first = new CamJob
        {
            Name = "BLOCO", ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 50, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top), Fixture = new JobFixture("morsa", ""),
            PartStep = CamJobPart.Import(path, raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2.5, XPlus = 2.5, YMinus = 2.5, YPlus = 2.5, ZTop = 2.5, ZBottom = 2.5 },
        };
        Face(first);
        first.Contours.Add(Contour.Rectangle(20, 5, 40, 20));
        first.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, new CamTool(2, 6, 5000, 800, 200) { F = 2 }, new CamLevels(30, 5, 0, -10, 2.5)) { ContourIndex = 1, PocketParams = new PocketParams(50, 0, 1) });
        RealWindow w = await B2<Task<RealWindow>>("Open", first, new MachineProfile { Name = "CENTRO", ParkY = 0 });
        CamJob job = w.Get<CamJob>("_job");
        await RealWindow.Until(() => w.Peek("_partFeatures") is not null, "faces da peça");
        await Calm(w);

        w.Call("AddFixture");
        await Calm(w);
        CamFixtures.SetTurns(job, [ModelTurn.XPlus90]); // a face 1 fica virada para quem olha
        w.Call("Refresh", null, true, true, null);
        await Calm(w);
        Assert.NotNull(job.Carried);
        Assert.Contains("com os bolsões e furos feitos antes", Card(w), StringComparison.Ordinal);
        await RealWindow.Until(() => w.Peek("_carriedMesh") is not null, "sobra no 3D");
        Photo(w, "g1-sobra-de-lado");

        CamFixtures.Confirm(job);
        job.WorkOffset = 55;
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        Face(job);
        w.Call("Refresh", null, true, true, null);
        await Calm(w);
        await RealWindow.Until(() => w.Peek("_stockTimeline") is CamStockTimeline { Solid: not null }, "bruto por operação");
        w.Call("Refresh", 0, false, true, null);
        await Calm(w);
        Photo(w, "g2-depois-de-facear");

        w.Call("OpenFixture", 0, null);
        await Calm(w);
        Assert.Null(job.Carried);
        w.Close();
    });
}
