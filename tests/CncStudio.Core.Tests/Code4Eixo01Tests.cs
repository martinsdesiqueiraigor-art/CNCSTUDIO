using System.Text.Json.Nodes;
using CncStudio.Core;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Tests;

/// <summary>CODE-4EIXO-01: o centro do 4º eixo vai no programa, e o Code reabre o arquivo salvo com o giro da mesa.</summary>
public class Code4Eixo01Tests
{
    // Trecho do programa do Igor (CAM web, 18/12): mesmo bolsão nas faces B90 e B180, sem a linha do 4º eixo
    private const string SemLinha = "%\nO1001 (CASILLAS CAM)\n(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)\nG21 G17 G40 G49 G80 G90 G94\nG54\n"
        + "T1 M6\nS3000 M3\nG0 X-10. Y0.\nG43 H1 Z75.\nB90.\nZ27.\nG1 Z25. F200.\nG1 X10.\nG0 Z75.\nB180.\nZ27.\nG1 Z25. F200.\nG1 X10.\nG0 Z75.\nG0 B0.\nM30\n%\n";

    private static JsonObject Defaults()
    {
        var o = new JsonObject();
        foreach (JsonNode? f in JsonNode.Parse(CamQuickJson.Catalog())!.AsArray())
        {
            o[(string)f!["id"]!] = f["def"]!.DeepClone();
        }

        return o;
    }

    private static string Program(JsonObject v)
    {
        JsonObject r = JsonNode.Parse(CamQuickJson.Generate(v.ToJsonString()))!.AsObject();
        Assert.True((bool)r["ok"]!, r.ToJsonString());
        return (string)r["program"]!;
    }

    [Theory]
    [InlineData("A", 12, -30, false, "4O EIXO A NA MESA CENTRO Y12 Z-30")]
    [InlineData("B", -5.5, 0, true, "4O EIXO B NA MESA CENTRO X-5.5 Z0 INVERTIDO")]
    public void LinhaEscritaEhLidaDeVolta(string letter, double h, double z, bool reversed, string expected)
    {
        string note = RotaryProgramHeader.Note(letter, h, z, reversed);
        Assert.Equal(expected, note);
        foreach (bool fanuc in new[] { true, false })
        {
            RotaryPartFrame? f = RotaryProgramHeader.Read(RotaryProgramHeader.Insert(SemLinha, note, fanuc));
            Assert.NotNull(f);
            Assert.Equal(letter == "A", f!.HasA);
            Assert.Equal(letter == "B", f.HasB);
            Assert.Equal(h, letter == "A" ? f.AY : f.BX);
            Assert.Equal(z, letter == "A" ? f.AZ : f.BZ);
            Assert.Equal(reversed, letter == "A" ? f.AReversed : f.BReversed);
        }
    }

    [Fact]
    public void LinhaEntraLogoDepoisDaMarcaDoCam()
    {
        string[] lines = RotaryProgramHeader.Insert(SemLinha, "4O EIXO B NA MESA CENTRO X0 Z0", fanuc: true).Split('\n');
        Assert.Contains(CamHandoffProgram.Signature, lines[2], StringComparison.Ordinal);
        Assert.Equal("(4O EIXO B NA MESA CENTRO X0 Z0)", lines[3]);
    }

    [Fact]
    public void SemLinhaOuComLetraTrocadaNaoLeNada()
    {
        Assert.Null(RotaryProgramHeader.Read(SemLinha));
        Assert.Null(RotaryProgramHeader.Read("(4O EIXO B NA MESA CENTRO Y0 Z0)\nG0 X0"));
        Assert.Null(RotaryProgramHeader.Read("G0 X0 (comentario 4O EIXO)"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CamWebEscreveOCentroDoEixoIgualAoFormulario(int dialect)
    {
        JsonObject v = Defaults();
        v["dialect"] = dialect;
        v["ROT"] = true;
        v["AXIS"] = 1;
        v["PIVH"] = 7;
        v["PIVZ"] = -25;
        v["REV"] = true;
        string program = Program(v);
        Assert.Contains("4O EIXO B NA MESA CENTRO X7 Z-25 INVERTIDO", program, StringComparison.Ordinal);
        Assert.Equal(CamQuickJson.PartFrameOf(v.ToJsonString())! with { HasA = false }, RotaryProgramHeader.Read(program));
    }

    [Fact]
    public void TextoNoCilindroTambemLevaALinha()
    {
        JsonObject v = Defaults();
        v["op"] = 4;
        v["PIVZ"] = -20;
        v["TDIA"] = 40;
        Assert.Equal(CamQuickJson.PartFrameOf(v.ToJsonString())! with { HasB = false }, RotaryProgramHeader.Read(Program(v)));
    }

    [Fact]
    public void ProgramaSemFaceGiradaNaoGanhaLinha()
    {
        Assert.DoesNotContain("4O EIXO", Program(Defaults()), StringComparison.Ordinal);
    }

    [Fact]
    public void ProgramaAntigoComBGiradoSupoeCentroNoZero()
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(SemLinha, Dialect.Fanuc);
        RotaryPartFrame? guess = RotaryProgramHeader.Supposed(a.ToolPath);
        Assert.NotNull(guess);
        Assert.False(guess!.HasA);
        Assert.True(guess.HasB);
        Assert.Equal(0, guess.BX);
        Assert.Equal(0, guess.BZ);

        // Com o giro desfeito, o corte da face B90 sai do topo da peça (antes as duas faces caíam em cima)
        ProgramAnalysis framed = ProgramAnalyzer.Analyze(SemLinha, Dialect.Fanuc, MachineSettings.Default with { PartFrame = guess });
        Assert.True(a.ToolPath.CuttingBounds.Max.X < 11);
        Assert.True(framed.ToolPath.CuttingBounds.Max.X > 20 || framed.ToolPath.CuttingBounds.Min.X < -20);

        // O aviso aponta a linha que gira a mesa (B90. é a linha 10)
        CncStudio.Core.Parsing.ParseDiagnostic warning = RotaryProgramHeader.SupposedWarning(framed.ToolPath);
        Assert.Equal(CncStudio.Core.Parsing.DiagnosticSeverity.Warning, warning.Severity);
        Assert.InRange(warning.LineNumber, 10, 11);
    }

    [Fact]
    public void ProgramaSemAOuBNaoSupoeNada()
    {
        Assert.Null(RotaryProgramHeader.Supposed(ProgramAnalyzer.Analyze("G90 G54\nG0 X10 Y0 Z5\nG1 Z-1 F100", Dialect.Fanuc).ToolPath));
    }
}
