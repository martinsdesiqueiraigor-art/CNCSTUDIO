using CncStudio.Core.Dialects;

namespace CncStudio.Core.Tests;

/// <summary>EDITOR-CORES-01: cores do MCS no editor (trechos por linha).</summary>
public class McsSyntaxTests
{
    private static List<(McsSyntaxKind Kind, string Text)> Spans(string line) =>
        McsSyntax.Classify(line).Select(s => (s.Kind, line.Substring(s.Column, s.Length))).ToList();

    [Fact]
    public void PositionBlockSeparatesCommandsAxesFeedAndM()
    {
        Assert.Equal(
            [
                (McsSyntaxKind.Separator, ":"),
                (McsSyntaxKind.Command, "POS"),
                (McsSyntaxKind.Command, "L"),
                (McsSyntaxKind.Value, "XA"),
                (McsSyntaxKind.Value, "19.000"),
                (McsSyntaxKind.Value, "ZA"),
                (McsSyntaxKind.Value, "1.000"),
                (McsSyntaxKind.FeedSpeed, "F0"),
                (McsSyntaxKind.Misc, "M03"),
            ],
            Spans(":POS L XA 19.000 ZA 1.000 F0 M03"));
    }

    [Fact]
    public void CycleCallNumberStaysWithTheCommand()
    {
        Assert.Equal(
            [
                (McsSyntaxKind.Separator, ":"),
                (McsSyntaxKind.Command, "CYC"),
                (McsSyntaxKind.Command, "CALL"),
                (McsSyntaxKind.Command, "24"),
                (McsSyntaxKind.Command, "DLONG"),
            ],
            Spans(":CYC CALL 24 DLONG"));
    }

    [Fact]
    public void CycleParameterLineHasNamesAndValues()
    {
        Assert.Equal(
            [
                (McsSyntaxKind.ParameterName, "DIAM"),
                (McsSyntaxKind.Value, "1.000"),
                (McsSyntaxKind.ParameterName, "V.CORTE"),
                (McsSyntaxKind.Value, "50.000"),
            ],
            Spans("DIAM 1.000           V.CORTE 50.000"));
        Assert.Equal(McsSyntaxKind.ParameterName, Spans("X0 17.000   Z0 2.000")[0].Kind);
    }

    [Fact]
    public void ToolSpeedBlockNumberAndHeader()
    {
        Assert.Equal(
            [(McsSyntaxKind.Separator, ":"), (McsSyntaxKind.Tool, "T1"), (McsSyntaxKind.Tool, "D1")],
            Spans(":T1 D1"));
        Assert.Equal(
            [(McsSyntaxKind.Separator, ":"), (McsSyntaxKind.BlockNumber, "0009."), (McsSyntaxKind.Command, "CYC"), (McsSyntaxKind.Command, "CALL"), (McsSyntaxKind.Command, "0")],
            Spans(":0009.CYC CALL 0"));
        Assert.Equal([(McsSyntaxKind.BlockNumber, "%0.103")], Spans("%0.103"));
        Assert.Equal(McsSyntaxKind.FeedSpeed, Spans(":CYC CALL 2 M59 S2500")[^1].Kind);
        Assert.Empty(Spans("   "));
    }

    [Fact]
    public void BlockWithoutColonIsStillABlock()
    {
        // Estilo sem ":" (artigo COBEF): "POS L X A 30 Z A 50 F 0"
        Assert.Equal(
            [McsSyntaxKind.Command, McsSyntaxKind.Command, McsSyntaxKind.Value, McsSyntaxKind.Value, McsSyntaxKind.Value,
             McsSyntaxKind.Value, McsSyntaxKind.Value, McsSyntaxKind.Value, McsSyntaxKind.FeedSpeed, McsSyntaxKind.FeedSpeed],
            Spans("POS L X A 30 Z A 50 F 0").Select(s => s.Kind));
    }

    [Fact]
    public void EveryCharacterOfABlockGetsAColor()
    {
        foreach (string line in new[] { ":POS CH XA 10 ZA -5", ":POL XA 10 ZA -3", ":LBS SET 1", ":RND R1", ":G20 G71 G90 G95", ":POS L XA 150.00 ZA 150.00" })
        {
            List<McsSyntaxSpan> spans = McsSyntax.Classify(line);
            Assert.Equal(line.Count(c => c != ' '), spans.Sum(s => s.Length));
        }
    }
}
