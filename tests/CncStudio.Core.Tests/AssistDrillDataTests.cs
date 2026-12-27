using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-FRESA-02: velocidade e avanço da broca por material; o cadastro da broca no banco vale mais.</summary>
public class AssistDrillDataTests
{
    private static readonly MaterialEntry Steel = AssistLibrary.Defaults().Materials[0] with { DrillSpeed = 20, DrillFeed = 0.13 };

    private static CamOperationSpec Hole(double? rpm, double? feed, out PlanResult plan)
    {
        BankTool drill = new(1) { Name = "Broca D8", Type = BankToolType.Drill, Diameter = 8, CuttingLength = 80, TipAngle = 118, Rpm = rpm, FeedXY = feed, FeedZ = feed };
        plan = AssistPlanner.Plan(new PlanInput([Contour.Rectangle(0, 0, 100, 60), Contour.Circle(new Point2(15, 15), 4)], 10, Steel, [drill]));
        return plan.Operations.Single(o => o.Kind == JobOpKind.Drilling);
    }

    [Fact]
    public void Broca_sem_cadastro_usa_o_material_e_a_cadastrada_nao_muda()
    {
        CamTool byMaterial = Hole(null, null, out PlanResult plan).Tool;
        Assert.Equal((796.0, 103.0, 103.0), (byMaterial.SpindleRpm, byMaterial.FeedXY, byMaterial.FeedZ)); // 20 m/min em Ø8; 0,13 mm/volta
        Assert.Contains(plan.Notes, n => n.Contains("usa a broca do material Aço 1020 (20 m/min e 0,13 mm por volta)"));

        CamTool registered = Hole(1500, 120, out _).Tool;
        Assert.Equal((1500.0, 120.0), (registered.SpindleRpm, registered.FeedXY));
        CamTool half = Hole(1000, null, out _).Tool;
        Assert.Equal((1000.0, 130.0), (half.SpindleRpm, half.FeedXY));
    }

    [Fact]
    public void Dado_de_broca_vai_e_volta_no_arquivo_e_precisa_ser_positivo()
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        Assert.DoesNotContain("drill", AssistLibraryJson.ToJson(lib));
        lib.Materials[0] = Steel;
        AssistLibrary back = AssistLibraryJson.FromJson(AssistLibraryJson.ToJson(lib)).Library!;
        Assert.Equal(Steel, back.Materials[0]);
        Assert.Null(back.Materials[1].DrillSpeed);
        lib.Materials[0] = Steel with { DrillFeed = 0 };
        Assert.Contains(lib.Validate(), e => e.Contains("broca"));
    }
}
