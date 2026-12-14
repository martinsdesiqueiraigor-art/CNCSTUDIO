using CncStudio.Core.Editing;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CODE-EDITAR-01: busca, troca e navegação por ferramenta do Editar.</summary>
public class CodeEditar01Tests
{
    private const string Program = "T0101\nG00 X80. Z-30.\ng00 x52.\nT0202\nG00 X80. Z50.\nT0303\n";

    [Fact]
    public void FindAllIgnoraMaiusculaEVazioNaoAcha()
    {
        Assert.Equal([6, 21, 36], EditorNavigation.FindAll(Program, "G00 X"));
        Assert.Empty(EditorNavigation.FindAll(Program, ""));
        Assert.Empty(EditorNavigation.FindAll("", "G00"));
    }

    [Fact]
    public void FindAllNaoSobrepoe()
    {
        Assert.Equal([0, 2], EditorNavigation.FindAll("aaaa", "aa"));
    }

    [Fact]
    public void ReplaceAllTrocaTodasEConta()
    {
        (string text, int count) = EditorNavigation.ReplaceAll(Program, "x80.", "X90.");
        Assert.Equal(2, count);
        Assert.Equal(Program.Replace("X80.", "X90.", StringComparison.Ordinal), text);
        Assert.Equal((Program, 0), EditorNavigation.ReplaceAll(Program, "G41", "G42"));
    }

    [Fact]
    public void NextMatchDaAVolta()
    {
        int[] m = [6, 21, 36];
        Assert.Equal(1, EditorNavigation.NextMatch(m, 7, forward: true));
        Assert.Equal(0, EditorNavigation.NextMatch(m, 40, forward: true));
        Assert.Equal(0, EditorNavigation.NextMatch(m, 7, forward: false));
        Assert.Equal(2, EditorNavigation.NextMatch(m, 6, forward: false));
        Assert.Equal(-1, EditorNavigation.NextMatch([], 0, forward: true));
    }

    [Fact]
    public void ToolLineAndaEntreTrocasSemDarAVolta()
    {
        int[] tools = [1, 4, 6];
        Assert.Equal(4, EditorNavigation.ToolLine(tools, 2, next: true));
        Assert.Equal(6, EditorNavigation.ToolLine(tools, 4, next: true));
        Assert.Null(EditorNavigation.ToolLine(tools, 6, next: true));
        Assert.Equal(1, EditorNavigation.ToolLine(tools, 4, next: false));
        Assert.Null(EditorNavigation.ToolLine(tools, 1, next: false));
    }

    [Fact]
    public void ToolIndexAtContaATrocaQueVale()
    {
        int[] tools = [3, 10, 20];
        Assert.Equal(0, EditorNavigation.ToolIndexAt(tools, 1));
        Assert.Equal(1, EditorNavigation.ToolIndexAt(tools, 3));
        Assert.Equal(2, EditorNavigation.ToolIndexAt(tools, 15));
        Assert.Equal(3, EditorNavigation.ToolIndexAt(tools, 99));
    }

    [Fact]
    public void ToolCallLineVoltaAteOTForaDeComentario()
    {
        string[] lines = ["T0101 (DESBASTE)", "G97 S900", "G00 X10. Z2.", "(TROCA T0202)", "G01 Z-5.", "M06 T=\"BROCA\"", "G00 Z5."];
        Assert.Equal(1, EditorNavigation.ToolCallLine(lines, 3, 0));
        Assert.Equal(5, EditorNavigation.ToolCallLine(lines, 5, 3)); // comentário não conta: fica no movimento
        Assert.Equal(6, EditorNavigation.ToolCallLine(lines, 7, 3));
        Assert.Equal(3, EditorNavigation.ToolCallLine(lines, 3, 1)); // não passa da troca anterior
    }
}
