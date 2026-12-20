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
        // MCS-01 S3/S4: os ciclos 24, 23 e 22 são simulados; ficam só os 2 erros de digitação da foto
        Assert.Equal(2, warnings.Count);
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

    // ───────────────────────── S3: CYC CALL 24 e 23 ─────────────────────────

    /// <summary>Peça do programa real com o desbaste no TIPO pedido (perfil = LBS SET 1 do programa real).</summary>
    private static string Roughing(int tipo, string perfil = "1") => $"""
        :CYC CALL 0
        :G54
        :G20 G71 G90 G95
        :T1 D1
        :CYC CALL 2 M59 S2500
        :POS L XA 19.000 ZA 2.000 F0 M03
        :F0.2
        :CYC CALL 24 DLONG
        X0 17.000          Z0 2.000
        X1 2.600           Z1 -40.000
        INCR 2.000         PERFIL {perfil}
        SOBREMX 0.500      SOBREMZ 0.100
        TIPO {tipo}.000         FERR 0.000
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

    [Fact]
    public void Cycle24RoughsTheLabelProfileLeavingTheAllowance()
    {
        ProgramAnalysis a = Analyze(Roughing(0));
        Assert.Empty(Messages(a, DiagnosticSeverity.Error));
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> cycle = [.. a.ToolPath.Moves.Where(m => m.LineNumber is >= 8 and <= 13)];

        // passes de 2 mm no raio desde Ø17 (raio 8.5): raio 6.5, 4.5, 2.5
        foreach (double level in new[] { 6.5, 4.5, 2.5 })
        {
            Assert.Contains(cycle, m => !m.IsRapid && Math.Abs(m.Start.X - level) < 1e-6 && Math.Abs(m.End.X - level) < 1e-6 && m.End.Z < 0);
        }

        // nenhum corte passa do perfil com sobremetal: X ≥ raio 1.3 + 0.25 e Z ≥ -40 + 0.1
        Assert.All(cycle.Where(m => !m.IsRapid), m => Assert.True(m.End.X >= 1.55 - 1e-6 && m.End.Z >= -39.9 - 1e-6, $"{m.End}"));
        Assert.Contains(cycle, m => m.IsArc);                                   // a última passada segue o perfil, com o arco
        Assert.Equal(8.5, cycle[^1].End.X, 6);                                  // volta ao ponto inicial X17 Z2
        Assert.Equal(2, cycle[^1].End.Z, 6);
        Assert.DoesNotContain(a.ToolPath.Moves, m => m.LineNumber > 15);        // o perfil depois do M30 não é executado sozinho
    }

    [Fact]
    public void Cycle24Type1AddsTheFinishingPassOnTheProfile()
    {
        ProgramAnalysis a = Analyze(Roughing(1));
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        // o acabamento (G70) aponta para as linhas do perfil, como no passo a passo do Fanuc
        List<Move> finish = [.. a.ToolPath.Moves.Where(m => m.LineNumber >= 17)];
        Assert.Contains(finish, m => Math.Abs(m.End.X - 1.3) < 1e-6 && Math.Abs(m.End.Z) < 1e-6);   // Ø2.6 Z0, sem sobremetal
        Assert.Contains(finish, m => Math.Abs(m.End.X - 5.5) < 1e-6 && Math.Abs(m.End.Z + 40) < 1e-6); // Ø11 Z-40
        Assert.Contains(finish, m => m.IsArc && !m.IsRapid);
    }

    [Fact]
    public void Cycle24Type2OnlyFinishes()
    {
        ProgramAnalysis a = Analyze(Roughing(2));
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        Assert.DoesNotContain(a.ToolPath.Moves, m => !m.IsRapid && Math.Abs(m.End.X - 6.5) < 1e-6); // sem passes de desbaste
        Assert.Contains(a.ToolPath.Moves, m => m.LineNumber >= 17 && Math.Abs(m.End.X - 1.3) < 1e-6 && Math.Abs(m.End.Z) < 1e-6);
    }

    [Fact]
    public void Cycle24WithoutTheProfileOrParametersWarns()
    {
        List<string> noProfile = Messages(Analyze(Roughing(0, perfil: "7")), DiagnosticSeverity.Warning);
        Assert.Contains(noProfile, w => w.StartsWith("8: CYC CALL 24: o PERFIL 7", StringComparison.Ordinal));

        string noIncr = Roughing(0).Replace("INCR 2.000         ", "", StringComparison.Ordinal);
        Assert.Contains(Messages(Analyze(noIncr), DiagnosticSeverity.Warning), w => w.StartsWith("8: CYC CALL 24 sem INCR", StringComparison.Ordinal));

        string badType = Roughing(5);
        Assert.Contains(Messages(Analyze(badType), DiagnosticSeverity.Warning), w => w.StartsWith("8: CYC CALL 24: TIPO 5", StringComparison.Ordinal));
    }

    [Fact]
    public void Cycle23DrillsInPecksFromZ1ToZ2MinusDepth()
    {
        ProgramAnalysis a = Analyze(RealProgram);
        List<Move> drill = [.. a.ToolPath.Moves.Where(m => m.LineNumber is >= 32 and <= 36)];
        Assert.All(drill, m => Assert.Equal(0, m.End.X, 6));                    // no centro
        Assert.Equal(-14, drill.Min(m => m.End.Z), 6);                          // Z2 -7 menos PROF 7
        Assert.True(drill.Count(m => !m.IsRapid) >= 8, "bicadas de 2 mm desde Z3");
        Assert.Equal(3, drill[^1].End.Z, 6);                                    // volta a Z1
        Assert.Contains(a.Diagnostics, d => d.LineNumber == 32 && d.Severity == DiagnosticSeverity.Info && d.Message.Contains("Z2 − PROF", StringComparison.Ordinal));
    }

    [Fact]
    public void RealProgramRoughingReachesTheProfile()
    {
        List<Move> cycle = [.. Analyze(RealProgram).ToolPath.Moves.Where(m => m.LineNumber is >= 16 and <= 21)];
        Assert.Contains(cycle, m => m.IsArc);
        Assert.Equal(-39.9, cycle.Min(m => m.End.Z), 6);
    }

    // ───────────────────────── S4: CYC CALL 33 e 22 ─────────────────────────

    /// <summary>Rosca do artigo COBEF 2013 (M12,5 × 1,5, PROF 0,9, 3 passes, 1 vazio) depois de facear.</summary>
    private const string Thread = """
        :CYC CALL 0
        :G20 G71 G90 G95
        :T7 D7
        :CYC CALL 2 M59 S800
        :POS L XA 16.000 ZA 5.000 F0 M03
        :F0.2
        :CYC CALL 33 ROSCA
        X1 12.5            Z1 3
        X2 12.5            Z2 -13
        AFAST 1            PASSO 1.5
        PROF 0.9           ACABAMEN 0.01
        TIPO 0             ANG FER 0
        N PASSA 3          N VAZIO 1
        ANG SAI 0          FERR 0
        :POS L ZA -20.000
        :CYC CALL 2 M30
        """;

    [Fact]
    public void Cycle33ThreadsWithTheGivenPassesAndPitch()
    {
        ProgramAnalysis a = Analyze(Thread);
        Assert.Empty(Messages(a, DiagnosticSeverity.Error));
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> cuts = [.. a.ToolPath.Moves.Where(m => m.LineNumber is >= 7 and <= 14 && !m.IsRapid)];

        // 3 passes de corte + acabamento + 1 vazio = 5 passadas de Z4 (Z1 + AFAST) até Z-13
        Assert.Equal(5, cuts.Count);
        Assert.All(cuts, m => Assert.Equal(4, m.Start.Z, 6));
        Assert.All(cuts, m => Assert.Equal(-13, m.End.Z, 6));
        Assert.Equal(12.5 / 2 - 0.9, cuts[^1].End.X, 6);           // raiz: Ø12,5 − 2 × 0,9
        Assert.Equal(cuts[^1].End.X, cuts[^2].End.X, 6);           // o vazio repete a raiz
        Assert.True(cuts[0].End.X > cuts[1].End.X && cuts[1].End.X > cuts[2].End.X);
    }

    [Fact]
    public void AfterACycleTheMoveModeAndFeedComeBack()
    {
        // F0.2 em vigor antes da rosca: o POS sem F depois dela é avanço, com 0,2 e não com o PASSO 1,5
        ProgramAnalysis a = Analyze(Thread);
        Move after = a.ToolPath.Moves.First(m => m.LineNumber == 15);
        Assert.False(after.IsRapid);
        Assert.Equal("G01 F0.2", McsTranslator.Translate(Thread).Text.Split('\n')[9]); // linha 10, a 4ª do ciclo

        // F0 em vigor antes do desbaste: o POS sem F depois dele continua rápido
        string rapidBefore = Roughing(0).Replace("\r\n", "\n", StringComparison.Ordinal) // DESK-CODE-01: independe da quebra de linha do checkout
            .Replace(":F0.2\n", ":F0\n", StringComparison.Ordinal).Replace(":POS L XA 150.00 ZA 150.00 F0", ":POS L XA 150.00 ZA 150.00", StringComparison.Ordinal);
        Assert.True(Analyze(rapidBefore).ToolPath.Moves.First(m => m.LineNumber == 14).IsRapid);
    }

    [Fact]
    public void Cycle22OfTheRealProgramPlungesOnceAtTheCenter()
    {
        ProgramAnalysis a = Analyze(RealProgram);
        List<Move> groove = [.. a.ToolPath.Moves.Where(m => m.LineNumber is >= 46 and <= 52)];
        Assert.Contains(groove, m => !m.IsRapid && Math.Abs(m.End.X - 5.1) < 1e-6 && Math.Abs(m.End.Z + 38.5) < 1e-6); // Ø12 − 2 × 0,9
        Assert.All(groove, m => Assert.Equal(-38.5, m.End.Z, 6));
        Assert.Contains(a.Diagnostics, d => d.LineNumber == 46 && d.Severity == DiagnosticSeverity.Info && d.Message.Contains("menor que o bedame", StringComparison.Ordinal));
    }

    [Fact]
    public void Cycle22SeveralGroovesAndShapedGroove()
    {
        const string program = """
            :T6 D6
            :CYC CALL 2 M59 S800
            :POS L XA 30.000 ZA -5.000 F0 M03
            :F0.1
            :CYC CALL 22 CANAL
            X1 25.000          Z1 -10.000
            A 2.000            RECUO 0.5
            B 3.000            A1 0.000
            A2 0.000           RI 0.000
            R1/-B1 0           R2/-B2 0
            W 3.000            FERR 0.000
            N CANAIS 3         DIST 8.000
            :CYC CALL 2 M30
            """;
        ProgramAnalysis a = Analyze(program);
        Assert.Empty(Messages(a, DiagnosticSeverity.Warning));
        List<Move> plunges = [.. a.ToolPath.Moves.Where(m => !m.IsRapid && Math.Abs(m.End.X - 10.5) < 1e-6)];
        Assert.Equal(new[] { -10.0, -18.0, -26.0 }, plunges.Select(m => Math.Round(m.End.Z, 6)).Distinct().ToArray());
        Assert.True(a.ToolPath.Moves.Count(m => !m.IsRapid) > 3 * 1, "bicadas de 0,5");

        string shaped = program.Replace("A1 0.000", "A1 15.000", StringComparison.Ordinal);
        Assert.Contains(Messages(Analyze(shaped), DiagnosticSeverity.Warning), w => w.StartsWith("5: CYC CALL 22: canal com ângulo", StringComparison.Ordinal));
    }
}
