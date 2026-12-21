using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;

namespace CncStudio.Core.Tests;

/// <summary>DESK-FAIXA-01: lista de códigos da Ajuda igual ao "Explicar" do editor.</summary>
public class DeskFaixa01Tests
{
    [Theory]
    [InlineData(Dialect.Fanuc, MachineKind.Mill)]
    [InlineData(Dialect.Fanuc, MachineKind.Lathe)]
    [InlineData(Dialect.Siemens, MachineKind.Mill)]
    [InlineData(Dialect.Mcs, MachineKind.Lathe)]
    public void EachEntryHasTheSameTextAsTheEditorHelp(Dialect dialect, MachineKind machine)
    {
        var entries = GCodeHelp.Entries(dialect, machine);

        Assert.NotEmpty(entries);
        foreach (var (code, text) in entries)
        {
            Assert.Equal(GCodeHelp.DescribeWord(code[0], double.Parse(code[1..]), dialect, machine), text);
        }
    }

    [Fact]
    public void LatheFanucShowsTheLatheMeaningAndTwoDigitCodes()
    {
        var entries = GCodeHelp.Entries(Dialect.Fanuc, MachineKind.Lathe);

        Assert.StartsWith("G71 — Desbaste longitudinal", entries.Single(e => e.Code == "G71").Text);
        Assert.Contains(entries, e => e.Code == "G01");
        Assert.Contains(entries, e => e.Code == "M08");
        Assert.True(entries.ToList().FindIndex(e => e.Code[0] == 'M') > entries.ToList().FindLastIndex(e => e.Code[0] == 'G'));
    }

    [Fact]
    public void UnsupportedTextUsesTheProductName()
    {
        string g84 = GCodeHelp.Entries(Dialect.Fanuc).Single(e => e.Code == "G84").Text;

        Assert.Contains("Casillas Code", g84);
        Assert.DoesNotContain("CncStudio", g84);
    }
}
