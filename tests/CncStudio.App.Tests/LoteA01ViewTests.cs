using System.Net;
using Avalonia.Controls;
using CncStudio.App.Account;
using CncStudio.App.Modules;
using CncStudio.App.Settings;
using CncStudio.Core.Account;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>Lote A: material trocado no Assist (N1), colisão que não aparecia ao abrir direto pelo arquivo (N2) e config.json estragado (D2).</summary>
public class LoteA01ViewTests
{
    private static Contour Circle(double r) => new([Segment2.Arc(new Point2(r, 0), new Point2(r, 0), new Point2(0, 0), true)]);

    /// <summary>Biblioteca do usuário: a de fábrica com o primeiro material duplicado, o que empurra os outros uma posição.</summary>
    private static AssistLibrary Shifted()
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        lib.Materials.Insert(1, lib.Materials[0] with { Name = lib.Materials[0].Name + " cópia" });
        return lib;
    }

    [Fact]
    public Task N1_o_material_escolhido_e_o_calculado() => RealWindow.Run(async () =>
    {
        AssistLibrary lib = Shifted();
        var step = new StepPlanDrawing([Circle(50)], 26, new Dictionary<int, double>(), []);
        var view = new AssistView { LibrarySource = () => AssistLibraryJson.ToJson(lib), PlanStepDrawing = () => step, PlanDrawing = () => ([Circle(50)], 26) };
        var window = new RealWindow(view);
        view.Reload(); // abrir o Assist, sem passar por Bibliotecas
        await Task.Delay(200);

        ComboBox list = window.Get<ComboBox>("_planMaterial");
        Assert.Equal(lib.Materials.Select(m => m.Name), list.Items.OfType<string>());
        window.Get<TextBox>("_planThickness").Text = "26";
        for (int i = 0; i < lib.Materials.Count; i++)
        {
            list.SelectedIndex = i;
            Assert.Equal((string)list.SelectedItem!, Used(window));
        }

        // a biblioteca muda de ordem com um material escolhido: vale o nome, não a posição
        string chosen = lib.Materials[^1].Name;
        lib.Materials.RemoveAt(0);
        view.Reload();
        Assert.Equal(chosen, list.SelectedItem);
        Assert.Equal(chosen, Used(window));

        // o material escolhido saiu da biblioteca: fica sem escolha, nunca com o vizinho
        lib.Materials.RemoveAt(lib.Materials.Count - 1);
        view.Reload();
        Assert.Equal(-1, list.SelectedIndex);
        window.Close();
    });

    private static string? Used(RealWindow window)
    {
        object result = window.Call("BuildPlanInput")!;
        var input = (PlanInput?)result.GetType().GetField("Item1")!.GetValue(result);
        Assert.NotNull(input);
        return input.Material?.Name;
    }

    [Fact]
    public Task N2_aberto_pelo_arquivo_antes_da_licenca_acusa_a_colisao() => RealWindow.Run(async () =>
    {
        string folder = Directory.CreateTempSubdirectory("casillas-lote-a-").FullName;
        AccountService account = AccountService.Current;
        string settings = AppSettings.Folder;
        try
        {
            AppSettings.Folder = Path.Combine(folder, "dados");
            MainWindow.SkipAccountOnOpen = true;
            var vault = new SessionVault(Path.Combine(folder, "conta"));
            vault.SaveSession(new AccountSession("a", "r", DateTimeOffset.UtcNow.AddHours(2), "teste@exemplo.com"));
            AccountService.Current = new AccountService(new AccountApi(new HttpClient(new Licensed())), vault);

            // F1 com a T7 baixa demais: gira a mesa com a ferramenta dentro da peça
            string text = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "pecas", "F1-unico.nc"));
            int t7 = text.IndexOf("T7 M6", StringComparison.Ordinal);
            Assert.True(t7 > 0);
            int z = text.IndexOf("Z60.", t7, StringComparison.Ordinal);
            string file = Path.Combine(folder, "F1-T7-Z20.nc");
            await File.WriteAllTextAsync(file, text[..z] + "Z20." + text[(z + 4)..]);

            var main = new MainWindow([file]);
            var window = new RealWindow(main);
            await RealWindow.Until(() => main.CurrentAnalysis is not null, "análise do programa");
            await Task.Delay(300);
            ToggleButtonText(window, "Erros (0)");
            Assert.True(window.Get<bool>("_pathLocked")); // a tela diz "não conferido"

            Assert.True((await AccountService.Current.CheckAsync()).FullAccess); // a licença chega depois
            await RealWindow.Until(() => window.Peek("_pathReport") is not null, "conferência do percurso");
            ToggleButtonText(window, "Erros (1)");

            // conferir a licença de novo (a cada 6 h) não refaz a conferência
            object report = window.Peek("_pathReport")!;
            await AccountService.Current.CheckAsync();
            await Task.Delay(300);
            Assert.Same(report, window.Peek("_pathReport"));
            window.Set("_closeConfirmed", true);
            window.Close();
        }
        finally
        {
            AppSettings.Folder = settings;
            AccountService.Current = account;
            MainWindow.SkipAccountOnOpen = false;
        }
    });

    [Fact]
    public Task D2_config_estragado_avisa_ao_abrir_e_nao_perde_nada() => RealWindow.Run(async () =>
    {
        string folder = Directory.CreateTempSubdirectory("casillas-lote-a-").FullName;
        AccountService account = AccountService.Current;
        string settings = AppSettings.Folder;
        try
        {
            AppSettings.Folder = folder;
            MainWindow.SkipAccountOnOpen = true;
            AccountService.Current = new AccountService(new AccountApi(new HttpClient(new Licensed())), new SessionVault(Path.Combine(folder, "conta")));
            AppSettings good = AppSettings.Load();
            Assert.Null(good.LoadProblem);
            good.AssistLibraryJson = "minha biblioteca";
            good.Save();
            Assert.Null(AppSettings.Load().LoadProblem); // abertura boa: guarda a cópia
            string text = await File.ReadAllTextAsync(AppSettings.FilePath);
            await File.WriteAllTextAsync(AppSettings.FilePath, text[..(text.Length / 2)]);

            var main = new MainWindow([]);
            var window = new RealWindow(main);
            await RealWindow.Until(() => main.OwnedWindows.Count == 1, "aviso da configuração");
            Window notice = main.OwnedWindows[0];
            string message = notice.FindControl<TextBlock>("MessageText")!.Text!;
            Assert.Contains("cópia da última vez", message, StringComparison.Ordinal);
            string kept = Assert.Single(Directory.GetFiles(folder, "config-ilegivel-*.json"));
            Assert.Contains(kept, message, StringComparison.Ordinal);
            Assert.Equal(text[..(text.Length / 2)], await File.ReadAllTextAsync(kept));
            if (Environment.GetEnvironmentVariable("CASILLAS_FOTO") is { Length: > 0 } photo)
            {
                Photo(notice, photo);
            }

            notice.Close();
            window.Set("_closeConfirmed", true);
            window.Close(); // fechar grava: a biblioteca tem de continuar lá
            AppSettings after = AppSettings.Load();
            Assert.Null(after.LoadProblem);
            Assert.Equal("minha biblioteca", after.AssistLibraryJson);
        }
        finally
        {
            AppSettings.Folder = settings;
            AccountService.Current = account;
            MainWindow.SkipAccountOnOpen = false;
        }
    });

    private static void Photo(Window window, string file)
    {
        window.UpdateLayout();
        using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize((int)(window.Bounds.Width * 2), (int)(window.Bounds.Height * 2)), new Avalonia.Vector(192, 192));
        image.Render(window);
        image.Save(file);
    }

    private static void ToggleButtonText(RealWindow window, string expected) =>
        Assert.Contains(expected, window.Get<Avalonia.Controls.Primitives.ToggleButton>("ShowErrorsToggle").Content as string, StringComparison.Ordinal);

    /// <summary>Servidor de mentira: responde sempre "licença completa", sem rede.</summary>
    private sealed class Licensed : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) });
    }

    private const string Json = "{\"modules\":{\"code\":{\"state\":\"VALID\",\"has_access\":true}},\"devices\":{\"limit\":2,\"used\":1}}";
}
