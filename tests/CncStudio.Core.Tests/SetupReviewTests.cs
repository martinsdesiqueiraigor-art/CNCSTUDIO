using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Trajectory;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>SETUP-DESK-01 S5: faixa Conferência do Setup de Usinagem e cabeçalho escrito de volta nas peças F1 e T1.</summary>
public class SetupReviewTests
{
    // barra Ø50 × 90 com a face em Z1 (a do T1): vai de Z-89 até Z1
    private static SetupStock Bar() => new() { Kind = SetupStockKind.Round, Axis = SetupAxis.Z, Diameter = 50, Height = 90, Z = -89 };

    private static SetupFixture Chuck(double opening = 50, double? grip = 15) => new()
    {
        Kind = SetupFixtureKind.ThreeJawChuck, Width = 160, Depth = 160, Height = 60, JawOpening = opening, JawThickness = 20, GripLength = grip,
    };

    // um corte (G01) da linha 10 entre os dois pontos
    private static Move[] Cut(double minZ, double maxZ = 0, double minY = 0, double maxY = 0) =>
        [new Move(new Point3(0, minY, minZ), new Point3(10, maxY, maxZ), MotionMode.Linear, 10, 100)];

    [Fact]
    public void TornoBarraCabeECorteLongeDaCastanha()
    {
        IReadOnlyList<SetupCheck> checks = SetupReview.Check(Bar(), Chuck(), Cut(-70), MachineKind.Lathe);
        Assert.Equal(2, checks.Count);
        Assert.Equal(new SetupCheck(SetupCheckLevel.Ok, "Barra Ø50 cabe na placa Ø160"), checks[0]);
        Assert.Equal(new SetupCheck(SetupCheckLevel.Ok, "Corte em Z-70: 4 mm da castanha"), checks[1]); // castanha até Z-74
    }

    [Theory]
    [InlineData(-73, SetupCheckLevel.Warning, "Corte em Z-73: só 1 mm da castanha (mínimo 2, linha 10)")]
    [InlineData(-80, SetupCheckLevel.Problem, "Corte em Z-80: entra 6 mm na castanha (linha 10)")]
    public void TornoCortePertoOuDentroDaCastanha(double minZ, SetupCheckLevel level, string text) =>
        Assert.Equal(new SetupCheck(level, text), SetupReview.Check(Bar(), Chuck(), Cut(minZ), MachineKind.Lathe)[1]);

    [Fact]
    public void TornoPresoVazioUsaAMesmaEstimativaDoDesenho()
    {
        Assert.Equal(16.2, SetupReview.LatheGrip(Chuck(grip: null), 90), 6); // 18% de 90
        Assert.Equal(25, SetupReview.LatheGrip(Chuck(grip: null), 400));
        Assert.Equal(5, SetupReview.LatheGrip(Chuck(grip: null), 10));
        Assert.Equal(15, SetupReview.LatheGrip(Chuck(grip: 15), 90));
        Assert.Equal("Corte em Z-70: 2,8 mm da castanha", SetupReview.Check(Bar(), Chuck(grip: null), Cut(-70), MachineKind.Lathe)[1].Text);
    }

    [Theory]
    [InlineData(40, SetupCheckLevel.Problem, "Castanhas fechadas em Ø40: barra Ø50 não entra")]
    [InlineData(60, SetupCheckLevel.Warning, "Castanhas abertas em Ø60, maior que barra Ø50: não prendem")]
    [InlineData(50.4, SetupCheckLevel.Ok, "Barra Ø50 cabe na placa Ø160")]
    public void TornoAberturaDasCastanhas(double opening, SetupCheckLevel level, string text) =>
        Assert.Equal(new SetupCheck(level, text), SetupReview.Check(Bar(), Chuck(opening), [], MachineKind.Lathe).Single());

    [Fact]
    public void TornoBarraMaiorQueAPlaca()
    {
        SetupStock big = Bar();
        big.Diameter = 200;
        Assert.Equal(new SetupCheck(SetupCheckLevel.Problem, "Barra Ø200 maior que a placa Ø160"), SetupReview.Check(big, Chuck(200), [], MachineKind.Lathe)[0]);
    }

