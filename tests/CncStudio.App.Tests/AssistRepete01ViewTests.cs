using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>ASSIST-REPETE-01 na tela, com a peça REPETE: tudo feito na fixação 1, a 2ª virada. O Assist não repete, deixa fazer de novo e vence quando a fixação 1 muda.</summary>
public class AssistRepete01ViewTests
{
    private static string Texts(Control root) => string.Join("\n", root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));

    [Fact]
    public Task Segunda_fixacao_nao_repete_e_deixa_fazer_de_novo() => RealWindow.Run(async () =>
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "tests", "pecas-teste", "REPETE", "REPETE.stl")))
        {
            root = Path.GetDirectoryName(root);
        }

        string folder = Path.Combine(root!, "tests", "pecas-teste", "REPETE");
        ToolBank bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(folder, "REPETE.casillas-ferramentas"))).Bank!;
        var machine = new MachineProfile { Name = "CENTRO", ParkY = 0 };
        var job = new JobView { MachineSource = () => machine, BanksSource = () => [bank], ActiveBankId = () => bank.Id, JobPath = Path.Combine(folder, "REPETE.casillas-job") };
        var jobWindow = new RealWindow(job);
        Assert.Null(job.OpenText(File.ReadAllText(job.JobPath)));
        async Task Open(int fixture)
        {
            jobWindow.Call("OpenFixture", fixture, null);
            await RealWindow.Until(() => job.StepPlan is not null && !(bool)jobWindow.Call("get_Calculating")!, $"fixação {fixture + 1} pronta");
        }

        await RealWindow.Until(() => job.StepPlan is not null, "peça lida");
        await Open(1);
        Assert.Equal(6, job.PlanOperations.Count); // as da fixação 1 também ocupam T e entram no banco da peça

        var view = new AssistView
        {
            PlanStepDrawing = () => job.StepPlan, PlanDrawing = () => ([], null), PlanCabinet = () => PartBank.Cabinet([bank], bank, []), PlanBanks = () => [bank], PlanPartName = () => "REPETE",
            PlanJobOperations = () => job.PlanOperations, PlanDoneKey = () => job.PlanDoneKey, ReadPlanDone = job.ReadPlanDone,
        };
        var window = new RealWindow(view);
        view.Reload();
        await Task.Delay(300);
        window.Get<RadioButton>("_srcStep").IsChecked = true;
        window.Get<ComboBox>("_planMaterial").SelectedIndex = 3;
        window.Call("ShowStep", 1);
        await (Task)window.Call("SuggestPlan")!;
        PlanResult first = window.Get<PlanResult>("_plan");
        // a fixação 1 não usina a janela de 20 × 20: desde a PECA-EXATA-01B1 o Assist a vê, e só ela falta
        Assert.Equal("Janela", Assert.Single(first.Operations).Label);
        Assert.Equal(4, first.AlreadyDone.Count); // os dois furos Ø10 têm fundura diferente: são duas regiões, dois cartões
        await Task.Delay(300);
        StackPanel suggested = window.Get<StackPanel>("_planSuggested");
        Assert.Contains("✓ já usinado na fixação 1", Texts(suggested), StringComparison.Ordinal);

        Button again = suggested.GetVisualDescendants().OfType<Button>().First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.StartsWith("Contorno, fresa", StringComparison.Ordinal) == true));
        again.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await RealWindow.Until(() => window.Get<PlanResult?>("_plan") is { } p && !ReferenceEquals(p, first), "plano refeito");
        Assert.Equal([JobOpKind.Pocket, JobOpKind.Contour], window.Get<PlanResult>("_plan").Operations.Select(o => o.Kind));

        await Open(0);
        CamJob open = jobWindow.Get<CamJob>("_job");
        open.Operations[0] = open.Operations[0] with { Tool = open.Operations[0].Tool with { Diameter = 9.8 } };
        jobWindow.Call("Refresh", null, false, true, null);
        await Open(1);
        window.Call("LoadPlan");
        Assert.Null(window.Peek("_plan"));
        Assert.Contains("o que já foi usinado", window.Get<TextBlock>("_planResult").Text, StringComparison.Ordinal);
        await (Task)window.Call("SuggestPlan")!;
        await Task.Delay(300);
        Assert.Contains("Confira a medida: a fixação 1, op. 1, passou a broca Ø9,8 aqui", Texts(suggested), StringComparison.Ordinal);
        Assert.Equal([JobOpKind.Pocket, JobOpKind.Drilling], window.Get<PlanResult>("_plan").Operations.Select(o => o.Kind).Order()); // a escolha antiga do contorno não volta
        window.Close();
        jobWindow.Close();
    });
}
