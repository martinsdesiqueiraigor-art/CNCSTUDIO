using CncStudio.Core.Diagnostics;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-CANTOS-01: raio e chanfro no fim do G1 (,R ,C RND CHR) valem também no desbaste dos ciclos de torno.</summary>
public class TornoCantos01Tests
{
    private static ToolPath Run(string program, Dialect dialect) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, dialect), new MachineSettings { Machine = MachineKind.Lathe });

    private static string Fanuc(string rough, string corner, string finish = "G70 P10 Q20") => $"""
        G21 G18 G40 G99
        G97 S1000 M03
        T0101
        G00 X52. Z2.
        {rough}
        N10 G00 X20.
        G01 Z-20. F0.1
        X40. {corner}
        Z-40.
        N20 X52.
        {finish}
        M30
        """;

    private const string G71 = "G71 U2. R0.5\nG71 P10 Q20 U0.4 W0.1 F0.25";
    private const string G73 = "G73 U5. W0 R3\nG73 P10 Q20 U0.4 W0.1 F0.25";

    /// <summary>Cortes do ciclo (linha 6) ou do resto do programa.</summary>
    private static List<Move> Cuts(ToolPath path, int cycleLine, bool cycle) =>
        path.Moves.Where(m => !m.IsRapid && (m.LineNumber == cycleLine) == cycle).ToList();

    private static bool IsChamfer(Move m, double leg) =>
        !m.IsArc && Math.Abs(Math.Abs(m.End.X - m.Start.X) - leg) < 1e-6 && Math.Abs(Math.Abs(m.End.Z - m.Start.Z) - leg) < 1e-6;

    private static void NoDiagnostics(ToolPath path) =>
        Assert.DoesNotContain(path.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

    [Fact]
    public void G71ComRaioDesbastaComORaioEOSobremetal()
    {
        ToolPath path = Run(Fanuc(G71, ",R1.0"), Dialect.Fanuc);
        NoDiagnostics(path);

        // Canto X40 Z-20, raio 1; U0.4 (0.2 no raio) e W0.1 deslocam o arco sem mudar o raio
        Move arc = Assert.Single(Cuts(path, 6, cycle: true), m => m.IsArc);
        Assert.Equal(1, arc.StartRadius, 6);
        Assert.Equal(19.2, arc.Start.X, 6);
        Assert.Equal(-19.9, arc.Start.Z, 6);
        Assert.Equal(20.2, arc.End.X, 6);
        Assert.Equal(-20.9, arc.End.Z, 6);

        // O acabamento continua com um arco só, na medida do desenho
        Move finish = Assert.Single(Cuts(path, 6, cycle: false), m => m.IsArc);
        Assert.Equal(19, finish.Start.X, 6);
        Assert.Equal(-21, finish.End.Z, 6);
    }

    [Fact]
    public void G71ComChanfroDesbastaComOChanfro()
    {
        ToolPath path = Run(Fanuc(G71, ",C1.0"), Dialect.Fanuc);
        NoDiagnostics(path);
        Assert.Single(Cuts(path, 6, cycle: true), m => IsChamfer(m, 1));
        Assert.Single(Cuts(path, 6, cycle: false), m => IsChamfer(m, 1));
    }

    [Fact]
    public void G71SemCantoContinuaComCantoVivo()
    {
        ToolPath path = Run(Fanuc(G71, ""), Dialect.Fanuc);
        Assert.DoesNotContain(path.Moves, m => m.IsArc);
    }

    [Fact]
    public void RaioMaiorQueAProfundidadeMudaOsPassesDoDesbaste()
    {
        // R6 atravessa vários níveis de 2 mm: cada passe para antes ou depois conforme o arco, nunca dentro do perfil
        ToolPath path = Run(Fanuc(G71, ",R6.0"), Dialect.Fanuc);
        NoDiagnostics(path);
        var center = new Point3(14.2, 0, -25.9); // centro do arco deslocado pelo sobremetal
        List<Move> passes = Cuts(path, 6, cycle: true).Where(m => !m.IsArc && Math.Abs(m.End.X - m.Start.X) < 1e-9 && m.End.Z is < -20 and > -25.8).ToList();
        Assert.NotEmpty(passes);
        Assert.All(passes, m => Assert.Equal(6, Math.Sqrt(Math.Pow(m.End.X - center.X, 2) + Math.Pow(m.End.Z - center.Z, 2)), 1));
    }

    [Theory]
    [InlineData(",R1.0")]
    [InlineData(",C1.0")]
    public void G73RepeteOCantoEmTodosOsPasses(string corner)
    {
        ToolPath path = Run(Fanuc(G73, corner), Dialect.Fanuc);
        NoDiagnostics(path);
        Assert.Equal(3, Cuts(path, 6, cycle: true).Count(m => m.IsArc || IsChamfer(m, 1)));
    }

    [Fact]
    public void G72ComRaioDesbastaComORaio()
    {
        ToolPath path = Run("""
            G21 G18 G40 G99
            G97 S1000 M03
            T0101
            G00 X52. Z2.
            G72 W2. R0.5
            G72 P10 Q20 U0.4 W0.1 F0.25
            N10 G00 Z-40.
            G01 X40. F0.1
            Z-20. ,R1.0
            X20.
            N20 Z2.
            G70 P10 Q20
            M30
            """, Dialect.Fanuc);
        NoDiagnostics(path);
        Assert.Single(Cuts(path, 6, cycle: true), m => m.IsArc);
        Assert.Single(Cuts(path, 6, cycle: false), m => m.IsArc);
    }

    [Fact]
    public void FuroComG71TambemSegueORaio()
    {
        ToolPath path = Run("""
            G21 G18 G40 G99
            G97 S1000 M03
            T0101
            G00 X18. Z2.
            G71 U1. R0.5
            G71 P10 Q20 U-0.4 W0.1 F0.25
            N10 G00 X40.
            G01 Z-20. F0.1
            X30. ,R1.0
            Z-40.
            N20 X18.
            G70 P10 Q20
            M30
            """, Dialect.Fanuc);
        NoDiagnostics(path);
        Move arc = Assert.Single(Cuts(path, 6, cycle: true), m => m.IsArc);
        Assert.Equal(14.8, arc.End.X, 6);
    }

    [Theory]
    [InlineData("RND=1", 1, 1, 0)]  // só desbaste
    [InlineData("RND=1", 5, 0, 1)]  // só acabamento
    [InlineData("RND=1", 9, 1, 1)]  // completo
    [InlineData("CHR=1", 1, 1, 0)]
    [InlineData("CHR=1", 5, 0, 1)]
    [InlineData("CHR=1", 9, 1, 1)]
    public void Cycle95UsaRndEChrNoDesbasteENoAcabamento(string corner, int vari, int rough, int finish)
    {
        ToolPath path = Run($"""
            G95 G97 S1000
            G0 X52 Z2
            CYCLE95("INICIO:FIM", 2, 0, 0, 0.2, 0.2, 0.1, 0.1, {vari}, , , 1)
            G0 X100 Z100
            M30
            INICIO:
            G1 X20 Z0
            Z-20
            X40 {corner}
            Z-40
            X52
            FIM:
            """, Dialect.Siemens);
        NoDiagnostics(path);

        // O canto termina no diâmetro 40 (raio 20, ou 20.2 com o sobremetal), subindo para o cilindro
        bool Corner(Move m) => (m.IsArc || IsChamfer(m, 1)) && m.End.X > 19.9 && m.End.X < 20.3 && m.End.X > m.Start.X;
        Assert.Equal(rough, Cuts(path, 3, cycle: true).Count(Corner));
        Assert.Equal(finish, Cuts(path, 3, cycle: false).Count(Corner));
    }

    [Fact]
    public void CantoMaiorQueARetaAvisaUmaVezSo()
    {
        ToolPath path = Run(Fanuc(G71, ",R30."), Dialect.Fanuc);
        Assert.Single(path.Diagnostics, d => d.Message.Contains("maior que as retas", StringComparison.Ordinal));
        Assert.DoesNotContain(path.Moves, m => m.IsArc);
    }

    [Fact]
    public void CantoNoUltimoBlocoDoPerfilContinuaAvisando()
    {
        ToolPath path = Run(Fanuc(G71, "").Replace("N20 X52.", "N20 X52. ,R1.0", StringComparison.Ordinal), Dialect.Fanuc);
        Assert.Single(path.Diagnostics, d => d.Message.Contains("só é aplicado entre duas retas", StringComparison.Ordinal));
    }
}
