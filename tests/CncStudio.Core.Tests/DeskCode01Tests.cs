using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>DESK-CODE-01: o Setup é a única tela de ferramentas; o que a tela antiga gravava continua sendo lido.</summary>
public class DeskCode01Tests
{
    // setup gravado pela versão anterior (PROGRAMAT1.nc): brocas T5 Ø6 e T6 Ø12 e um desbaste externo
    private const string OldSetup = """
        {"SchemaVersion":2,"ProjectKey":"p.nc","Fixtures":[],"Tools":[
        {"Kind":"torno-externa","Number":1,"Diameter":10,"CornerRadius":0.8,"IsoCode":"DCMT11T308","HolderCode":"SDJCR2525M11"},
        {"Kind":"broca","Number":5,"Diameter":6,"TipAngle":90},
        {"Kind":"broca","Number":6,"Diameter":12,"TipAngle":118}]}
        """;

    [Fact]
    public void OldSetupKeepsDrillDiameters()
    {
        MachiningSetup setup = SetupJson.LoadOrDefault(OldSetup, "p.nc").Setup;

        Assert.Equal(ToolKind.Drill, setup.ToolOf(5)!.Kind);
        Assert.Equal(6, SetupBinding.ProfileOf(setup, 5, 10).Diameter);
        Assert.Equal(12, SetupBinding.ProfileOf(setup, 6, 10).Diameter);
    }

    [Fact]
    public void LatheToolsSurviveTheSetupRoundTrip()
    {
        MachiningSetup setup = SetupJson.LoadOrDefault(OldSetup, "p.nc").Setup;
        setup.Tools.Add(new SetupTool { Number = 2, Kind = ToolKind.PartExternal, InsertWidth = 3 });
        setup.Tools.Add(new SetupTool { Number = 4, Kind = ToolKind.ThreadExternal, HolderCode = "SER2525M16" });
        setup.Tools.Add(new SetupTool { Number = 9, Kind = ToolKind.Tap, Diameter = 8 });

        MachiningSetup back = SetupJson.LoadOrDefault(SetupJson.Serialize(setup), "p.nc").Setup;

        Assert.Equal(
            setup.Tools.Select(t => (t.Number, t.Kind, t.Diameter, t.CornerRadius, t.InsertWidth, t.IsoCode, t.HolderCode)),
            back.Tools.Select(t => (t.Number, t.Kind, t.Diameter, t.CornerRadius, t.InsertWidth, t.IsoCode, t.HolderCode)));
    }
}