    [Fact]
    public void SemBrutoOuSemFixacaoAvisaQueNaoConfere()
    {
        Assert.Equal(SetupCheckLevel.Warning, SetupReview.Check(null, Chuck(), Cut(-10), MachineKind.Lathe).Single().Level);
        Assert.Equal("Sem placa: nada a conferir na fixação", SetupReview.Check(Bar(), null, Cut(-10), MachineKind.Lathe).Single().Text);
        Assert.Equal("Sem fixação: nada a conferir na fixação", SetupReview.Check(Bar(), null, Cut(-10), MachineKind.Mill).Single().Text);
    }

    // bloco 124 × 94 × 42 com o topo em Z2 (o da F1) numa morsa 160 × 150 × 40 centrada nele: mordente de 12 até Z-28
    private static SetupStock Block() => new() { Kind = SetupStockKind.Prism, X = -62, Y = -47, Z = -40, Width = 124, Depth = 94, Height = 42 };

    private static SetupFixture Vise(double opening = 94, double rotation = 0) => new()
    {
        Kind = SetupFixtureKind.Vise, X = -80, Y = -75, Z = -80, Width = 160, Depth = 150, Height = 40, JawOpening = opening, JawThickness = 12, Rotation = rotation,
    };

    [Fact]
    public void FresaMorsaPrendeOBrutoEOCorteFicaAcimaDoMordente()
    {
        IReadOnlyList<SetupCheck> checks = SetupReview.Check(Block(), Vise(), Cut(-12, 0, -40, 40), MachineKind.Mill);
        Assert.Equal(
            [
                new SetupCheck(SetupCheckLevel.Ok, "Bruto cabe na morsa (abertura 94)"),
                new SetupCheck(SetupCheckLevel.Ok, "Bruto 30 mm acima do mordente"),
                new SetupCheck(SetupCheckLevel.Ok, "Corte em Z-12: 16 mm acima do mordente"),
            ], checks);
    }

    [Fact]
    public void FresaMorsaAberturaECorteAbaixoDoMordente()
    {
        Assert.Equal(new SetupCheck(SetupCheckLevel.Problem, "Bruto (Y 94) maior que a abertura 80"), SetupReview.Check(Block(), Vise(80), [], MachineKind.Mill)[0]);
        Assert.Equal(new SetupCheck(SetupCheckLevel.Warning, "Abertura 120 maior que o bruto (Y 94): não prende"), SetupReview.Check(Block(), Vise(120), [], MachineKind.Mill)[0]);
        Assert.Equal("Morsa girada: a abertura não é conferida", SetupReview.Check(Block(), Vise(rotation: 90), [], MachineKind.Mill)[0].Text);

        // entre os mordentes (|Y| ≤ 47) é aviso; passando por fora deles é problema
        Assert.Equal(new SetupCheck(SetupCheckLevel.Ok, "Abaixo do mordente, o corte fica entre os mordentes"),
            SetupReview.Check(Block(), Vise(), Cut(-30, 0, -40, 40), MachineKind.Mill)[2]);
        Assert.Equal(new SetupCheck(SetupCheckLevel.Problem, "Corte em Z-30 fora da abertura, 2 mm abaixo do mordente (linha 10)"),
            SetupReview.Check(Block(), Vise(), Cut(-30, 0, -55, 40), MachineKind.Mill)[2]);

        // furo passante: passa do fundo do bruto (Z-40) e avisa o apoio
        Assert.Equal(new SetupCheck(SetupCheckLevel.Warning, "Corte em Z-43,7 passa 3,7 mm do fundo do bruto (linha 10): confira o apoio"),
            SetupReview.Check(Block(), Vise(), Cut(-43.7, 0, -10, 10), MachineKind.Mill)[3]);
    }

