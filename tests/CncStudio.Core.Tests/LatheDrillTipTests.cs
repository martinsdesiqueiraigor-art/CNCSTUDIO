using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-GEOM-02: furo passante do torno pelo clique soma a ponta da broca no Z do fundo.</summary>
public class LatheDrillTipTests
{
    private static readonly LatheGeoItem Hole = new("furo", LatheGeoGroup.Bore, LatheGeoShape.Cylinder, "Ø24", 0, -26, 24, null, LatheContourKind.Bore, 1, []);

    private static LatheOperationSpec Drill(double? diameter = null, double? angle = null) => LatheJobInfo.NewBlank(LatheOpKind.Drilling, false) is var s
        && diameter is null ? s : s with { Tool = new LatheTool(3) { Type = BankToolType.Drill, Diameter = diameter, TipAngle = angle } };

    private static double Z(LatheOperationSpec? s) => s!.Drill!.BottomZ;

    [Fact]
    public void Passante_soma_a_ponta_e_o_cego_nao()
    {
        LatheOperationSpec b24 = Drill(24, 120);
        Assert.Equal(-32.928, Z(LatheFromGeometry.Fill(b24, Hole, -26).Spec), 3);
        Assert.Equal(-26, Z(LatheFromGeometry.Fill(b24, Hole, -40).Spec), 3); // a peça continua atrás do furo
        Assert.Equal(-26, Z(LatheFromGeometry.Fill(Drill(24), Hole, -26).Spec), 3); // sem ângulo no banco: nada suposto
    }

    [Fact]
    public void Escolher_ou_trocar_a_broca_depois_do_clique_acerta_o_Z_e_respeita_o_digitado()
    {
        LatheOperationSpec blank = LatheFromGeometry.Create(new(LatheOpKind.Drilling, false, "Furação"), [Hole], null, -26).Spec!;
        Assert.Equal(-26, Z(blank), 3);
        LatheOperationSpec b24 = LatheFromGeometry.WithDrillTip(blank, blank with { Tool = Drill(24, 120).Tool }, -26);
        Assert.Equal(-32.928, Z(b24), 3);
        LatheOperationSpec b20 = LatheFromGeometry.WithDrillTip(b24, b24 with { Tool = Drill(20, 118).Tool }, -26);
        Assert.Equal(-26 - (10 / Math.Tan(59 * Math.PI / 180)), Z(b20), 3);
        LatheOperationSpec typed = b20 with { Drill = b20.Drill! with { BottomZ = -30 } };
        Assert.Equal(-30, Z(LatheFromGeometry.WithDrillTip(typed, typed with { Tool = Drill(24, 120).Tool }, -26)), 3);
    }
}
