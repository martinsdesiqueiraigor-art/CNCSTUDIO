using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;
using CncStudio.Core.Execution;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CODE-CICLOS-01: modelos dos ciclos do torno Fanuc da ajuda de programação.</summary>
public class CodeCiclos01Tests
{
    private static readonly MachineSettings Lathe = MachineSettings.Default with { Machine = MachineKind.Lathe };

    private static Dictionary<string, string> V(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    private static readonly (string, string)[] Header =
    [
        ("tool", "T0404"), ("comment", "rosca"), ("speedMode", "G97"), ("speed", "700"), ("direction", "M3"), ("coolant", "1"),
    ];

    /// <summary>Programa de torno com o bloco do assistente no meio; tem de simular sem erro.</summary>
    private static ProgramAnalysis Simulate(IEnumerable<string> lines)
    {
        string program = "%\nO0001\nG21 G18 G40 G99\nT0101\nG97 S800 M3\nG00 X60. Z10.\n" + string.Join('\n', lines) + "\nG00 X100. Z100.\nM30\n%\n";
        return ProgramAnalyzer.Analyze(program, Dialect.Fanuc, Lathe);
    }

    private static void AssertSimulates(CycleBuild build)
    {
        Assert.True(build.Ok, string.Join(" | ", build.Problems));
        ProgramAnalysis a = Simulate(build.Lines);
        Assert.Equal(0, a.ErrorCount);
        Assert.NotEmpty(a.ToolPath.Moves);
    }

    [Fact]
    public void G76CompletoComoNoExemplo()
    {
        CycleBuild b = LatheCycleTemplates.Build("G76", V([.. Header,
            ("appX", "32"), ("appZ", "5"), ("retX", "100"), ("retZ", "100"),
            ("finishPasses", "1"), ("chamfer", "0"), ("angle", "60"), ("minCut", "50"), ("finish", "0,02"),
            ("x", "26.16"), ("z", "-14"), ("height", "920"), ("firstCut", "300"), ("pitch", "1.5")]));
        Assert.Equal(
        [
            "T0404 (ROSCA)", "G97 S700 M3 M8", "G00 X32. Z5.",
            "G76 P010060 Q50 R0.02", "G76 X26.16 Z-14. P920 Q300 F1.5",
            "G00 X100. Z100.", "M9",
        ], b.Lines);
        AssertSimulates(b);
    }

    [Fact]
    public void RoscaComG96EProblema()
    {
        CycleBuild b = LatheCycleTemplates.Build("G92", V(("speedMode", "G96"), ("speed", "150"), ("appX", "30"), ("appZ", "5"), ("x", "27.4"), ("z", "-14"), ("pitch", "1.5")));
        Assert.Contains(b.Problems, p => p.Contains("G97", StringComparison.Ordinal));
    }

    [Fact]
    public void ObrigatorioVazioViraProblemaEOpcionalVazioFicaFora()
    {
        CycleBuild b = LatheCycleTemplates.Build("G90", V(("appX", "52"), ("appZ", "2"), ("x", "48"), ("z", "-30")));
        Assert.False(b.Ok);
        Assert.Contains("Falta: Avanço F.", b.Problems);

        CycleBuild ok = LatheCycleTemplates.Build("G90", V(("appX", "52"), ("appZ", "2"), ("x", "48"), ("z", "-30"), ("feed", "0.25"), ("more", "46 44")));
        Assert.Equal(["G00 X52. Z2.", "G90 X48. Z-30. F0.25", "X46.", "X44."], ok.Lines); // sem T, sem S, sem recuo
        AssertSimulates(ok);
    }

    [Fact]
    public void MicronComPontoEProblema()
    {
        CycleBuild b = LatheCycleTemplates.Build("G76", V(("appX", "32"), ("appZ", "5"), ("finishPasses", "1"), ("chamfer", "0"), ("angle", "60"),
            ("minCut", "0.05"), ("finish", "0.02"), ("x", "26.16"), ("z", "-14"), ("height", "920"), ("firstCut", "300"), ("pitch", "1.5")));
        Assert.Contains(b.Problems, p => p.Contains("µm", StringComparison.Ordinal));
    }

    [Fact]
    public void G71ComPerfilEmTabela()
    {
        CycleBuild b = LatheCycleTemplates.Build("G71",
            V(("appX", "52"), ("appZ", "2"), ("depth", "1.5"), ("retract", "0.5"), ("ns", "100"), ("nf", "200"), ("finishX", "0.4"), ("finishZ", "0.1"), ("feed", "0.25")),
            [(24, 2), (24, -15), (44, -50)]);
        Assert.Equal(
        [
            "G00 X52. Z2.", "G71 U1.5 R0.5", "G71 P100 Q200 U0.4 W0.1 F0.25",
            "N100 G00 X24.", "G01 Z2.", "G01 Z-15.", "N200 G01 X44. Z-50.",
        ], b.Lines);
        AssertSimulates(b);

        // G70 com os mesmos N, depois do G71
        CycleBuild g70 = LatheCycleTemplates.Build("G70", V(("appX", "52"), ("appZ", "2"), ("ns", "100"), ("nf", "200")));
        Assert.Equal(["G00 X52. Z2.", "G70 P100 Q200"], g70.Lines);
        Assert.Equal(0, Simulate([.. b.Lines, .. g70.Lines]).ErrorCount);
    }

    [Fact]
    public void G72EG73Simulam()
    {
        CycleBuild g72 = LatheCycleTemplates.Build("G72",
            V(("appX", "52"), ("appZ", "2"), ("depth", "1"), ("retract", "0.5"), ("ns", "300"), ("nf", "400"), ("finishX", "0.2"), ("finishZ", "0.1"), ("feed", "0.2")),
            [(50, -10), (20, -10), (20, 0)]);
        Assert.Equal("N300 G00 Z-10.", g72.Lines[3]);
        AssertSimulates(g72);

        CycleBuild g73 = LatheCycleTemplates.Build("G73",
            V(("appX", "52"), ("appZ", "2"), ("reliefX", "3"), ("reliefZ", "0"), ("passes", "3"), ("ns", "500"), ("nf", "600"), ("finishX", "0.4"), ("feed", "0.2")),
            [(30, 1), (30, -20), (48, -30)]);
        Assert.Equal("G73 U3. W0. R3", g73.Lines[1]);
        AssertSimulates(g73);
    }

    [Fact]
    public void PerfilCurtoENFinalMenorSaoProblemas()
    {
        CycleBuild b = LatheCycleTemplates.Build("G71",
            V(("appX", "52"), ("appZ", "2"), ("depth", "1.5"), ("retract", "0.5"), ("ns", "200"), ("nf", "100")), [(24, 2)]);
        Assert.Contains("O perfil precisa de pelo menos 2 pontos.", b.Problems);
        Assert.Contains("O N final do perfil tem de ser maior que o inicial.", b.Problems);
    }

    [Fact]
    public void G94G92G75G74Simulam()
    {
        AssertSimulates(LatheCycleTemplates.Build("G94", V(("appX", "55"), ("appZ", "2"), ("x", "20"), ("z", "-1"), ("feed", "0.2"), ("more", "-2 -3"))));
        AssertSimulates(LatheCycleTemplates.Build("G92", V(("speedMode", "G97"), ("speed", "700"), ("appX", "30"), ("appZ", "5"), ("x", "27.4"), ("z", "-14"), ("pitch", "1.5"), ("more", "27 26.7"))));

        CycleBuild g75 = LatheCycleTemplates.Build("G75", V(("appX", "52"), ("appZ", "-55"), ("peckRetract", "0.5"), ("x", "36"), ("z", "-58"), ("peck", "1500"), ("shift", "2000"), ("feed", "0.05")));
        Assert.Equal(["G00 X52. Z-55.", "G75 R0.5", "G75 X36. Z-58. P1500 Q2000 F0.05"], g75.Lines);
        AssertSimulates(g75);

        CycleBuild g74 = LatheCycleTemplates.Build("G74", V(("appX", "0"), ("appZ", "3"), ("peckRetract", "1"), ("z", "-25"), ("peck", "6000"), ("feed", "0.08")));
        Assert.Equal(["G00 X0. Z3.", "G74 R1.", "G74 Z-25. Q6000 F0.08"], g74.Lines);
        AssertSimulates(g74);
    }

    [Fact]
    public void ComXDaColunaSemDeslocamentoEProblema()
    {
        CycleBuild b = LatheCycleTemplates.Build("G74", V(("appX", "20"), ("appZ", "3"), ("peckRetract", "1"), ("x", "10"), ("z", "-5"), ("peck", "2000"), ("feed", "0.05")));
        Assert.Contains(b.Problems, p => p.Contains("deslocamento em X", StringComparison.Ordinal));
    }

    [Fact]
    public void RecuoPelaMetadeEProblemaEG50SoComG96()
    {
        CycleBuild b = LatheCycleTemplates.Build("G90", V(("appX", "52"), ("appZ", "2"), ("x", "48"), ("z", "-30"), ("feed", "0.25"), ("retX", "100")));
        Assert.Contains("Recuo final: preencha X e Z, ou deixe os dois vazios.", b.Problems);

        CycleBuild noMode = LatheCycleTemplates.Build("G90", V(("speed", "800"), ("appX", "52"), ("appZ", "2"), ("x", "48"), ("z", "-30"), ("feed", "0.25")));
        Assert.Contains("Rotação: escolha G96 ou G97.", noMode.Problems); // sem G97 escondido

        CycleBuild css = LatheCycleTemplates.Build("G90", V(("speedMode", "G96"), ("speed", "180"), ("maxRpm", "3000"), ("direction", "M3"), ("appX", "52"), ("appZ", "2"), ("x", "48"), ("z", "-30"), ("feed", "0.25")));
        Assert.Equal(["G50 S3000", "G96 S180 M3"], css.Lines.Take(2));
    }

    [Fact]
    public void ListaTemOsCiclosQueOSimuladorEntende()
    {
        Assert.Equal(["G71", "G72", "G73", "G70", "G90", "G94", "G76", "G92", "G75", "G74"], LatheCycleTemplates.All.Select(c => c.Code));
        Assert.NotNull(LatheCycleTemplates.Find("g76"));
        Assert.Null(LatheCycleTemplates.Find("G83"));
        Assert.Equal("26.", LatheCycleTemplates.Num(26));
        Assert.Equal("-0.05", LatheCycleTemplates.Num(-0.05));
    }

    // S4: ler o ciclo do programa

    /// <summary>Monta o bloco, põe no meio de um programa, lê de volta pela linha do ciclo e remonta igual.</summary>
    private static CycleRead RoundTrip(string code, Dictionary<string, string> values, (double X, double Z)[]? profile = null, int caretOffset = 0)
    {
        CycleBuild b = LatheCycleTemplates.Build(code, values, profile);
        Assert.True(b.Ok, string.Join(" | ", b.Problems));
        string[] before = ["%", "O0001", "G21 G18 G40 G99", "M5"];
        string[] lines = [.. before, .. b.Lines, "M30", "%"];
        int cycleLine = before.Length + b.Lines.ToList().FindIndex(l => l.StartsWith(code, StringComparison.Ordinal)) + caretOffset;
        CycleRead? r = LatheCycleReader.Read(lines, cycleLine);
        Assert.NotNull(r);
        Assert.Equal(code, r.Code);
        Assert.Equal(before.Length, r.FirstLine);
        Assert.Equal(before.Length + b.Lines.Count - 1, r.LastLine);
        CycleBuild again = LatheCycleTemplates.Build(code, r.Values, r.Profile);
        Assert.Equal(b.Lines, again.Lines);
        return r;
    }

    [Fact]
    public void LerDoProgramaDevolveOsMesmosCampos()
    {
        CycleRead g76 = RoundTrip("G76", V([.. Header,
            ("appX", "32"), ("appZ", "5"), ("retX", "100"), ("retZ", "100"),
            ("finishPasses", "1"), ("chamfer", "0"), ("angle", "60"), ("minCut", "50"), ("finish", "0,02"),
            ("x", "26.16"), ("z", "-14"), ("height", "920"), ("firstCut", "300"), ("pitch", "1.5")]), caretOffset: 1);
        Assert.Equal("T0404", g76.Values["tool"]);
        Assert.Equal("ROSCA", g76.Values["comment"]);
        Assert.Equal("1", g76.Values["coolant"]);
        Assert.Equal("26.16", g76.Values["x"]);
        Assert.Equal("32", g76.Values["appX"]);

        RoundTrip("G90", V(("speedMode", "G96"), ("speed", "180"), ("maxRpm", "2500"), ("direction", "M4"), ("appX", "52"), ("appZ", "2"),
            ("x", "48"), ("z", "-30"), ("feed", "0.25"), ("more", "46 44"), ("retX", "80"), ("retZ", "50")));
        RoundTrip("G94", V(("appX", "55"), ("appZ", "2"), ("x", "20"), ("z", "-1"), ("feed", "0.2"), ("more", "-2 -3")));
        RoundTrip("G75", V(("appX", "52"), ("appZ", "-55"), ("peckRetract", "0.5"), ("x", "36"), ("z", "-58"), ("peck", "1500"), ("shift", "2000"), ("feed", "0.05")));
        RoundTrip("G74", V(("appX", "0"), ("appZ", "3"), ("peckRetract", "1"), ("z", "-25"), ("peck", "6000"), ("feed", "0.08")));
        RoundTrip("G70", V(("tool", "T0202"), ("appX", "52"), ("appZ", "2"), ("ns", "100"), ("nf", "200")));
    }

    [Fact]
    public void LerG71G72G73TrazOPerfilNaTabela()
    {
        CycleRead g71 = RoundTrip("G71",
            V(("appX", "52"), ("appZ", "2"), ("depth", "1.5"), ("retract", "0.5"), ("ns", "100"), ("nf", "200"), ("finishX", "0.4"), ("finishZ", "0.1"), ("feed", "0.25"), ("retX", "100"), ("retZ", "100")),
            [(24, 2), (24, -15), (44, -50)]);
        Assert.True(g71.WriteProfile);
        Assert.Equal([(24.0, 2.0), (24.0, -15.0), (44.0, -50.0)], g71.Profile);

        RoundTrip("G72",
            V(("appX", "52"), ("appZ", "2"), ("depth", "1"), ("retract", "0.5"), ("ns", "300"), ("nf", "400"), ("finishX", "0.2"), ("finishZ", "0.1"), ("feed", "0.2")),
            [(50, -10), (20, -10), (20, 0)]);
        RoundTrip("G73",
            V(("appX", "52"), ("appZ", "2"), ("reliefX", "3"), ("reliefZ", "0"), ("passes", "3"), ("ns", "500"), ("nf", "600"), ("finishX", "0.4"), ("feed", "0.2")),
            [(30, 1), (30, -20), (48, -30)]);
    }

    [Fact]
    public void PerfilLongeOuComArcoFicaComoEsta()
    {
        string[] longe =
        [
            "T0101", "G96 S200 M3", "G00 X52. Z2.", "G71 U1.5 R0.5", "G71 P10 Q20 U0.4 F0.25", "G00 X100. Z100.", "M30",
            "N10 G00 X20.", "G01 Z-10.", "N20 X50. Z-30.",
        ];
        CycleRead? r = LatheCycleReader.Read(longe, 3);
        Assert.NotNull(r);
        Assert.False(r.WriteProfile);
        Assert.Equal(0, r.FirstLine);
        Assert.Equal(4, r.LastLine); // o recuo e o perfil ficam como estão
        Assert.Equal([(20.0, -10.0), (50.0, -30.0)], r.Profile); // "N10 G00 X20." + "G01 Z-10." = 1º ponto
        Assert.Contains("outro lugar", r.Note, StringComparison.Ordinal);
        CycleBuild b = LatheCycleTemplates.Build("G71", r.Values, r.Profile, writeProfile: false);
        Assert.Equal(["T0101", "G96 S200 M3", "G00 X52. Z2.", "G71 U1.5 R0.5", "G71 P10 Q20 U0.4 F0.25"], b.Lines);

        string[] arco = ["G00 X52. Z2.", "G71 U1.5 R0.5", "G71 P10 Q20 U0.4 F0.25", "N10 G00 X20.", "G01 Z-10.", "G02 X30. Z-15. R5.", "N20 G01 X50."];
        CycleRead? a = LatheCycleReader.Read(arco, 1);
        Assert.NotNull(a);
        Assert.False(a.WriteProfile);
        Assert.Empty(a.Profile);
        Assert.Equal(2, a.LastLine);
        Assert.Contains("arco", a.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void ProgramaDeExemploLeCabecalhoComM8NaAproximacao()
    {
        string[] p =
        [
            "T0101 (DESBASTE EXTERNO R0.4 - 35 GRAUS)", "G50 S3000", "G96 S180 M03", "G00 X52. Z2. M08",
            "G71 U1.5 R0.5", "G71 P10 Q20 U0.4 W0.1 F0.25", "N10 G00 X24. Z2.", "G01 Z0.", "X28. Z-2.", "N20 Z-15.",
        ];
        CycleRead? r = LatheCycleReader.Read(p, 4);
        Assert.NotNull(r);
        Assert.Equal(0, r.FirstLine);
        Assert.Equal("T0101", r.Values["tool"]);
        Assert.Equal("DESBASTE EXTERNO R0.4 - 35 GRAUS", r.Values["comment"]);
        Assert.Equal("3000", r.Values["maxRpm"]);
        Assert.Equal("G96", r.Values["speedMode"]);
        Assert.Equal("180", r.Values["speed"]);
        Assert.Equal("M3", r.Values["direction"]);
        Assert.Equal("1", r.Values["coolant"]);
        Assert.Equal("52", r.Values["appX"]);
        Assert.True(r.WriteProfile); // só retas: a tabela fica com os pontos
        Assert.Equal([(24.0, 2.0), (24.0, 0.0), (28.0, -2.0), (28.0, -15.0)], r.Profile);

        // Com F no perfil, reescrever perderia o avanço do acabamento: o perfil fica como está
        p[7] = "G01 Z0. F0.12";
        CycleRead? f = LatheCycleReader.Read(p, 5);
        Assert.NotNull(f);
        Assert.False(f.WriteProfile);
        Assert.Equal(5, f.LastLine);
    }

    [Fact]
    public void LinhaSemCicloNaoLeEProximoNLivre()
    {
        string[] p = ["O0001", "N10 T0101", "G00 X20. Z2.", "N25 G01 Z-5. F0.2", "G71 U1. R0.5"];
        Assert.Null(LatheCycleReader.Read(p, 2));
        Assert.Null(LatheCycleReader.Read(p, 4)); // 1º bloco sem o 2º
        Assert.Equal(30, LatheCycleReader.NextFreeN(p));
        Assert.Equal(10, LatheCycleReader.NextFreeN(["G00 X1. Z1."]));
    }
}
