using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Setup;
using CncStudio.Core.Tests.PecasTeste;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CODE-ROSCA-02: passo da rosca no movimento, corte em V e avisos do suporte de rosca.</summary>
public class CodeRosca02Tests
{
    private static readonly MachineSettings Lathe = new() { Machine = MachineKind.Lathe };

    private static ToolPath Run(string program, Dialect dialect = Dialect.Fanuc) =>
        MachineExecutor.Execute(GCodeParser.Parse(program, dialect), Lathe);

    // ───────── S1: passo no movimento ─────────

    [Theory]
    [InlineData("G97 S800\nG00 X34 Z5\nG76 P020060 Q50 R0.05\nG76 X28.16 Z-21.5 P920 Q322 F1.5", 4)]
    [InlineData("G97 S800\nG00 X34 Z5\nG92 X29 Z-20 F1.5", 3)]
    [InlineData("G97 S800\nG00 X29 Z5\nG32 Z-20 F1.5", 3)]
    public void PasseDeRoscaGuardaOPassoFanuc(string program, int line)
    {
        ToolPath path = Run(program);
        var threads = path.Moves.Where(m => m.LineNumber == line && m.Motion == MotionMode.Linear).ToList();
        Assert.NotEmpty(threads);
        Assert.All(threads, m => Assert.Equal(1.5, m.Lead, 9));
        Assert.All(path.Moves.Where(m => m.IsRapid), m => Assert.Equal(0, m.Lead));
    }

    [Theory]
    [InlineData("G97 S600\nG0 X19 Z5\nG33 Z-20 K1.5", 3)]
    [InlineData("G95 G97 S800\nG0 X24 Z5\nCYCLE97(1.5, , 0, -18, 20, 20, 3, 2, 0.92, 0.05, 30, 0, 6, 1, 3, 1)", 3)]
    public void PasseDeRoscaGuardaOPassoSiemens(string program, int line)
    {
        ToolPath path = Run(program, Dialect.Siemens);
        var threads = path.Moves.Where(m => m.LineNumber == line && m.Motion == MotionMode.Linear).ToList();
        Assert.NotEmpty(threads);
        Assert.All(threads, m => Assert.Equal(1.5, m.Lead, 9));
    }

    [Fact]
    public void TorneamentoNaoTemPasso()
    {
        ToolPath path = Run("G97 S800\nG00 X30 Z2\nG01 Z-20 F0.2\nG01 X34");
        Assert.All(path.Moves, m => Assert.Equal(0, m.Lead));
    }

    // ───────── S2: corte em V ─────────

    private const string ExternalM30 = "G97 S800\nG00 X34 Z5\nG76 P020060 Q50 R0.05\nG76 X28.16 Z-21.5 P920 Q322 F1.5";
    private const string InternalM30 = "G97 S800\nG00 X27 Z5\nG76 P020060 Q50 R0.05\nG76 X30 Z-15 P920 Q322 F1.5";

    private static readonly LatheToolShape.CutSpec ThreadExt = new(0.2, 0) { ThreadTooth = LatheToolShape.ThreadToothDepth };
    private static readonly LatheToolShape.CutSpec ThreadInt = ThreadExt with { ThreadInternal = true };

    private static TurningStock Simulate(string program, LatheToolShape.CutSpec cut, double minZ = -40, double radius = 15, double bore = 0, double? step = null)
    {
        ToolPath path = Run(program);
        var stock = new TurningStock(minZ, 0, radius, bore);
        var sim = new TurningSimulator(stock, path.Moves, _ => 0, _ => cut);
        if (step is { } s)
        {
            while (!sim.AdvanceToward(path.Moves.Count, s))
            {
            }
        }
        else
        {
            sim.RunToEnd();
        }

        return stock;
    }

    private static float At(TurningStock stock, ReadOnlySpan<float> profile, double z) =>
        profile[Math.Clamp((int)Math.Floor((z - stock.MinZ) / stock.SliceLength), 0, stock.Slices - 1)];

