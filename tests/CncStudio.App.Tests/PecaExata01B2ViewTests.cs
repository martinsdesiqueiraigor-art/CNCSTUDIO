using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Tests;

/// <summary>PECA-EXATA-01B2 na tela, com a peça F3: renomear no cartão do Assist, o mesmo nome na árvore do CAM, salvar e abrir de novo.</summary>
public class PecaExata01B2ViewTests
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

    [Fact]
    public Task O_nome_digitado_no_Assist_aparece_no_CAM_e_volta_depois_de_salvar_e_abrir() => RealWindow.Run(async () =>
    {
        string folder = Folder();
        ToolBank bank = ToolBankJson.Parse(File.ReadAllText(Path.Combine(folder, "F3.casillas-ferramentas"))).Bank!;
        var machine = new MachineProfile { Name = "CENTRO", ParkY = 0 };
        JobView New() => new() { MachineSource = () => machine, BanksSource = () => [bank], ActiveBankId = () => bank.Id, JobPath = Path.Combine(folder, "F3.casillas-job") };
        JobView job = New();
        var jobWindow = new RealWindow(job);
        await (Task)jobWindow.Call("ImportPartStep", Path.Combine(folder, "F3.step"))!;
        await RealWindow.Until(() => job.StepPlan is not null, "peça lida");

        var view = new AssistView
        {
            PlanStepDrawing = () => job.StepPlan, PlanDrawing = () => ([], null), PlanCabinet = () => PartBank.Cabinet([bank], bank, []), PlanBanks = () => [bank], PlanPartName = () => "F3",
            PlanJobOperations = () => job.PlanOperations, PlanRegionNames = () => job.NamedRegions, RenameRegion = job.RenameRegion, DropLostNames = job.DropLostNames,
        };
        var window = new RealWindow(view);
        view.Reload();
        await Task.Delay(300);
        window.Get<RadioButton>("_srcStep").IsChecked = true;
        window.Get<ComboBox>("_planMaterial").SelectedIndex = 3;
        window.Call("ShowStep", 1);
        await (Task)window.Call("SuggestPlan")!;
        await Task.Delay(300);
        PlanResult first = window.Get<PlanResult>("_plan");
        StackPanel suggested = window.Get<StackPanel>("_planSuggested");
        int card = first.Strategies.ToList().FindIndex(c => c.Name == "Bolsão 2");
        Control Card() => suggested.Children[card + 1];
        Assert.Contains($"{card + 1}. Bolsão 2 · 30 × 22, 10 mm de fundo", Texts(Card()), StringComparison.Ordinal);
        Assert.Contains("Por quê: os cantos R5 pedem fresa até Ø10", Texts(Card()), StringComparison.Ordinal);

        void Click(string text) => Card().GetVisualDescendants().OfType<Button>().First(b => (b.Content as string ?? (b.Content as TextBlock)?.Text) == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Renomear");
        TextBox box = Card().GetVisualDescendants().OfType<TextBox>().Single();
        box.Text = "Bolsão 1";
        Click("Gravar nome");
        Assert.Contains("Já há outra região com o nome \"Bolsão 1\"", Texts(Card()), StringComparison.Ordinal);
        box.Text = "Alojamento";
        Click("Gravar nome");
        await RealWindow.Until(() => window.Get<PlanResult?>("_plan") is { } p && !ReferenceEquals(p, first), "plano refeito");
        Assert.Contains(window.Get<PlanResult>("_plan").Operations, o => o.Label == "Alojamento");

        CamJob open = jobWindow.Get<CamJob>("_job");
        Assert.Equal("Alojamento", Assert.Single(open.RegionNames).Name);
        Assert.True(job.HasUnsavedChanges);
        string saved = CamJobJson.ToJson(open);
        window.Close();
        jobWindow.Close();

        JobView again = New();
        var second = new RealWindow(again);
        Assert.Null(again.OpenText(saved));
        await RealWindow.Until(() => again.StepPlan is not null, "peça lida de novo");
        ((TreeViewItem)second.Get<TreeView>("SetupTree").Items[0]!).IsExpanded = true;
        await Task.Delay(300);
        Assert.Contains("Alojamento", Texts(second.Get<TreeView>("SetupTree")), StringComparison.Ordinal);
        Assert.DoesNotContain("Bolsão 2", Texts(second.Get<TreeView>("SetupTree")), StringComparison.Ordinal);

        // a linha da região escolhe o fundo dela, fica marcada e o painel diz o nome
        var rows = second.Get<Dictionary<TreeViewItem, (CamGeoRow Row, IReadOnlyList<PartItem> Items)>>("_pickRows");
        int at = again.NamedRegions.Regions.ToList().FindIndex(r => r.Name == "Alojamento");
        second.Call("Choose", rows.First(r => Texts(r.Key).Contains("Alojamento", StringComparison.Ordinal)).Value.Items, false, true);
        await Task.Delay(300);
        Assert.Contains("Alojamento", Texts((Control)second.Get<TreeView>("SetupTree").SelectedItem!), StringComparison.Ordinal);
        Assert.Contains("Alojamento · 30 × 22, 10 mm de fundo", Texts(second.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);
        Assert.Null(again.RenameRegion(at, ""));
        await Task.Delay(200);
        Assert.Contains("Bolsão 2 · 30 × 22", Texts(second.Get<StackPanel>("OpPanel")), StringComparison.Ordinal);
        Assert.Empty(second.Get<CamJob>("_job").RegionNames);
        second.Close();
    });
}
