using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>BANCO-T-01: o armário de exemplo de <c>samples/</c> abre e vem todo "a conferir".</summary>
public class ArmarioExemploTests
{
    [Fact]
    public void Armario_de_exemplo_abre_com_as_ferramentas_a_conferir()
    {
        string path = Path.GetFullPath(Path.Combine(F1Part.Folder, "..", "..", "..", "samples", "ferramentas-fresa", "armario-exemplo.casillas-ferramentas"));
        ToolBankReadResult read = ToolBankJson.Parse(File.ReadAllText(path));
        Assert.True(read.Bank is not null, read.Error);
        ToolBank bank = read.Bank!;
        Assert.Null(bank.Validate());
        Assert.Equal(Enumerable.Range(1, 12), bank.Tools.Select(t => t.Number));
        Assert.All(bank.Tools, t => Assert.True(t.ToCheck));
        Assert.All(bank.Tools.Skip(7), t => Assert.Equal((null, null, null), ((double?, double?, double?))(t.Rpm, t.FeedXY, t.FeedZ)));
    }
}
