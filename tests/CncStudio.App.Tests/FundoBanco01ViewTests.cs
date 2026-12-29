using CncStudio.App.Account;
using CncStudio.App.Modules;
using CncStudio.App.Settings;
using CncStudio.Core.Cam;

// A pasta da configuração (AppSettings.Folder) e a conta são únicas no processo: uma classe de cada vez
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CncStudio.App.Tests;

/// <summary>FUNDO-BANCO-01: o banco escolhido continua valendo depois de fechar e abrir o programa.</summary>
public class FundoBanco01ViewTests
{
    private static async Task InFolder(Func<string, Task> test)
    {
        string folder = Directory.CreateTempSubdirectory("casillas-banco-").FullName;
        string settings = AppSettings.Folder;
        AccountService account = AccountService.Current;
        try
        {
            AppSettings.Folder = folder;
            MainWindow.SkipAccountOnOpen = true;
            AccountService.Current = new AccountService(new AccountApi(new HttpClient()), new SessionVault(Path.Combine(folder, "conta")));
            foreach ((string id, string name) in new[] { ("flange", "BOLTED FLANGE"), ("f3-banco", "F3") })
            {
                Assert.Null(ToolBankStore.Save(AppSettings.ToolBankFolderPath, new ToolBank(id, name, ToolBankMachine.Mill) { Tools = [new BankTool(1) { Diameter = 8 }] }));
            }

            new AppSettings { ToolBanksMigrated = true, LatheToolsMigrated = true, ActiveMillBankId = "flange" }.Save();
            await test(folder);
        }
        finally
        {
            AppSettings.Folder = settings;
            AccountService.Current = account;
            MainWindow.SkipAccountOnOpen = false;
        }
    }

    private static RealWindow Open() => new(new MainWindow([]));

    private static void Choose(RealWindow window, string id) => window.Get<CamView>("Cam").MillJob.SetActiveBank!(id);

    private static void Close(RealWindow window)
    {
        window.Set("_closeConfirmed", true);
        window.Close();
    }

    [Fact]
    public Task Uma_janela_guarda_o_banco_escolhido() => RealWindow.Run(() => InFolder(async _ =>
    {
        RealWindow one = Open();
        await Task.Delay(300);
        Choose(one, "f3-banco");
        Close(one);
        Assert.Equal("f3-banco", AppSettings.Load().ActiveMillBankId);
    }));

    [Fact]
    public Task Outra_janela_aberta_antes_nao_desfaz_a_escolha() => RealWindow.Run(() => InFolder(async _ =>
    {
        RealWindow old = Open(), test = Open();
        await Task.Delay(300);
        Choose(test, "f3-banco");
        Close(test);
        Close(old);
        Assert.Equal("f3-banco", AppSettings.Load().ActiveMillBankId);
    }));

    [Fact]
    public Task Cada_janela_grava_o_que_ela_mudou() => InFolder(_ =>
    {
        AppSettings a = AppSettings.Load(), b = AppSettings.Load();
        a.WorkOffsets[0].X = 10;
        a.Setups.Add(new SetupEntry { Key = "a.nc", Json = "{}" });
        a.Save();
        b.WorkOffsets[1].X = 20;
        b.Setups.Add(new SetupEntry { Key = "b.nc", Json = "{}" });
        b.ActiveMillBankId = "f3-banco";
        b.Save();
        a.Clone().Save(); // a janela de Configurações da máquina troca o objeto por uma cópia
        a.Save();

        AppSettings now = AppSettings.Load();
        Assert.Equal((10, 20), (now.WorkOffsets[0].X, now.WorkOffsets[1].X));
        Assert.Equal(["a.nc", "b.nc"], now.Setups.Select(s => s.Key).Order());
        Assert.Equal("f3-banco", now.ActiveMillBankId);

        // apagar numa janela não volta pela outra
        now.Setups.RemoveAll(s => s.Key == "a.nc");
        now.Save();
        b.Save();
        Assert.Equal(["b.nc"], AppSettings.Load().Setups.Select(s => s.Key));
        return Task.CompletedTask;
    });
}