    [Fact]
    public void RoscaExternaTemDentesNoPasso()
    {
        TurningStock stock = Simulate(ExternalM30, ThreadExt);
        for (int k = 4; k <= 17; k++) // dentes em Z = 5 − 1,5·k (de −1 a −20,5)
        {
            double zg = 5 - (1.5 * k);
            Assert.InRange(At(stock, stock.Outer, zg), 14.08 - 1e-3, 14.08 + 0.06); // raiz Ø28,16
            Assert.Equal(15, At(stock, stock.Outer, zg - 0.75), 3);                // crista Ø30 intacta
            Assert.InRange(At(stock, stock.Outer, zg - 0.3), 14.08 + (0.3 * Math.Sqrt(3)) - 0.06, 14.08 + (0.3 * Math.Sqrt(3)) + 0.06); // flanco 60°
        }

        Assert.Equal(15, At(stock, stock.Outer, -23), 3); // depois do fim da rosca, nada
    }

    [Fact]
    public void RoscaInternaAbreOsDentesNoFuro()
    {
        TurningStock stock = Simulate(InternalM30, ThreadInt, radius: 25, bore: 14.19);
        for (int k = 4; k <= 13; k++)
        {
            double zg = 5 - (1.5 * k);
            Assert.InRange(At(stock, stock.Inner, zg), 15 - 0.06, 15 + 1e-3); // raiz Ø30
            Assert.Equal(14.19, At(stock, stock.Inner, zg - 0.75), 3);        // crista do furo intacta
        }
    }

    [Fact]
    public void PassoFinoNaBarraLongaFicaLiso()
    {
        TurningStock stock = Simulate(ExternalM30, ThreadExt, minZ: -600); // fatia 0,4 > passo/4
        Assert.True(stock.SliceLength * 4 > 1.5);
        Assert.InRange(At(stock, stock.Outer, -10.75), 14.08 - 1e-3, 14.08 + 0.01);
    }

    [Fact]
    public void FerramentaQueNaoEDeRoscaCortaLiso()
    {
        TurningStock stock = Simulate(ExternalM30, new LatheToolShape.CutSpec(0.2, 0));
        Assert.InRange(At(stock, stock.Outer, -10.75), 14.08 - 1e-3, 14.08 + 0.01);
    }

    [Fact]
    public void AosPoucosOuDeUmaVezDaOMesmo()
    {
        TurningStock once = Simulate(ExternalM30, ThreadExt), stepped = Simulate(ExternalM30, ThreadExt, step: 0.37);
        Assert.Equal(once.Outer.ToArray(), stepped.Outer.ToArray());
    }

    [Fact]
    public void CortaPeloTipoDaFerramenta()
    {
        var ext = new SetupTool { Number = 4, Kind = ToolKind.ThreadExternal };
        var inn = new SetupTool { Number = 5, Kind = ToolKind.ThreadInternal };
        Assert.Equal(LatheToolShape.ThreadToothDepth, LatheToolShape.CutOf(ext).ThreadTooth);
        Assert.False(LatheToolShape.CutOf(ext).ThreadInternal);
        Assert.True(LatheToolShape.CutOf(inn).ThreadInternal);
        Assert.Equal(0, LatheToolShape.CutOf(new SetupTool { Number = 1, Kind = ToolKind.TurnExternal }).ThreadTooth);
    }

    // ───────── S3: avisos ─────────

    private static TurningCheckResult Check(string program, SetupTool tool, Func<TurningStock> bar) =>
        TurningChecks.Run(Run(program).Moves, bar, _ => 0, _ => tool);

    private const string InternalM20 = "G97 S800\nG00 X17 Z5\nG76 P020060 Q50 R0.05\nG76 X20 Z-15 P920 Q300 F1.5";
    private const string InternalM26 = "G97 S800\nG00 X23 Z5\nG76 P020060 Q50 R0.05\nG76 X26 Z-15 P920 Q300 F1.5";

