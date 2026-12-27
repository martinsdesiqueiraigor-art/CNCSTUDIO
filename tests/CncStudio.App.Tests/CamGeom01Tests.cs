using Avalonia.Controls;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>CAM-GEOM-01: arquivo no topo, trabalho novo vazio e geometrias do torno.</summary>
public class CamGeom01Tests
{
    private static string Part(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "pecas", file));

    [Fact]
    public Task Inicio_comeca_vazio_e_o_topo_tem_o_arquivo_nas_tres_abas() => RealWindow.Run(async () =>
    {
        var cam = new CamView();
        var window = new RealWindow(cam);
        CamHomeView home = cam.FindControl<CamHomeView>("HomePanel")!;
        StackPanel bar = cam.FindControl<StackPanel>("FileBar")!;
        Assert.False(bar.IsVisible);
        Assert.Empty(home.OpenNow!());

        home.NewLatheJob!();
        await RealWindow.Until(() => cam.LatheJob.IsVisible, "torno");
        Assert.Null(cam.LatheJob.Job.Profile);
        Assert.Empty(cam.LatheJob.Job.Operations);
        Assert.Equal(["Novo", "Abrir", "Salvar", "Abrir peça"], bar.Children.OfType<Button>().Select(b => Avalonia.Automation.AutomationProperties.GetName(b)));
        foreach (int tab in new[] { 0, 1, 2 })
        {
            typeof(LatheJobView).GetMethod("SetTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(cam.LatheJob, [tab]);
            Assert.True(bar.IsEffectivelyVisible);
        }

        Assert.Null(cam.LatheJob.OpenText(Part("T1.casillas-job")));
        CamOpenItem open = Assert.Single(home.OpenNow!());
        Assert.True(open is { Lathe: true, Changed: false });
        home.NewLatheJob!(); // sem alteração: não pergunta
        await RealWindow.Until(() => cam.LatheJob.Job.Profile is null, "novo");
        Assert.Empty(home.OpenNow!());
        window.Close();
    });

    [Fact]
    public Task Abrir_peca_nao_troca_o_nome_que_o_trabalho_ja_tem() => RealWindow.Run(() =>
    {
        var view = new LatheJobView();
        var window = new RealWindow(view);
        void Open(string file) => typeof(LatheJobView).GetMethod("NameFromPart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(view, [file]);
        Open("eixo.step");
        Assert.Equal("EIXO", view.Job.Name); // trabalho novo: o nome vem da peça
        Open("flange.step");
        Assert.Equal("FLANGE", view.Job.Name);
        view.Job.Name = "T2";
        Open("eixo.step");
        Assert.Equal("T2", view.Job.Name);
        Assert.Null(view.OpenText(Part("T1.casillas-job")));
        string saved = view.Job.Name;
        Open("eixo.step");
        Assert.Equal(saved, view.Job.Name);
        window.Close();
        return Task.CompletedTask;
    });

    /// <summary>Clica no meio de um trecho do Perfil, como o mouse.</summary>
    private static void ClickLine(RealWindow window, string key)
    {
        LatheProfileView view = window.Get<LatheProfileView>("Preview");
        window.Click(window.At(view, view.PointOn(key)!.Value));
    }

    private static List<string> Texts(Control c) => [.. c.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "")];

    [Fact]
    public Task Lista_perfil_e_campos_andam_juntos() => RealWindow.Run(async () =>
    {
        var view = new LatheJobView();
        var window = new RealWindow(view);
        Assert.Null(view.OpenText(Part("T1.casillas-job")));
        LatheJob job = view.Job;
        job.Operations.Clear();
        job.Operations.Add(LatheJobInfo.NewBlank(LatheOpKind.Facing, false));
        job.Operations.Add(LatheJobInfo.NewBlank(LatheOpKind.Turning, false));
        Assert.Null(view.OpenText(LatheJobJson.ToJson(job)));
        await Task.Delay(300);

        // sem operação: o clique na linha escolhe a geometria e o painel mostra as medidas
        ((CamTreePair)window.Call("get_Rows")!).SelectedItem = null;
        await Task.Delay(100);
        ClickLine(window, "Outside/1");
        var chosen = window.Get<List<string>>("_chosen");
        await RealWindow.Until(() => chosen.Count == 1, "escolha no perfil");
        Assert.Equal("Outside/1", chosen[0]);
        await Task.Delay(100);
        Assert.Contains("Geometria", Texts(view));
        window.Escape();
        await RealWindow.Until(() => chosen.Count == 0, "Esc");

        // operação escolhida: o clique preenche o campo dela, sem mudar a escolha
        window.Call("GoToOp", 0);
        await Task.Delay(100);
        string front = window.Get<LatheGeometryList>("_geo").Items.First(i => i.IsFront).Key;
        Assert.Contains("Z da face pronta", view.Job.Operations[0].MissingFields);
        ClickLine(window, front);
        await RealWindow.Until(() => !view.Job.Operations[0].MissingFields.Contains("Z da face pronta"), "Z da face");
        Assert.Empty(chosen);

        window.Call("GoToOp", 1);
        await Task.Delay(100);
        ClickLine(window, "Outside/2");
        await RealWindow.Until(() => view.Job.Operations[1].Turning!.Region?.From is not null, "trecho");
        ClickLine(window, "Outside/3");
        await RealWindow.Until(() => view.Job.Operations[1].Turning!.Region!.To == 3, "trecho seguido");
        Assert.Equal(2, view.Job.Operations[1].Turning!.Region!.From);
        window.Close();
    });

    [Fact]
    public Task Inspecionar_mede_sem_atrapalhar_a_escolha() => RealWindow.Run(async () =>
    {
        var view = new LatheJobView();
        var window = new RealWindow(view);
        Assert.Null(view.OpenText(Part("T1.casillas-job")));
        await Task.Delay(300);
        ((CamTreePair)window.Call("get_Rows")!).SelectedItem = null;
        window.Call("SetInspect", true);
        await Task.Delay(100);
        Assert.Contains("Inspecionar ligado", Texts(view));

        var chosen = window.Get<List<string>>("_chosen");
        var measured = window.Get<List<LatheGeoPick>>("_measured");
        LatheGeometryList geo = window.Get<LatheGeometryList>("_geo");
        LatheGeoItem[] cylinders = [.. geo.Of(LatheGeoGroup.Outside).Where(i => i.Shape == LatheGeoShape.Cylinder)];
        ClickLine(window, cylinders[0].Key);
        await RealWindow.Until(() => measured.Count == 1 && chosen.Count == 1, "medida e escolha");

        // Shift: só a distância
        window.Call("OnGeometryClicked", geo.PickOf(cylinders[1]), Avalonia.Input.KeyModifiers.Shift);
        Assert.Equal([cylinders[0].Key], chosen);
        Assert.NotNull(window.Peek("_measuredGap"));

        window.Escape(); // o primeiro Esc apaga só as medidas
        await RealWindow.Until(() => measured.Count == 0, "Esc nas medidas");
        Assert.Single(chosen);
        window.Escape();
        await RealWindow.Until(() => chosen.Count == 0, "Esc na escolha");
        Assert.Contains("Inspecionar ligado", Texts(view));
        window.Close();
    });

    [Fact]
    public Task Operacao_nasce_da_geometria_escolhida() => RealWindow.Run(async () =>
    {
        var view = new LatheJobView();
        var window = new RealWindow(view);
        LatheJob job = LatheJobJson.FromJson(Part("T1.casillas-job")).Job!;
        job.Operations.Clear();
        Assert.Null(view.OpenText(LatheJobJson.ToJson(job)));
        await Task.Delay(300);
        ((CamTreePair)window.Call("get_Rows")!).SelectedItem = null;
        LatheGeoItem item = window.Get<LatheGeometryList>("_geo").Of(LatheGeoGroup.Outside).First(i => i.Shape == LatheGeoShape.Cylinder);
        ClickLine(window, item.Key);
        await RealWindow.Until(() => Texts(view).Contains("CRIAR OPERAÇÃO"), "painel");
        await Task.Delay(100);
        Button thread = view.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content is "Rosca externa");
        window.Click(window.Center(thread));
        await RealWindow.Until(() => view.Job.Operations.Count == 1, "rosca");
        LatheOperationSpec s = view.Job.Operations[0];
        Assert.Equal((LatheOpKind.Threading, item.Diameter, item.ZFront, item.ZBack), (s.Kind, s.Thread!.MajorDiameter, s.Thread.StartZ, s.Thread.EndZ));
        Assert.Contains("Passo", s.MissingFields);
        Assert.Contains(LatheJobInfo.ToolNumberField, s.MissingFields);
        window.Close();
    });
}
