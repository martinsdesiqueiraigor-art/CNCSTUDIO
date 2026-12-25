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
}