    [Fact]
    public void FuroMenorQueODminAvisa()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadInternal, HolderCode = "SNR0016Q16" };
        TurningCheckResult r = Check(InternalM20, tool, () => new TurningStock(-40, 0, 25, 9));
        var note = Assert.Single(r.Threads);
        Assert.Equal(4, note.Line);
        Assert.Equal("Furo Ø18 menor que o Dmin 20 da barra SNR0016Q16 (T0)", note.Text);
        Assert.Contains(r.Notes(), n => n.StartsWith("Furo Ø18 menor que o Dmin 20", StringComparison.Ordinal));
    }

    [Fact]
    public void FuroMaiorQueODminNaoAvisa()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadInternal, HolderCode = "SNR0016Q16" };
        TurningCheckResult r = Check(InternalM26, tool, () => new TurningStock(-40, 0, 25, 12));
        Assert.Empty(r.Threads);
        Assert.Empty(r.Holder);
    }

    [Fact]
    public void DminDigitadoMandaSobreALista()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadInternal, HolderCode = "SNR0016Q16", ThreadDmin = 26 };
        TurningCheckResult r = Check(InternalM26, tool, () => new TurningStock(-40, 0, 25, 12));
        Assert.Contains("Furo Ø24 menor que o Dmin 26", Assert.Single(r.Threads).Text);
    }

    [Fact]
    public void SemSuporteNaoConfereNada()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadInternal };
        TurningCheckResult r = Check(InternalM20, tool, () => new TurningStock(-40, 0, 25, 9));
        Assert.Empty(r.Threads);
        Assert.Empty(r.Holder);
    }

    [Fact]
    public void BarraEncostaNaParedeDoFuroEstreito()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadInternal, HolderCode = "SNR0016Q16" };
        TurningCheckResult r = Check(InternalM20, tool, () => new TurningStock(-40, 0, 25, 9));
        Assert.Contains(4, r.Holder);
    }

    [Fact]
    public void CabecaDoSuporteBateNoRessalto()
    {
        var tool = new SetupTool { Number = 1, Kind = ToolKind.ThreadExternal, HolderCode = "SER2525M16" };
        const string program = "G97 S800\nG00 X34 Z5\nG00 X40 Z-40\nG00 X34 Z-40\nG76 P020060 Q50 R0.05\nG76 X28.16 Z-55 P920 Q322 F1.5";
        // ressalto Ø40 até Z-38, rosca Ø30 de Z-38 a Z-60: a cabeça (para o lado da face) passa por cima do ressalto
        TurningStock Bar()
        {
            var stock = new TurningStock(-70, 0, 20);
            for (double z = -38; z >= -70; z -= stock.SliceLength / 2)
            {
                stock.Cut(z, 15, 0.01, 0);
            }

            return stock;
        }

        TurningCheckResult withShoulder = Check(program, tool, Bar);
        Assert.Contains(6, withShoulder.Holder);
        TurningCheckResult free = Check(program.Replace("Z-40", "Z-20", StringComparison.Ordinal).Replace("Z-55", "Z-35", StringComparison.Ordinal), tool, () => new TurningStock(-70, 0, 15));
        Assert.Empty(free.Holder);
    }

    // ───────── S4: T1 ─────────

    [Fact]
    public void T1RoscaM30TemDentesESemAvisoNovo()
    {
        string program = T1Part.Read("T1.nc");
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Lathe };
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        MachiningSetup setup = SetupBinding.ProgramFirst(null, MachineKind.Lathe, program, analysis.ToolPath.CuttingBounds);
        Assert.True(LatheToolShape.ThreadHolderKnown(setup.ToolOf(4))); // SUP SER2525M16 do cabeçalho
        MaterialSimulationParts parts = SimulationFactory.Create(analysis, setup, program);
        TurningCheckResult checks = TurningChecks.Run(analysis.ToolPath.Moves, () => SimulationFactory.LatheStock(parts.Stock, analysis.ToolPath), analysis.ToolDiameterOf, setup.ToolOf);
        Assert.Empty(checks.Threads);
        Assert.Empty(checks.Holder);

        var sim = (TurningSimulator)parts.Simulation;
        sim.RunToEnd();
        TurningStock stock = sim.Stock;
        Assert.InRange(At(stock, stock.Outer, -10), 14.08 - 1e-3, 14.08 + 0.06);   // dente em Z5 − 1,5·10
        Assert.InRange(At(stock, stock.Outer, -10.75), 15 - 0.06, 15 + 1e-3);      // crista
    }
}
