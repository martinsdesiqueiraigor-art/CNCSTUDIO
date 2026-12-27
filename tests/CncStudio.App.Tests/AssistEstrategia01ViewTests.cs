using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>ASSIST-ESTRATEGIA-01: clicar na estratégia refaz o plano, e aplicar cria o banco da peça antes de mexer no Trabalho.</summary>
public class AssistEstrategia01ViewTests
{
    private static Contour Circle(double r) => new([Segment2.Arc(new Point2(r, 0), new Point2(r, 0), new Point2(0, 0), true)]);

    [Theory]
    [InlineData(null)]
    [InlineData("disco cheio")]
    public Task Escolhe_a_estrategia_e_aplica(string? saveError) => RealWindow.Run(async () =>
    {
        var general = new ToolBank("g", "Armário geral", ToolBankMachine.Mill)
        {
            Tools = [new(1) { Name = "Topo D16", Type = BankToolType.EndMill, Diameter = 16, Flutes = 3, CuttingLength = 45 }, new(2) { Name = "Broca D22", Type = BankToolType.Drill, Diameter = 22, CuttingLength = 80, TipAngle = 118 }],
        };
        var step = new StepPlanDrawing([Circle(50), Circle(12)], 26, new Dictionary<int, double> { [1] = 26 }, []);
        ToolBank? saved = null;
        IReadOnlyList<CamOperationSpec>? applied = null;
        var view = new AssistView
        {
            PlanStepDrawing = () => step, PlanDrawing = () => ([], null), PlanCabinet = () => PartBank.Cabinet([general], general, []), PlanBanks = () => [general], PlanPartName = () => "DISCO",
            SavePartBank = b => { saved = b; return saveError; }, ApplyStepPlan = (_, o) => applied = o,
        };
        var window = new RealWindow(view);
        view.Reload();
        await Task.Delay(300);
        window.Get<RadioButton>("_srcStep").IsChecked = true;
        window.Get<ComboBox>("_planMaterial").SelectedIndex = 0;
        window.Call("ShowStep", 1);
        await (Task)window.Call("SuggestPlan")!;
        PlanResult first = window.Get<PlanResult>("_plan");
        Assert.Equal(PlanOptionIds.DrillMill, first.Strategies[0].Chosen);
        await Task.Delay(300);

        Button only = window.Get<StackPanel>("_planSuggested").GetVisualDescendants().OfType<Button>().First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.StartsWith("Só fresa", StringComparison.Ordinal) == true));
        // com o PC ocupado a tela demora a se arrumar: só clica quando o botão parou no lugar
        (int X, int Y) place = (0, 0);
        await RealWindow.Until(() => only.Bounds.Width > 0 && place == (place = window.Center(only)), "botão no lugar");
        window.Click(place);
        await RealWindow.Until(() => window.Get<PlanResult?>("_plan") is { } p && !ReferenceEquals(p, first), "plano refeito");
        Assert.Equal(PlanOptionIds.Mill, window.Get<PlanResult>("_plan").Strategies[0].Chosen);

        await Task.Delay(300);
        window.Call("ShowStep", 2);
        await Task.Delay(300);
        StackPanel depths = window.Get<StackPanel>("_planDepthsPanel");
        foreach (TextBox box in depths.GetVisualDescendants().OfType<TextBox>().Where(b => string.IsNullOrEmpty(b.Text) && b.Watermark is not null))
        {
            box.Text = box.Watermark;
        }

        depths.Children.OfType<ComboBox>().Single().SelectedIndex = 0;
        await Task.Delay(300);
        Button apply = window.Get<Button>("_planApply");
        Assert.True(apply.IsEnabled);
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("DISCO", saved!.Name);
        Assert.Equal([1], saved.Tools.Select(t => t.Number));
        Assert.Equal(saveError is null, applied is not null); // sem banco gravado, nada muda no Trabalho
        window.Close();
    });
}
