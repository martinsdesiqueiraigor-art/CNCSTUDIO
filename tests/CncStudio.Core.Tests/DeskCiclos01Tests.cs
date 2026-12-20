using CncStudio.Core.Editing;
using CncStudio.Core.Tests.PecasTeste;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>DESK-CICLOS-01: gaveta de ciclos do desktop (só as linhas do ciclo, sem cabeçalho nem aproximação).</summary>
public class DeskCiclos01Tests
{
    private static Dictionary<string, string> V(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    [Fact]
    public void G71SoCicloSemAproximacaoNemCabecalho()
    {
        CycleBuild b = LatheCycleTemplates.Build("G71", V(("depth", "1.5"), ("retract", "0.5"), ("ns", "10"), ("nf", "20"),
            ("finishX", "0.4"), ("finishZ", "0.1"), ("feed", "0.25")), writeProfile: false, cycleOnly: true);
        Assert.True(b.Ok, string.Join(" | ", b.Problems));
        Assert.Equal(["G71 U1.5 R0.5", "G71 P10 Q20 U0.4 W0.1 F0.25"], b.Lines);
    }

    [Fact]
    public void G75SoCicloComoNoPrintDoIgor()
    {
        CycleBuild b = LatheCycleTemplates.Build("G75", V(("peckRetract", "0.5"), ("x", "36"), ("z", "-58"), ("peck", "1500"), ("shift", "2000"), ("feed", "0.05")),
            cycleOnly: true);
        Assert.True(b.Ok, string.Join(" | ", b.Problems));
        Assert.Equal(2, b.Lines.Count);
        Assert.StartsWith("G75 R0.5", b.Lines[0]);
        Assert.Contains("P1500", b.Lines[1]);
        Assert.Contains("Q2000", b.Lines[1]);
    }

    [Fact]
    public void SoCicloNaoPedeCamposDoCabecalho()
    {
        // Sem appX/appZ (obrigatórios no assistente completo do web) não há problema no modo só ciclo
        CycleBuild completo = LatheCycleTemplates.Build("G70", V(("ns", "100"), ("nf", "112")));
        CycleBuild soCiclo = LatheCycleTemplates.Build("G70", V(("ns", "100"), ("nf", "112")), cycleOnly: true);
        Assert.False(completo.Ok);
        Assert.True(soCiclo.Ok, string.Join(" | ", soCiclo.Problems));
        Assert.Equal(["G70 P100 Q112"], soCiclo.Lines);
    }

    [Fact]
    public void LeitorDaAsLinhasSoDoCicloNoT1()
    {
        string[] lines = T1Part.Read("T1.nc").Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int g71 = Array.FindIndex(lines, l => l.StartsWith("G71 U2.", StringComparison.Ordinal));
        CycleRead? r = LatheCycleReader.Read(lines, g71 + 1);
        Assert.NotNull(r);
        Assert.Equal(g71, r.CycleFirstLine);
        Assert.Equal(g71 + 1, r.CycleLastLine);
        Assert.True(r.FirstLine < g71); // o assistente completo também pega a aproximação G00
        CycleBuild b = LatheCycleTemplates.Build("G71", r.Values, writeProfile: false, cycleOnly: true);
        Assert.Equal([lines[g71].Trim(), lines[g71 + 1].Trim()], b.Lines);
    }
}
