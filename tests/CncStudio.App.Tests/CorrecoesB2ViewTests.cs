using CncStudio.App.Modules;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace CncStudio.App.Tests;

/// <summary>Dois defeitos achados no teste do lote B2 no .exe: perfil ativo no início do CAM e envio ao Code com outra página por cima.</summary>
public class CorrecoesB2ViewTests
{
    private const string Program = "%\nO1000 (TESTE)\nG21 G90\nG0 X0 Y0\nM30\n%\n";

    private static async Task WithMain(Func<MainWindow, RealWindow, Task> test)
    {
        string folder = Directory.CreateTempSubdirectory("casillas-correcoes-b2-").FullName;
        string settings = AppSettings.Folder;
        try
        {
            AppSettings.Folder = folder;
            MainWindow.SkipAccountOnOpen = true;
            AppSettings saved = AppSettings.Load();
            saved.MachineProfiles.Add(new MachineProfile { Name = "FRESA DE TESTE" });
            saved.ActiveMachineProfile = "FRESA DE TESTE";
            saved.Save();
            var main = new MainWindow([]);
            var window = new RealWindow(main);
            await Task.Delay(500);
            await test(main, window);
            window.Set("_closeConfirmed", true);
            window.Close();
        }
        finally
        {
            AppSettings.Folder = settings;
            MainWindow.SkipAccountOnOpen = false;
        }
    }

    private static CamView Cam(MainWindow main) => main.GetVisualDescendants().OfType<CamView>().Single();

    [Fact]
    public Task Inicio_do_CAM_mostra_o_perfil_ativo_ao_abrir() => RealWindow.Run(() => WithMain((main, _) =>
    {
        var home = Cam(main).FindControl<CamHomeView>("HomePanel")!;
        var text = (TextBlock)typeof(CamHomeView).GetField("_machine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(home)!;
        Assert.Equal("Ativa: FRESA DE TESTE", text.Text);
        return Task.CompletedTask;
    }));

    [Theory]
    [InlineData("FilePage")]
    [InlineData("ConfigHost")]
    [InlineData("HelpHost")]
    public Task Enviar_ao_Code_mostra_o_programa_com_outra_pagina_aberta(string page) => RealWindow.Run(() => WithMain((main, window) =>
    {
        Control over = main.FindControl<Control>(page)!;
        if (page == "ConfigHost")
        {
            window.Call("ShowConfigPage", true, "maquina");
        }
        else if (page == "HelpHost")
        {
            window.Call("ShowHelpPage", true, "", "", "");
        }

        Assert.True(over.IsVisible); // o Code abre em "Arquivo"
        Cam(main).OpenInEditor!(Program, "TESTE.nc");
        Assert.False(over.IsVisible);
        Assert.True(main.FindControl<Control>("ViewPane")!.IsVisible); // a simulação aparece
        return Task.CompletedTask;
    }));
}