    [Fact]
    public void T1DoProgramaNaPlacaDoCamPassaNaConferencia()
    {
        string program = T1Part.Read("T1.nc");
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc);
        SetupStock bar = ProgramStock.Read(program, MachineKind.Lathe, a.ToolPath.CuttingBounds)!;
        IReadOnlyList<SetupCheck> checks = SetupReview.Check(bar, Chuck(grip: 13), a.ToolPath.Moves, MachineKind.Lathe);
        Assert.Equal(SetupCheckLevel.Ok, checks[0].Level);
        Assert.Equal(SetupCheckLevel.Ok, checks[1].Level);
        Assert.StartsWith("Corte em Z-", checks[1].Text, StringComparison.Ordinal);
    }

    // ── O cabeçalho que o Setup escreve volta igual pelo leitor (F1 e T1, ida e volta) ──

    [Theory]
    [InlineData("F1")]
    [InlineData("T1")]
    public void CabecalhoDaPecaDeTesteIdaEVolta(string part)
    {
        bool lathe = part == "T1";
        string program = lathe ? T1Part.Read("T1.nc") : F1Part.Read("F1.nc");
        MachineKind machine = lathe ? MachineKind.Lathe : MachineKind.Mill;
        var setup = new MachiningSetup
        {
            Stock = ProgramStock.Read(program, machine, Bounds3.Empty),
            Tools = ProgramSetupHeader.Detect(program, []).Select(t => t.Tool).OfType<SetupTool>().ToList(),
        };
        Assert.NotNull(setup.Stock);
        // F1: a FRESA-V (T5) não tem tipo no setup; o Setup pede o tipo antes de gravar, então ela não entra aqui
        Assert.Equal(lathe ? 9 : 5, setup.Tools.Count);

        string written = ProgramSetupHeader.Write(program, setup, machine, siemens: false);
        SetupStock stock = ProgramStock.Read(written, machine, Bounds3.Empty)!;
        Assert.True(SetupBinding.SameShape(setup.Stock!, stock));
        Assert.Equal((setup.Stock!.X, setup.Stock.Y, setup.Stock.Z), (stock.X, stock.Y, stock.Z));

        List<SetupTool> again = ProgramSetupHeader.Detect(written, []).Select(t => t.Tool).OfType<SetupTool>().ToList();
        Assert.Equal(setup.Tools.Count, again.Count);
        for (int i = 0; i < again.Count; i++)
        {
            SetupTool a = setup.Tools[i], b = again[i];
            Assert.Equal((a.Kind, a.Number, a.IsoCode, a.HolderCode), (b.Kind, b.Number, b.IsoCode, b.HolderCode));
            Assert.Equal((a.Diameter, a.CornerRadius, a.TipAngle, a.InsertWidth, a.CuttingLength), (b.Diameter, b.CornerRadius, b.TipAngle, b.InsertWidth, b.CuttingLength));
        }

        // escrever de novo não muda nada (o cabeçalho é trocado, não duplicado)
        Assert.Equal(written, ProgramSetupHeader.Write(written, setup, machine, siemens: false));
    }

    [Fact]
    public void GravarSemMudarGuardaAsLinhasDoCamComoEstavam()
    {
        string program = T1Part.Read("T1.nc");
        var setup = new MachiningSetup
        {
            Stock = ProgramStock.Read(program, MachineKind.Lathe, Bounds3.Empty),
            Tools = ProgramSetupHeader.Detect(program, []).Select(t => t.Tool).OfType<SetupTool>().ToList(),
        };
        string written = ProgramSetupHeader.Write(program, setup, MachineKind.Lathe, siemens: false);
        string[] before = program.Split('\n'), after = written.Split('\n');

        // DIR, REF PONTA e SUP do CAM continuam: só entra a marca do setup
        Assert.Equal(before.Length + 1, after.Length);
        Assert.Empty(before.Except(after));
        Assert.Equal(["(" + ProgramSetupHeader.Marker + ")"], after.Except(before));

        // mudou só o raio da T1: só a linha dela é trocada
        setup.Tools[0].CornerRadius = 0.4;
        string changed = ProgramSetupHeader.Write(program, setup, MachineKind.Lathe, siemens: false);
        Assert.Equal(["(FERRAMENTA T1 DESBASTE-EXTERNO DCMT11T308 R0.8 DIR REF PONTA SUP SDJCR2525M11 F1)"], program.Split('\n').Except(changed.Split('\n')));
        Assert.Contains("(FERRAMENTA T1 DESBASTE-EXTERNO DCMT11T308 R0.4 SUP SDJCR2525M11)", changed, StringComparison.Ordinal);
    }
}
