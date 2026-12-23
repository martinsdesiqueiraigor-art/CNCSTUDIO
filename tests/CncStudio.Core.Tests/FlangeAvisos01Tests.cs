using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>FLANGE-AVISOS-01: aviso de G00 abaixo de Z0 só onde ainda há material, e comprimento de corte contra a parede.</summary>
public class FlangeAvisos01Tests
{
    private static readonly BankTool D16 = new(1) { Name = "F1 Topo D16", Type = BankToolType.EndMill, Diameter = 16, CuttingLength = 20, Rpm = 3000, FeedXY = 1000, FeedZ = 300 };

    private static ToolBank Bank(BankTool? tool = null) => new("armario", "Armário", ToolBankMachine.Mill) { Tools = [tool ?? D16] };

    /// <summary>
    /// Como o lado 1 da flange do Igor: bruto Ø120 × 28, rebaixo até Z-16 em volta do cubo, furo central de Z0 a Z-27 e contorno externo
    /// Ø100 de Z-16 a Z-27, tudo com a T2 Ø16 de 20 mm de corte.
    /// </summary>
    private static CamJob Flange(BankTool? tool = null)
    {
        tool ??= D16;
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top), Fixture = new JobFixture("morsa") };
        job.Contours.Add(Contour.Circle(new Point2(0, 0), 50));
        job.Contours.Add(Contour.Circle(new Point2(0, 0), 38));
        job.Contours.Add(Contour.Circle(new Point2(0, 0), 15));
        job.PartHeight = 28;
        job.SetStock(null, new JobStockShape(StockShapeKind.Cylinder) { Diameter = 120, Length = 28 });
        CamOperationSpec Op(JobOpKind kind, ContourSide side, int contour, double top, double bottom, double step) =>
            ToolBankPick.Apply(CamJobInfo.NewOperation(kind, side, contour), tool, 2) with { MissingFields = [], Levels = new CamLevels(25, top + 2, top, bottom, step) };
        job.Operations.Add(Op(JobOpKind.Contour, ContourSide.Outside, 1, 0, -16, 4)); // em volta do cubo
        job.Operations.Add(Op(JobOpKind.Contour, ContourSide.Outside, 0, 0, -16, 4)); // o resto até a borda do bruto
        job.Operations.Add(Op(JobOpKind.Contour, ContourSide.Inside, 2, 0, -27, 5));
        job.Operations.Add(Op(JobOpKind.Contour, ContourSide.Outside, 0, -16, -27, 3));
        return job;
    }

    private static int[] LowRapids(string program, MachineSettings? settings = null) =>
        [.. ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings ?? MachineSettings.Default).Diagnostics
            .Where(d => d.Message == MachineExecutor.RapidBelowZeroMessage).Select(d => d.LineNumber)];

    private static string Program(CamJob job)
    {
        JobBuild build = CamJobBuilder.Build(job, null, Bank());
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return build.Program;
    }

    // ── S1: G00 abaixo de Z0 ──

    [Fact]
    public void Flange_com_o_rebaixo_antes_nao_avisa() => Assert.Empty(LowRapids(Program(Flange())));

    [Fact]
    public void Flange_com_a_volta_por_dentro_do_cubo_avisa()
    {
        // mesma peça, com a volta ao começo desviada para X-30: ali o cubo Ø76 ainda está inteiro
        string program = Program(Flange()).Replace("\r", "").Replace("G0 Z-14.\nY-3.\n", "G0 Z-14.\nX-30. Y-3.\nX-61.\n");
        string[] lines = program.Split('\n');

        int[] warned = LowRapids(program);
        Assert.Equal(6, warned.Length);
        Assert.All(warned, l => Assert.Contains(lines[l - 1], new[] { "X-30. Y-3.", "X-61." }));
    }

    // rasgo em Y0 de X-50 a X50, Ø10, até Z-6; depois G00 em Z-4
    private const string Slot = """
        O1
        (GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)
        (BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)
        (FERRAMENTA T1 TOPO D10 CORTE30)
        T1 M6
        G90 G0 X-60. Y0. Z5.
        G1 Z-6. F300.
        X60. F800.
        G0 Z-4.
        G0 X-59.
        """;

    [Fact]
    public void Volta_por_dentro_do_rasgo_nao_avisa() => Assert.Empty(LowRapids(Slot));

    [Theory]
    [InlineData("G0 X-59.", "G0 X-59. Y1.")] // sai do rasgo: a parede fica a 5 mm do centro
    [InlineData("G0 Z-4.", "G0 Z-7.")] // mais fundo que o rasgo
    [InlineData("G1 Z-6. F300.", "G1 Z-3. F300.")] // sobrou material no fundo
    public void G00_que_bate_continua_avisando(string from, string to) => Assert.Contains(10, LowRapids(Slot.Replace(from, to)));

    [Fact]
    public void G00_que_bate_nao_abre_caminho_para_o_proximo() =>
        Assert.Equal([10, 11], LowRapids(Slot.Replace("G0 X-59.", "G0 X-59. Y20.\nG0 X60. Y0.")));

    [Theory]
    [InlineData("(BRUTO 100 X 100 X 20 EM X-50 Y-50 Z-20)", "(SEM BRUTO)")]
    [InlineData("TOPO D10 CORTE30", "D10")] // tipo desconhecido
    [InlineData("TOPO D10 CORTE30", "BROCA D10 CORTE30")] // broca sem o ângulo da ponta
    [InlineData("TOPO D10 CORTE30", "ESFERICA D10 CORTE30")] // a ponta redonda deixa material nos cantos do rasgo
    public void Sem_dado_certo_continua_avisando(string from, string to) => Assert.Equal([10], LowRapids(Slot.Replace(from, to)));

    [Fact]
    public void Ferramenta_do_setup_manda_sobre_o_cabecalho()
    {
        var setup = new MachiningSetup { Tools = [new SetupTool { Kind = ToolKind.FaceMill, Number = 1, Diameter = 10, CuttingLength = 5, HolderDiameter = 40, HolderLength = 40 }] };
        Assert.Equal([10], LowRapids(Slot, setup.ApplyTo(MachineSettings.Default)));

        setup.Tools[0].Kind = ToolKind.FlatEndMill;
        Assert.Empty(LowRapids(Slot.Replace("TOPO D10", "D10"), setup.ApplyTo(MachineSettings.Default)));
    }

    [Fact]
    public void Diagonal_confere_tambem_o_caminho_quebrado_da_maquina()
    {
        // cavidade em L (Y0 e X40): a volta reta de (40, 40) a (-60, 0) corta o canto e bate
        string program = Slot.Replace("X60. F800.", "X40. F800.\nY40.").Replace("G0 X-59.", "G0 X-59. Y0.");
        Assert.Equal([11], LowRapids(program));
    }

    [Fact]
    public void Furo_passante_nao_conta_como_material()
    {
        // rasgo além do fundo do bruto (Z-20): voltar por ele abaixo do fundo está livre
        Assert.Empty(LowRapids(Slot.Replace("G1 Z-6.", "G1 Z-22.").Replace("G0 Z-4.", "G0 Z-21.")));
    }

    // ── S2: comprimento de corte contra a parede ──

    private static double?[] Walls(CamJob job, ToolBank bank) =>
        [.. CamStockTimeline.Compute(job, null, bank).States.Select(s => s.Wall is { } w ? Math.Round(w, 1) : (double?)null)];

    private static string[] WallLines(CamJob job, ToolBank bank, IReadOnlyList<CamHolderResult>? simulated) =>
        [.. CamJobValidation.Check(job, null, bank, CamJobBuilder.Build(job, null, bank), null, null, simulated)
            .Select(i => i.Text).Where(t => t.Contains("comprimento de corte") || t.Contains("a haste encosta") || t.Contains("a broca corta"))];

    [Fact]
    public void Furo_de_27_com_corte_de_20_avisa_e_o_contorno_que_comeca_em_Z_16_nao()
    {
        // as duas vão a Z-27; em volta do contorno externo o material já foi baixado até Z-16 (11 mm de parede)
        CamJob job = Flange();
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, Bank());
        Assert.Equal([null, null, 27, null], timeline.States.Select(s => s.Wall is { } w ? Math.Round(w, 1) : (double?)null));
        Assert.Equal("a parede tem 27 mm e a fresa corta 20 mm: a haste encosta acima do corte", timeline.States[2].WallNote);
        Assert.Equal(["Op. 3: a parede tem 27 mm e a fresa corta 20 mm: a haste encosta acima do corte"], WallLines(job, Bank(), timeline.CheckHolder(job, Bank())));
    }

    [Fact]
    public void Contorno_que_comeca_baixo_mas_encosta_em_parede_alta_avisa()
    {
        // sem as duas operações de cima, o contorno que diz começar em Z-16 corre ao lado de 27 mm de material
        CamJob job = Flange();
        job.Operations[0] = job.Operations[0] with { Enabled = false };
        job.Operations[1] = job.Operations[1] with { Enabled = false };
        Assert.Equal(27, Walls(job, Bank())[3]);
    }

    [Fact]
    public void Corte_que_alcanca_a_parede_nao_avisa_e_mudar_o_armario_confere_de_novo()
    {
        CamJob job = Flange();
        BankTool longer = D16 with { CuttingLength = 27 };
        CamStockTimeline first = CamStockTimeline.Compute(job, null, Bank());
        CamStockTimeline again = CamStockTimeline.Compute(job, null, Bank(longer), previous: first);
        Assert.All(again.States, s => Assert.Null(s.Wall));
        Assert.Equal(27, Math.Round(CamStockTimeline.Compute(job, null, Bank(), previous: again).States[2].Wall!.Value, 1));
        Assert.Equal(["Passe em Z dentro do comprimento de corte"], WallLines(job, Bank(longer), again.CheckHolder(job, Bank(longer))));
    }

    [Fact]
    public void Sem_material_simulado_vale_a_profundidade_da_operacao() =>
        Assert.Equal(["Op. 3: profundidade de 27 mm passa do comprimento de corte (20 mm)"], WallLines(Flange(), Bank(), null));

    [Fact]
    public void Sem_o_comprimento_no_armario_nada_e_suposto()
    {
        ToolBank bank = Bank(D16 with { CuttingLength = null });
        Assert.All(Walls(Flange(), bank), w => Assert.Null(w));
        Assert.Contains("Passe em Z não conferido (sem comprimento de corte no armário): op. 1, 2, 3, 4", WallLines(Flange(), bank, null));
    }

    [Fact]
    public void F1_inteira_fica_sem_aviso_de_parede()
    {
        CamJob job = PecasTeste.F1Part.MainJob();
        job.PartMesh = PecasTeste.F1Part.Mesh;
        Assert.All(Walls(job, PecasTeste.F1Part.Bank()), w => Assert.Null(w));
    }
}
