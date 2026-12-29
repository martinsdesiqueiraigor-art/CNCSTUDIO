using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Tests;

/// <summary>CAM-FIXACOES-03 na tela: a F1 (topo em Z 0 desmarcado, com operações) ganha a 2ª fixação, e trocar o controle limpa o G58 das outras. Com CASILLAS_FOTO = pasta, guarda as fotos.</summary>
public class Fixacoes3ViewTests
{
    private static T B2<T>(string name, params object?[] args) => (T)typeof(LoteB2ViewTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args)!;

    private static void Photo(RealWindow w, string name) => typeof(LoteB2ViewTests).GetMethod("Photo", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w, name]);

    private static Task Calm(RealWindow w) => RealWindow.Until(() => !(bool)w.Call("get_Calculating")!, "cálculo");

    [Fact]
    public Task F1_ganha_fixacao_e_siemens_limpa_o_g58_da_que_nao_esta_aberta() => RealWindow.Run(async () =>
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "tests", "pecas-teste", "F1", "F1.stl")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        folder = Path.Combine(folder!, "tests", "pecas-teste", "F1");
        CamJob first = CamJobJson.FromJson(File.ReadAllText(Path.Combine(folder, "F1.casillas-job"))).Job!;
        first.PartStep = first.PartStep! with { Path = Path.Combine(folder, "F1.stl") };
        Assert.False(first.PartStep.TopAtZero);
        ToolBank bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(folder, "F1.casillas-ferramentas"))).Bank!;
        var machine = new MachineProfile { Name = "CENTRO", ParkY = 0 };
        var view = new JobView { MachineSource = () => machine, BanksSource = () => [bank], ActiveBankId = () => bank.Id };
        var w = new RealWindow(view);
        Assert.Null(view.OpenText(CamJobJson.ToJson(first)));
        w.Call("SetTab", 1);
        w.Get<ToggleButton>("View3DButton").IsChecked = true;
        CamJob job = w.Get<CamJob>("_job");
        await RealWindow.Until(() => w.Peek("_partFeatures") is not null, "faces da peça");
        await Calm(w);
        string operations = string.Join('\n', job.Operations);

        w.Call("AddFixture");
        await RealWindow.Until(() => w.Peek("_partFeatures") is not null, "faces da peça na 2ª fixação");
        await Calm(w);
        Assert.Equal((2, 1), (CamFixtures.Count(job), CamFixtures.Index(job)));
        Assert.True(job.PartStep!.TopAtZero);
        Assert.Equal(operations, string.Join('\n', CamFixtures.All(job)[0].Operations));
        string card = B2<string>("Card", w);
        Assert.Contains("O que sobrou da fixação 1:", card, StringComparison.Ordinal);
        Assert.Contains("Para ver a peça virar no M00, abra no Code", card, StringComparison.Ordinal);
        Assert.DoesNotContain("ainda não simula", card, StringComparison.Ordinal);
        Photo(w, "f3-F1-segunda-fixacao");

        job.WorkOffset = 58;
        w.Call("OpenFixture", 0, null);
        await Calm(w);
        w.Get<ComboBox>("DialectCombo").SelectedIndex = 1;
        await Calm(w);
        Assert.Equal([54, null], CamFixtures.All(job).Select(j => j.WorkOffset));
        Assert.Contains("falta o G5x", B2<string>("Bar", w), StringComparison.OrdinalIgnoreCase);
        Photo(w, "f3-siemens-sem-g58");
        w.Close();
    });
}
