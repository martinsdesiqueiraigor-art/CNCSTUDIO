using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>CODE-TORNO-01: simulador do torno pela forma da pastilha.</summary>
public class CodeTorno01Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>VCMT 35° (suporte SVJCR, κ 93°): torneia Ø40 até Z-10 e mergulha a 90° até Ø20; a aresta de trás sobe a ~52° e corta o Ø40 atrás.</summary>
    internal const string VcmtPlunge = """
        %
        O9001 (TESTE ARESTA DE TRAS)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        G54
        (BRUTO D44 X 40 EM Z0)
        (FERRAMENTA T2 DESBASTE-EXTERNO VCMT160404 R0.4 DIR REF PONTA SUP SVJCR2525M16)
        G00 X60. Z5.
        T0202
        G96 S200 M3
        G00 X40. Z2.
        G01 Z-10. F0.2
        G01 X20.
        G01 Z-20.
        G00 X60.
        Z5.
        M30
        %
        """;

    internal static (TurningSimulator Sim, TurningStock Bar, ProgramAnalysis Analysis) Simulate(string program, bool withInsert)
    {
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        TurningStock bar = SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath);
        var sim = new TurningSimulator(bar, analysis.ToolPath.Moves, analysis.ToolDiameterOf, t => LatheToolShape.CutOf(setup.ToolOf(t)),
            withInsert ? t => LatheToolShape.CuttingInsert(setup.ToolOf(t)) : null);
        sim.RunToEnd();
        return (sim, bar, analysis);
    }

    private static int SliceAt(TurningStock bar, double z) => (int)((z - bar.MinZ) / bar.SliceLength);

    [Fact]
    public void T1_pela_pastilha_fica_igual_a_de_hoje()
    {
        string program = T1Part.Read("T1.nc");
        var (_, before, _) = Simulate(program, withInsert: false);
        var (sim, after, _) = Simulate(program, withInsert: true);
        double worst = 0;
        for (int i = 0; i < before.Slices; i++)
        {
            worst = Math.Max(worst, Math.Max(Math.Abs(before.Outer[i] - after.Outer[i]), Math.Abs(before.Inner[i] - after.Inner[i])));
        }

        output.WriteLine($"maior diferença por fatia: {worst:0.####} mm");
        Assert.Empty(sim.RapidCollisions);
        Assert.True(worst <= 0.01, $"a pastilha mudou a T1 em {worst:0.###} mm");
    }

    [Fact]
    public void A_fabrica_do_simulador_corta_pela_pastilha()
    {
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(VcmtPlunge, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, VcmtPlunge, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, VcmtPlunge);
        parts.Simulation.RunToEnd();
        TurningStock bar = parts.Bar!;
        Assert.True(bar.Outer[SliceAt(bar, -6)] < 19.5f);
    }

    [Fact]
    public void Mergulho_a_90_com_VCMT_corta_com_a_aresta_de_tras()
    {
        var (_, before, _) = Simulate(VcmtPlunge, withInsert: false);
        var (_, after, _) = Simulate(VcmtPlunge, withInsert: true);
        // atrás do mergulho a aresta de trás (52°) desce o Ø40: em Z-6, r ≈ 10 + 4 × tan 52° ≈ 15,1
        int i = SliceAt(after, -6);
        output.WriteLine($"Z-6: pela ponta r{before.Outer[i]:0.###}, pela pastilha r{after.Outer[i]:0.###}");
        Assert.Equal(20, before.Outer[i], 2);
        Assert.InRange(after.Outer[i], 14.8f, 15.5f);
        // longe dela (Z-1), o Ø40 continua
        Assert.Equal(20, after.Outer[SliceAt(after, -1)], 2);
    }

    [Fact]
    public void Ferramenta_sem_cadastro_corta_pela_ponta()
    {
        Assert.Null(LatheToolShape.CuttingInsert(null));
        Assert.Null(LatheToolShape.CuttingInsert(new SetupTool { Number = 3, Kind = ToolKind.PartExternal, InsertWidth = 3 }));
    }

    [Fact]
    public void Tempo_da_T1_pela_pastilha()
    {
        string program = T1Part.Read("T1.nc");
        Simulate(program, false);
        Simulate(program, true); // aquece
        var w = System.Diagnostics.Stopwatch.StartNew();
        Simulate(program, false);
        double plain = w.Elapsed.TotalMilliseconds;
        w.Restart();
        Simulate(program, true);
        double insert = w.Elapsed.TotalMilliseconds;
        output.WriteLine($"T1: ponta {plain:0} ms, pastilha {insert:0} ms ({insert / plain:0.00}×)");
    }

    /// <summary>Barra de mandrilar Ø16 (cadastro do cabeçalho) entrando num furo Ø12 já feito: a barra encosta na parede.</summary>
    internal const string BoringBarInSmallBore = """
        %
        O9002 (TESTE SUPORTE)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        G54
        (BRUTO D50 X D12 X 40 EM Z0)
        (FERRAMENTA T7 DESBASTE-INTERNO R0.4 DIR REF PONTA SUP S16Q-SCLCR09)
        G00 X80. Z5.
        T0707
        G96 S150 M3
        G00 X14. Z2.
        G01 Z-20. F0.1
        G00 X12.
        Z5.
        G00 X80.
        M30
        %
        """;

    internal static TurningCheckResult Check(string program)
    {
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        return TurningChecks.Run(analysis.ToolPath.Moves, () => SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath), analysis.ToolDiameterOf, setup.ToolOf);
    }

    [Fact]
    public void T1_sem_aviso_de_forma()
    {
        TurningCheckResult r = Check(T1Part.Read("T1.nc"));
        foreach (string n in r.Notes())
        {
            output.WriteLine(n);
        }

        Assert.Empty(r.Rapids);
        Assert.Empty(r.BackEdge);
        Assert.DoesNotContain(r.NoShape, t => t is 1 or 2 or 3 or 4 or 7 or 8 or 9);
        // a T7 era barra Ø16 (S16Q) no pré-furo Ø12 e avisava suporte; Igor (10/12) escolheu a barra Ø8 (S08H-SCLCR06): sem aviso
        Assert.Empty(r.Holder);
    }

    [Fact]
    public void Mergulho_com_VCMT_avisa_aresta_de_tras_na_linha_do_mergulho()
    {
        TurningCheckResult r = Check(VcmtPlunge);
        output.WriteLine(string.Join(" | ", r.Notes()));
        Assert.Equal([13], r.BackEdge); // G01 X20. (linha 13 do texto)
        Assert.Empty(r.Holder);
    }

    [Fact]
    public void Barra_grossa_em_furo_pequeno_avisa_suporte()
    {
        TurningCheckResult r = Check(BoringBarInSmallBore);
        output.WriteLine(string.Join(" | ", r.Notes()));
        Assert.Contains(13, r.Holder); // G01 Z-20.
    }

    [Fact]
    public void Validar_do_CAM_mostra_suporte_e_aresta()
    {
        Cam.LatheJob job = Cam.LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        TurningCheckResult shape = Cam.LatheJobValidation.ShapeChecks(T1Part.Read("T1.nc"))!;
        IReadOnlyList<Cam.LatheCheckItem> items = Cam.LatheJobValidation.Check(job, 4000, T1Part.Bank(), shape.Rapids, shape);
        Assert.Contains(items, i => i is { State: Cam.LatheCheckState.Ok, Text: "Pastilha: não corta além do caminho da ponta (simulação)" });
        Assert.Contains(items, i => i.Text.StartsWith("Suporte", StringComparison.Ordinal));
        Assert.Equal(shape.Rapids, Cam.LatheJobValidation.RapidsInStock(T1Part.Read("T1.nc")));
    }

    [Fact]
    public void Notas_do_console()
    {
        var r = new TurningCheckResult([27], [13, 14], [], [5]);
        Assert.Equal(
            ["G00 no material: 1 (linha 27)", "Pastilha corta além do caminho da ponta (aresta de trás): linhas 13, 14", "Forma não conferida (sem cadastro da ferramenta): T5"],
            r.Notes());
    }

    [Theory]
    [InlineData("S16Q-SCLCR09", 16.0)]
    [InlineData("S08H-SCLCR06", 8.0)]
    [InlineData("A10K-SCLCR06", 10.0)]
    [InlineData("SDJCR2525M11", null)]
    [InlineData("", null)]
    public void Barra_pelo_codigo(string code, double? diameter) => Assert.Equal(diameter, InsertIso.BoringBarDiameter(code));

    [Fact]
    public void Desenho_da_barra_usa_o_diametro_do_codigo()
    {
        LatheToolShape.HolderPart Bar(string code) =>
            Assert.Single(LatheToolShape.Of(new SetupTool { Kind = ToolKind.TurnInternal, IsoCode = "CCMT060204", HolderCode = code }).Holders);
        LatheToolShape.HolderPart small = Bar("S08H-SCLCR06"), big = Bar("S16Q-SCLCR09");
        Assert.Equal(8, small.Polygon.Max(p => p.X) - small.Polygon.Min(p => p.X), 6);
        Assert.Equal(16, big.Polygon.Max(p => p.X) - big.Polygon.Min(p => p.X), 6);
        // eixo da barra Ø8 a ~6 mm da ponta (f de catálogo do S08H-SCLCR06)
        Assert.InRange(-(small.Polygon.Max(p => p.X) + small.Polygon.Min(p => p.X)) / 2, 5.5, 6.5);
    }
}
