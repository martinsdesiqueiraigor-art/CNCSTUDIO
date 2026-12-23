using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>SIM-TORNO-01: ferramentas do programa, faceamento até o centro e face do bruto em "EM Z1".</summary>
public class SimTorno01Tests
{
    private static (TurningCheckResult Checks, TurningStock Bar) Run(string program, MachiningSetup? own = null, bool autoFilled = false, bool startUnknown = false)
    {
        MachineSettings settings = ProgramTools.WithProgram(own, program, autoFilled).ApplyTo(MachineSettings.Default) with { StartUnknown = startUnknown };
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = ProgramTools.ForSimulation(own, MachineKind.Lathe, program, a.ToolPath.CuttingBounds, autoFilled);
        MaterialSimulationParts parts = SimulationFactory.Create(a, setup, program);
        parts.Simulation.RunToEnd();
        return (TurningChecks.Run(a.ToolPath.Moves, () => SimulationFactory.LatheStock(parts.Stock, a.ToolPath), a.ToolDiameterOf, setup.ToolOf), parts.Bar!);
    }

    private static string Facing(string x, string face = "Z1", string tail = "") => $"""
        %
        O0001 (FACEAR)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        (BRUTO D50 X 60 EM {face})
        (FERRAMENTA T1 DESBASTE-EXTERNO DCMT11T308 R0.8 DIR REF PONTA SUP SDJCR2525M11)
        T0101
        G97 S1000 M3
        G00 X54. Z3.
        G00 X54. Z0.
        G01 X{x} Z0. F0.15
        G01 Z0.5
        G00 X54. Z0.5
        {tail}
        M30
        %
        """;

    private static double MaterialAbove(TurningStock bar, double z) => Enumerable.Range(0, bar.Slices)
        .Where(i => bar.SliceCenter(i) > z).Sum(i => Math.Max(0, bar.Outer[i] - bar.Inner[i]));

    // ── faceamento até o centro ──

    [Theory]
    [InlineData("0.", false)]
    [InlineData("0.", true)]
    [InlineData("-1.6", false)]
    [InlineData("-1.6", true)]
    public void FacearAteOCentroNaoDeixaTocoNemAlarme(string x, bool startUnknown)
    {
        (TurningCheckResult checks, TurningStock bar) = Run(Facing(x), startUnknown: startUnknown);

        Assert.Equal(1, bar.MaxZ, 6);
        Assert.Equal(0, MaterialAbove(bar, 0.05), 3);
        Assert.Equal(25, bar.Outer[(int)((-10 - bar.MinZ) / bar.SliceLength)], 3); // o Ø50 atrás da face continua inteiro
        Assert.Equal(0, bar.Inner[(int)((-10 - bar.MinZ) / bar.SliceLength)], 3);
        Assert.Empty(checks.Notes());
    }

    [Theory]
    [InlineData("0.")]
    [InlineData("-1.6")]
    public void FacearSemCadastroDaFerramentaTambemTiraOSobremetal(string x)
    {
        string program = string.Join('\n', Facing(x).Split('\n').Where(l => !l.Contains("FERRAMENTA", StringComparison.Ordinal)));
        (TurningCheckResult checks, TurningStock bar) = Run(program);
        Assert.Equal(0, MaterialAbove(bar, 0.05), 3);
        Assert.Empty(checks.Rapids);
    }

    [Fact]
    public void FacearOFundoDoFuroNaoTiraAPecaDaFrente()
    {
        var bar = new TurningStock(-40, 0, 20, 8);
        bar.Cut(-3, 0, 0.01, 10);
        double before = MaterialAbove(bar, -3);
        Assert.False(bar.DropFaced(-3, 5));
        Assert.Equal(before, MaterialAbove(bar, -3), 6);
    }

    [Fact]
    public void FacearSemChegarAoCentroDeixaOMiolo()
    {
        (_, TurningStock bar) = Run(Facing("10."));
        Assert.InRange(bar.Outer[(int)((0.5 - bar.MinZ) / bar.SliceLength)], 5, 5.6);
    }

    [Fact]
    public void RapidoQueEntraNoMaterialContinuaAvisando()
    {
        (TurningCheckResult checks, _) = Run(Facing("0.", tail: "G00 X40. Z-5."));
        Assert.NotEmpty(checks.Rapids);
    }

