using CncStudio.App.Modules;
using CncStudio.Core.Cam;
using Avalonia.Controls;

namespace CncStudio.App.Tests;

/// <summary>CAM-RESTO3D-02: o que é clicado e digitado enquanto o CAM recalcula não se perde.</summary>
public class CamTyping02Tests
{
    private const string First = "Rotação", Next = "Avanço no plano";

    private static string Part(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "pecas", file));

    private static async Task<RealWindow> Mill()
    {
        ToolBank bank = ToolBankJson.Parse(Part("F1.casillas-ferramentas")).Bank!;
        var view = new JobView { BanksSource = () => [bank], ActiveBankId = () => bank.Id, StockSteps = true };
        var window = new RealWindow(view);
        window.Set("_opTab", "corte");
        Assert.Null(view.OpenText(Part("F1.casillas-job")));
        window.Call("Refresh", 0, false, true, null);
        await RealWindow.Until(() => !window.Get<bool>("_stockBusy"), "bruto por operação");
        await Task.Delay(500);
        return window;
    }

    [Fact]
    public Task Fresa_clique_no_campo_seguinte_durante_o_recalculo_do_Enter() => RealWindow.Run(async () =>
    {
        RealWindow window = await Mill();
        int speed = window.Box(First).Text!.Length;
        string before = window.Box(Next).Text!;
        (int, int) first = window.Center(window.Box(First)), next = window.Center(window.Box(Next));

        // tudo na fila de uma vez: o clique no segundo campo é lido logo depois do recálculo que o Enter faz
        window.Click(first);
        window.Type("1");
        window.Enter();
        window.Click(next);
        window.Type("7");
        await Task.Delay(1000);
        await RealWindow.Until(() => !window.Get<bool>("_stockBusy"), "recálculo");

        Console.WriteLine($"rpm {window.Get<CamJob>("_job").Operations[0].Tool.SpindleRpm} era {speed} dígitos; {Next} '{before}' -> '{window.Box(Next).Text}'");
        Assert.Equal(speed + 1, window.Get<CamJob>("_job").Operations[0].Tool.SpindleRpm.ToString("0").Length);
        Assert.Equal(before.Length + 1, window.Box(Next).Text!.Length);
        Assert.Contains("7", window.Box(Next).Text);
        window.Close();
    });

    [Fact]
    public Task Torno_clique_num_campo_enquanto_o_painel_e_refeito() => RealWindow.Run(async () =>
    {
        ToolBank bank = ToolBankJson.Parse(Part("T1.casillas-ferramentas")).Bank!;
        var view = new LatheJobView { BanksSource = () => [bank], ActiveBankId = () => bank.Id };
        var window = new RealWindow(view);
        Assert.Null(view.OpenText(Part("T1.casillas-job")));
        window.Call("SetTab", 1);
        window.Call("Refresh", 0, false, true, null);
        await Task.Delay(1000);
        LatheJob job = window.Get<LatheJob>("_job");
        LatheOperationSpec first = job.Operations[0];
        int lost = 0;
        for (int n = 0; n < 40; n++) // sem o quadro novo, o clique se perde em parte das vezes
        {
            TextBox old = window.Box(LatheJobInfo.ToolNumberField);
            int before = old.Text!.Length;
            window.Click(window.Center(old));
            window.Type("7");
            window.Call("Refresh", 0, false, true, null); // o que uma escolha de lista ou uma operação nova faz
            await Task.Delay(120);
            TextBox box = window.Box(LatheJobInfo.ToolNumberField);
            Assert.NotSame(old, box);
            lost += box.Text!.Length == before + 1 ? 0 : 1;
            window.Call("Refresh", 0, false, true, null);
            job.Operations[0] = first; // volta ao valor de antes
            window.Call("Refresh", 0, false, true, null);
            await Task.Delay(120);
        }

        Assert.Equal(0, lost);
        window.Close();
    });

    [Fact]
    public Task Validar_o_calculo_termina_no_meio_da_digitacao() => RealWindow.Run(async () =>
    {
        RealWindow window = await Mill();
        window.Call("OpenValidar");
        await RealWindow.Until(() => window.Get<object?>("_checksRunning") is null, "conferências");
        await Task.Delay(500);
        window.Click(window.Center(MinBox(window)));
        window.Type("0,");
        await Task.Delay(300);
        window.Call("ShowStockStates"); // o bruto por operação terminou
        await Task.Delay(300);
        window.Type("5");
        window.Enter();
        await Task.Delay(500);

        Assert.Equal(0.5, window.Get<CamJob>("_job").LeftoverMin);
        window.Close();
    });

    private static TextBox MinBox(RealWindow window) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window.Get<StackPanel>("OpPanel")).OfType<TextBox>().Single(b => b.Watermark == "digite");
}
