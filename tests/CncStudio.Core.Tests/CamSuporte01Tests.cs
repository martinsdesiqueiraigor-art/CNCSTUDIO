using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-SUPORTE-01 S1: o balanço no banco da fresa.</summary>
public class CamSuporte01BankTests
{
    private static ToolBank Bank(BankTool t) => new("armario", "Armário", ToolBankMachine.Mill) { Tools = [t] };

    [Fact]
    public void Balanco_vai_ao_arquivo_e_volta()
    {
        string json = ToolBankJson.ToJson(Bank(new BankTool(1) { StickOut = 32.5 }));
        Assert.Contains("\"stickOut\": 32.5", json);
        Assert.Equal(32.5, ToolBankJson.Parse(json).Bank!.Tools[0].StickOut);
    }

    [Fact]
    public void Sem_balanco_o_arquivo_fica_como_antes()
    {
        string json = ToolBankJson.ToJson(Bank(new BankTool(1) { Diameter = 6 }));
        Assert.DoesNotContain("stickOut", json);
        Assert.Null(ToolBankJson.Parse(json).Bank!.Tools[0].StickOut);
    }

    [Fact]
    public void Balanco_precisa_ser_maior_que_zero() =>
        Assert.Contains("maiores que zero", Bank(new BankTool(1) { StickOut = 0 }).Validate());
}
