using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>WEB-SETUP-TORNO-01: o setup da web grava o comprimento preso na placa (GripLength, já existente desde o DESK-01).</summary>
public class WebSetupTorno01Tests
{
    [Fact]
    public void ComprimentoPresoVindoDaWebEntraNoSetupEVoltaIgual()
    {
        // Mesmo formato que a tela de setup da web devolve (nomes do modelo)
        const string json = """
            {"SchemaVersion":1,"ProjectKey":"t1","Stock":{"Kind":1,"Diameter":50,"Height":90,"Z":-90},
             "Fixtures":[{"Kind":2,"Width":150,"Depth":150,"Height":30,"JawOpening":60,"JawThickness":12,"GripLength":25}],"Tools":[]}
            """;
        MachiningSetup setup = SetupJson.Parse(json).Setup!;
        SetupFixture chuck = Assert.Single(setup.Fixtures);
        Assert.Equal(SetupFixtureKind.ThreeJawChuck, chuck.Kind);
        Assert.Equal(25, chuck.GripLength);

        MachiningSetup again = SetupJson.Parse(SetupJson.Serialize(setup)).Setup!;
        Assert.Equal(25, again.Fixtures[0].GripLength);
    }

    [Fact]
    public void SemComprimentoPresoOCampoNaoEGravado()
    {
        var setup = new MachiningSetup { Fixtures = [new SetupFixture { Kind = SetupFixtureKind.ThreeJawChuck }] };
        string json = SetupJson.Serialize(setup);
        Assert.DoesNotContain("GripLength", json);
        Assert.Null(SetupJson.Parse(json).Setup!.Fixtures[0].GripLength);
    }
}
