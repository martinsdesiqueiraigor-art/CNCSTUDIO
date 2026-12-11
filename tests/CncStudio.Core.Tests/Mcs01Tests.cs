using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>MCS-01: programa do comando MCS série 500 (torno) lido pelo Code (S1 dialeto, S2 movimentos e perfil).</summary>
public class Mcs01Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>Programa real (foto enviada pelo Igor, 10/12), transcrito como está, com os 2 erros de digitação (FO, ZA sem valor).</summary>
    internal const string RealProgram = """
        :CYC CALL 0
        :G54
        :CYC CALL 2 M39 M28 M68
        :G20 G71 G90 G95
        :T1 D1
        :CYC CALL 2 M59 S2500
        :CYC CALL 2 M58 S150.0
        :G42
        :POS L XA 19.000 ZA 1.000 F0 M03
        :F0.2
        :POS L Z0
        :POS L X-1
        :POS L Z 1 F0
        :POS L X 19
        :F0.2
        :CYC CALL 24 DLONG
        X0 17.000          Z0 2.000
        X1 2.600           Z1 -40.000
        INCR 2.000         PERFIL 1
        SOBREMX 0.500      SOBREMZ 0.100
        TIPO 0.000         FERR 0.000
        :G40
        :POS L XA 150.00 ZA 150.00
        :G54
        :CYC CALL 2 M39 M28 M68
        :G20 G71 G90 G95
        :T5 D5
        :CYC CALL 2 M59 S2500
        :CYC CALL 2 M58 S50.0
        :POS L XA 0.00 ZA 1.000 FO M03
        :F0.2
        :CYC CALL 23 FURAÇÃO PROFUNDA
        Z1 3.000           Z2 -7.000
        PROF 7.000         INCR 2.000
        DIAM 1.000         V.CORTE 50.000
        TEMPO 0.000
        :POS L XA 150.00 ZA 150.00
        :G54
        :CYC CALL 2 M39 M28 M68
        :G20 G71 G90 G95
        :T1 D1
        :CYC CALL 2 M59 S2500
        :CYC CALL 2 M58 S150.0
        :POS L XA 11.000 ZA -38.500 F0 M03
        :F0.2
        :CYC CALL 22 CANAL
        X1 12.000          Z1 -38.500
        A 0.900            RECUO 2
        B 1.600            A1 0.000
        A2 0.000           RI 0.000
        W 3.000            FERR 0.000
        N CANAIS 1.000     DIST 0.000
        :POS L XA 12.000 ZA
        :POS L XA 150.00 ZA 150.00
        :CYC CALL 2 M30
        :LBS SET 1
        :POS L XA 2.600 ZA 0.000
        :POS L XA 3.00 ZA -0.20
        :POS L XA 3.00 ZA -4.10
        :POS L XA 4.70 ZA -4.28
        :POS L XA 4.70 ZA -7.98
        :POS L XA 6.20 ZA -26.26
        :POL XA 22.19 ZA -25.94
        :POS CH XA 9.80 ZA -31.00
        :POS L XA 9.80 ZA -37.00
        :POS L XA 11.00 ZA -37.00
        :POS L XA 11.00 ZA -40.00
        :LBS SET 0
        """;

    /// <summary>Perfil do programa real (LBS SET 1 depois do M30) chamado com LBR CALL 1.</summary>
    private const string ProfileCall = """
        :CYC CALL 0
        :G54
        :G20 G71 G90 G95
        :T1 D1
        :CYC CALL 2 M59 S1000
        :POS L XA 20.000 ZA 2.000 F0 M03
        :F0.2
        :LBR CALL 1
        :POS L XA 150.00 ZA 150.00 F0
        :CYC CALL 2 M30
        :LBS SET 1
        :POS L XA 2.600 ZA 0.000
        :POS L XA 3.00 ZA -0.20
        :POS L XA 3.00 ZA -4.10
        :POS L XA 4.70 ZA -4.28
        :POS L XA 4.70 ZA -7.98
        :POS L XA 6.20 ZA -26.26
        :POL XA 22.19 ZA -25.94
        :POS CH XA 9.80 ZA -31.00
        :POS L XA 9.80 ZA -37.00
        :POS L XA 11.00 ZA -37.00
        :POS L XA 11.00 ZA -40.00
        :LBS SET 0
        """;

    private static ProgramAnalysis Analyze(string program) =>
        ProgramAnalyzer.Analyze(program, Dialect.Mcs, MachineSettings.Default);

    private static List<string> Messages(ProgramAnalysis a, DiagnosticSeverity severity) =>
        [.. a.Diagnostics.Where(d => d.Severity == severity).Select(d => $"{d.LineNumber}: {d.Message}")];

    [Fact]
    public void RealProgramIsDetectedAsMcs()
    {
        Assert.True(DialectDetector.LooksLikeMcs(RealProgram));
        Assert.Equal(Dialect.Mcs, DialectDetector.Detect("PECA.NC", RealProgram));
        Assert.Equal(Dialect.Siemens, DialectDetector.Detect("PECA.MPF", RealProgram));
    }

    [Fact]
    public void FanucAndSiemensProgramsAreNotMcs()
    {
        Assert.False(DialectDetector.LooksLikeMcs(CodeTorno01Tests.VcmtPlunge));
        Assert.False(DialectDetector.LooksLikeMcs("G90 G54\nPOCKET4(10,0,1)\nG0 X0 Y0\nM30"));
        Assert.Equal(Dialect.Fanuc, DialectDetector.Detect("T1.nc", CodeTorno01Tests.VcmtPlunge));
    }

    [Fact]
    public void TranslationKeepsOneLinePerLine()
    {
        int original = RealProgram.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Length;
        Assert.Equal(original, McsTranslator.Translate(RealProgram).Text.Split('\n').Length);
    }

    [Fact]
    public void RealProgramRunsOnLatheWithOnlyTheExpectedWarnings()
    {
        ProgramAnalysis a = Analyze(RealProgram);
        Assert.Equal(MachineKind.Lathe, a.ToolPath.Machine);
        Assert.Empty(Messages(a, DiagnosticSeverity.Error));

        List<string> warnings = Messages(a, DiagnosticSeverity.Warning);
        foreach (string w in warnings) output.WriteLine(w);
        Assert.Equal(5, warnings.Count);
        Assert.Contains(warnings, w => w.StartsWith("16: CYC CALL 24 (desbaste longitudinal)", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("32: CYC CALL 23 (furação profunda)", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("46: CYC CALL 22 (canal)", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("30: \"FO\"", StringComparison.Ordinal)); // letra O no lugar do zero
        Assert.Contains(warnings, w => w.StartsWith("53: \"ZA\"", StringComparison.Ordinal)); // ZA sem valor
        Assert.All(a.Diagnostics, d => Assert.Equal(0, d.Column));
    }

    [Fact]
    public void RealProgramFacingMovesAreDrawn()
    {
        List<Move> moves = [.. Analyze(RealProgram).ToolPath.Moves];

        // :POS L XA 19.000 ZA 1.000 F0 M03 → rápido até Ø19 Z1 (X interno em raio)
        Move approach = moves.First(m => m.LineNumber == 9);
        Assert.True(approach.IsRapid);
        Assert.Equal(9.5, approach.End.X, 6);
        Assert.Equal(1, approach.End.Z, 6);

        // :F0.2 sozinho deixa os próximos POS em avanço: faceia de Ø19 até X-1 em Z0
        Move facing = moves.First(m => m.LineNumber == 12);
        Assert.False(facing.IsRapid);
        Assert.Equal(-0.5, facing.End.X, 6);
        Assert.Equal(0, facing.End.Z, 6);

        // :POS L Z 1 F0 → rápido
        Assert.True(moves.First(m => m.LineNumber == 13).IsRapid);
    }

    [Fact]
    public void ProfileWithPoleArcIsDrawnThroughLabelCall()
    {
        ProgramAnalysis a = Analyze(ProfileCall);
        Assert.Empty(Messages(a, DiagnosticSeverity.Error));
        foreach (string w in Messages(a, DiagnosticSeverity.Warning)) output.WriteLine(w);
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));

        List<Move> moves = [.. a.ToolPath.Moves];
        Move arc = Assert.Single(moves, m => m.IsArc);
        Assert.Equal(19, arc.LineNumber);          // :POS CH (o movimento aponta para a linha do perfil)
        Assert.Equal(MotionMode.ClockwiseArc, arc.Motion);
        Assert.True(arc.Sweep < 0);
        Assert.Equal(8, arc.StartRadius, 2);       // POL Ø22.19 Z-25.94 → raio 8
        Assert.Equal(4.9, arc.End.X, 6);           // Ø9.8
        Assert.Equal(-31, arc.End.Z, 6);

        // o perfil inteiro foi percorrido: termina em Ø11 Z-40 e volta para Ø150 Z150
        Assert.Contains(moves, m => m.LineNumber == 22 && Math.Abs(m.End.X - 5.5) < 1e-6 && Math.Abs(m.End.Z + 40) < 1e-6);
        Assert.Equal(75, moves[^1].End.X, 6);
    }

    [Fact]
    public void CounterClockwiseArcAndIncrementalMoves()
    {
        const string program = """
            :T1 D1
            :CYC CALL 2 M59 S1000
            :POS L XA 10.000 ZA 0.000 F0
            :F0.1
            :POS ZI -5.000
            :POL XA 20.000 ZA -5.000
            :POS C AH XA 20.000 ZA -10.000
            :POS XI 4.000
            :CYC CALL 2 M30
            """;
        ProgramAnalysis a = Analyze(program);
        foreach (string w in Messages(a, DiagnosticSeverity.Warning)) output.WriteLine(w);
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> moves = [.. a.ToolPath.Moves];

        Assert.Equal(-5, moves.First(m => m.LineNumber == 5).End.Z, 6);
        Move arc = Assert.Single(moves, m => m.IsArc);
        Assert.Equal(MotionMode.CounterClockwiseArc, arc.Motion);
        Assert.True(arc.Sweep > 0);
        Assert.Equal(5, arc.StartRadius, 6);
        Assert.Equal(12, moves.First(m => m.LineNumber == 8).End.X, 6); // Ø20 + 4 = Ø24
    }

    [Fact]
    public void CobefStyleWithBlockNumbersAndSpacedWords()
    {
        // Listagem do artigo COBEF 2013: número de bloco ":0025." e espaço entre letra, modo e sinal
        const string program = """
            %0.103
            :0000.CYC CALL 0
            :0001.CYC CALL 2 M 39 M 28 M 68
            :0002.T 5 D 5
            :0003.CYC CALL 2 M 59 S 2500
            :0024.POS L X A 30.000 Z A 2.000 F 0 M 13
            :0025.POS L X A 15.000 Z A - 13.000 F .100
            :0026.CYC CALL 2 M 30
            """;
        ProgramAnalysis a = Analyze(program);
        Assert.Empty(Messages(a, DiagnosticSeverity.Error));
        foreach (string w in Messages(a, DiagnosticSeverity.Warning)) output.WriteLine(w);
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> moves = [.. a.ToolPath.Moves];
        Assert.True(moves.First(m => m.LineNumber == 6).IsRapid);
        Move cut = moves.First(m => m.LineNumber == 7);
        Assert.False(cut.IsRapid);
        Assert.Equal(7.5, cut.End.X, 6);
        Assert.Equal(-13, cut.End.Z, 6);
    }

    [Fact]
    public void RoundAndChamferCornersAreApplied()
    {
        const string program = """
            :T1 D1
            :CYC CALL 2 M59 S1000
            :POS L XA 20.000 ZA 2.000 F0
            :F0.1
            :POS L ZA 0.000
            :POS L XA 30.000
            :CHF 1.000
            :POS L ZA -20.000
            :RND R 2.000
            :POS L XA 50.000
            :CYC CALL 2 M30
            """;
        ProgramAnalysis a = Analyze(program);
        foreach (string w in Messages(a, DiagnosticSeverity.Warning)) output.WriteLine(w);
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> moves = [.. a.ToolPath.Moves];
        Assert.Contains(moves, m => m.IsArc);                    // o RND virou arco
        Assert.DoesNotContain(moves, m => m.LineNumber == 6 && Math.Abs(m.End.X - 15) < 1e-6 && Math.Abs(m.End.Z) < 1e-6); // o canto do CHF foi cortado
    }

    [Fact]
    public void UnknownBlocksAndRepeatWarnInsteadOfGuessing()
    {
        const string program = """
            :T1 D1
            :CYC CALL 2 M59 S1000
            :POS L XA 20.000 ZA 2.000 F0
            :ABC 12
            :LBR CALL 1 REP 2
            :LBR CALL 7
            :POS C XA 10 ZA 0
            :CYC CALL 2 M30
            :LBS SET 1
            :POS L XA 18.000 ZA 0.000 F0.1
            :LBS SET 0
            """;
        List<string> warnings = Messages(Analyze(program), DiagnosticSeverity.Warning);
        Assert.Contains(warnings, w => w.StartsWith("4: Bloco MCS não reconhecido", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("5: REP", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("6: Chamada da sub-rotina 7", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("7: POS C sem sentido", StringComparison.Ordinal));
    }

    [Fact]
    public void CycleParametersAreKeptForTheNextSlice()
    {
        McsCycle canal = Assert.Single(McsTranslator.Translate(RealProgram).Cycles, c => c.Number == 22);
        Assert.Equal("CANAL", canal.Name);
        Assert.Equal(12, canal.Get("X1"));
        Assert.Equal(-38.5, canal.Get("Z1"));
        Assert.Equal(3, canal.Get("W"));
        Assert.Equal(1, canal.Get("NCANAIS"));

        McsCycle desbaste = Assert.Single(McsTranslator.Translate(RealProgram).Cycles, c => c.Number == 24);
        Assert.Equal(1, desbaste.Get("PERFIL"));
        Assert.Equal(0.5, desbaste.Get("SOBREMX"));
        Assert.Equal(10, desbaste.Values.Count);
    }
}