    [Fact]
    public void SeparacaoComPecaAlemDaPastilhaNaoSome()
    {
        var bar = new TurningStock(-40, 0, 10);
        bar.CutInsert(-30, 0, [(0, 0), (20, 0), (20, 5), (0, 5)], external: true);
        Assert.False(bar.DropFaced(-30, 5));
        Assert.True(MaterialAbove(bar, -20) > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void T1ComSobremetalNaFaceNaoDaAlarme(bool startUnknown) =>
        Assert.Empty(Run(T1Part.Read("T1.nc"), startUnknown: startUnknown).Checks.Notes());

    // ── EM Z1 ──

    [Theory]
    [InlineData("(BRUTO D50 X 90 EM Z1)", 1)]
    [InlineData("(BRUTO D50 X D20 X 90 EM Z2.5)", 2.5)]
    [InlineData("(BRUTO D50 X 90 EM Z-1)", -1)]
    [InlineData("(BRUTO D50 X 90)", 0)]
    public void FaceDaBarraVemDoComentario(string comment, double face)
    {
        SetupStock read = ProgramStock.Read(comment, MachineKind.Lathe, Bounds3.Empty)!;
        Assert.Equal((face, 90.0), (read.Top, read.Height));
    }

    [Fact]
    public void FaceDoProgramaValeSobreAMesmaBarraGuardadaEmOutroZ()
    {
        SetupStock Bar(bool? other) => new() { Kind = SetupStockKind.Round, Diameter = 50, Height = 90, Z = -90, OverridesProgram = other };
        const string program = "(BRUTO D50 X 90 EM Z1)\n";
        Assert.Equal(1, SetupBinding.ProgramFirst(new MachiningSetup { Stock = Bar(null) }, MachineKind.Lathe, program, Bounds3.Empty).Stock!.Top);
        Assert.Equal(0, SetupBinding.ProgramFirst(new MachiningSetup { Stock = Bar(true) }, MachineKind.Lathe, program, Bounds3.Empty).Stock!.Top); // "Outro bruto"
    }

    [Fact]
    public void ValidarDaT1SimulaASobraDaFaceSemAlarme()
    {
        TurningCheckResult checks = LatheJobValidation.ShapeChecks(T1Part.Read("T1.nc"))!;
        Assert.Empty(checks.Notes());
        // rápido em Z0,5 dentro do sobremetal: só aparece com a face em Z1
        Assert.NotEmpty(LatheJobValidation.ShapeChecks(Facing("0.").Replace("G00 X54. Z0.\n", "G00 X54. Z0.5\nG00 X30.\nG00 X54.\nG00 Z0.\n"))!.Rapids);
    }

    // ── ferramentas do programa ──

    // As "minhas ferramentas" ou o banco têm rosca no 4 e bedame no 3; no programa T3 e T4 são brocas (o caso do T1-assist)
    private const string Drills = """
        %
        O0002 (BROCAS)
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        G21 G18 G40 G97 G99
        (BRUTO D50 X 60 EM Z0)
        (FERRAMENTA T3 BROCA D6 CORTE12 A90)
        (FERRAMENTA T4 BROCA D12 CORTE120 A118)
        T0404
        G97 S800 M3
        G00 X0. Z3.
        G01 Z-30. F0.1
        G00 Z3.
        G00 X60. Z50.
        M30
        %
        """;

    private static MachiningSetup Other() => new()
    {
        Tools =
        [
            new SetupTool { Kind = ToolKind.PartExternal, Number = 3, InsertWidth = 3 },
            new SetupTool { Kind = ToolKind.ThreadExternal, Number = 4, HolderCode = "SER2525M16", IsoCode = "16ER" },
        ],
    };

    [Fact]
    public void ListaPreenchidaSozinhaPerdeParaOCabecalho()
    {
        Assert.NotEmpty(Run(Drills, Other()).Checks.Holder); // o defeito: a broca simulada como rosca acusa o suporte

        (TurningCheckResult checks, TurningStock bar) = Run(Drills, Other(), autoFilled: true);
        Assert.Empty(checks.Notes());
        Assert.Equal(6, bar.Inner[(int)((-10 - bar.MinZ) / bar.SliceLength)], 3);
    }

    [Fact]
    public void SetupSalvoContinuaMandandoEADiferencaAparece()
    {
        MachiningSetup saved = Other();
        MachiningSetup sim = ProgramTools.ForSimulation(saved, MachineKind.Lathe, Drills, Bounds3.Empty);
        Assert.Equal(ToolKind.ThreadExternal, sim.ToolOf(4)!.Kind);
        Assert.Equal([3, 4], ProgramTools.Differences(saved, Drills));

        // "Usar ferramentas do programa": troca as diferentes e o aviso some
        MachiningSetup adopted = ProgramTools.WithProgram(saved, Drills, autoFilled: true);
        Assert.Equal((ToolKind.Drill, 12.0), (adopted.ToolOf(4)!.Kind, adopted.ToolOf(4)!.Diameter));
        Assert.Empty(ProgramTools.Differences(adopted, Drills));
        Assert.Equal(ToolKind.ThreadExternal, saved.ToolOf(4)!.Kind); // o original não muda
    }

    [Fact]
    public void BrocaDoCabecalhoEntraEFicaReservadaDoBanco()
    {
        Assert.Equal(ToolKind.Drill, ProgramTools.ForSimulation(null, MachineKind.Lathe, Drills, Bounds3.Empty).ToolOf(4)!.Kind);
        Assert.Equal([3, 4], ProgramTools.Declared(Drills).Order());
        Assert.Empty(ProgramTools.Declared("G00 X0\n"));
    }

    [Fact]
    public void ProprioCabecalhoSalvoNoSetupNaoVirouDiferenca()
    {
        string t1 = T1Part.Read("T1.nc");
        Assert.Empty(ProgramTools.Differences(ProgramTools.WithProgram(null, t1, autoFilled: true), t1));
        Assert.Empty(ProgramTools.Differences(null, t1));
    }

    [Fact]
    public void FerramentaIgualPreenchidaSozinhaFicaComAsMedidasDela()
    {
        var mine = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.Drill, Number = 4, Diameter = 12, CuttingLength = 77 }] };
        Assert.Equal(77, ProgramTools.WithProgram(mine, Drills, autoFilled: true).ToolOf(4)!.CuttingLength);
    }
}
