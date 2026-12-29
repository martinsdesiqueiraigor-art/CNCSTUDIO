using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;
using CncStudio.Core.Scene;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CODE-FIXACOES-01: o Code vira a peça no M00 pela linha que o CAM grava. Peça 80×30×50, bruto com 2,5 mm por lado, um bolsão em cada face.</summary>
public class CodeFixacoesTests
{
    private static readonly TriangleMesh Raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 80, 30, 50);

    private static readonly ToolBank Bank = new("b", "b", ToolBankMachine.Mill)
    {
        Tools = [new BankTool(1) { Type = BankToolType.FaceMill, Diameter = 50, CuttingLength = 60 }, new BankTool(2) { Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 60 }],
    };

    private static readonly MachineProfile Machine = new() { Name = "Morsa", ParkY = 0 };

    private static void Machining(CamJob job)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.WorkOffset ??= CamFixtures.NextFree(job);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
        job.Contours.Add(Contour.Rectangle(-5, -5, p.SizeX + 10, p.SizeY + 10));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(1, 50, 2000, 600, 200) { F = 1 }, new CamLevels(30, 5, 2.5, 0, 2.5)) { ContourIndex = job.Contours.Count - 1, FacingStepOverPercent = 60 });
        job.Contours.Add(Contour.Rectangle(20, 5, 40, 20));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, new CamTool(2, 10, 5000, 800, 200) { F = 2 }, new CamLevels(30, 5, 0, -6, 2.5))
        {
            ContourIndex = job.Contours.Count - 1, PocketParams = new PocketParams(50, 0, 1),
        });
    }

    private static CamFixtureChain Chain(int count, CamDialect dialect = CamDialect.Fanuc)
    {
        var job = new CamJob
        {
            Name = "BLOCO", Dialect = dialect, ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 50,
            PartStep = CamJobPart.Import("C:/pecas/bloco.step", Raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2.5, XPlus = 2.5, YMinus = 2.5, YPlus = 2.5, ZTop = 2.5, ZBottom = 2.5 },
        };
        Machining(job);
        for (int k = 1; k < count; k++)
        {
            job = CamFixtures.Add(job);
            CamFixtures.SetTurns(job, [ModelTurn.XMinus90]);
            CamFixtures.Confirm(job);
            Machining(job);
        }

        CamFixtureChain chain = CamFixtureChain.Compute(job, Machine, Bank, Raw);
        Assert.True(chain.Whole.Ok, string.Join("\n", chain.Whole.Errors));
        return chain;
    }

    private static readonly Lazy<CamFixtureChain> Two = new(() => Chain(2));

    private static (ProgramAnalysis Analysis, MaterialSimulationParts Parts) Open(string program, Dialect dialect = Dialect.Fanuc)
    {
        ProgramAnalysis analysis = ProgramAnalyzer.Analyze(program, dialect, MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true });
        return (analysis, SimulationFactory.Create(analysis, null, program));
    }

    /// <summary>Tem material neste ponto, dado na posição da fixação <paramref name="f"/> (coordenadas do programa)?</summary>
    private static bool Solid(VoxelStock v, ProgramFixture f, double x, double y, double z)
    {
        Point3 p = f.Pose?.ToFirst(new Point3(x, y, z)) ?? new Point3(x, y, z);
        int I(double at, double origin) => (int)Math.Floor((at - origin) / v.VoxelSize);
        return v.IsSolidIn(v.TakeSnapshot(), I(p.X, v.OriginX), I(p.Y, v.OriginY), I(p.Z, v.OriginZ));
    }

    [Fact]
    public void O_cam_grava_a_linha_da_fixacao_depois_do_m00()
    {
        List<string> lines = [.. Two.Value.Whole.Program.Split('\n')];
        int stop = lines.FindIndex(l => l.StartsWith("M00", StringComparison.Ordinal));
        Assert.Equal(["M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)", "(FIXACAO 2: GIRO X-90, G55 EM X0 Y-15. Z-25. DO G54)", "G55"], lines.GetRange(stop, 3));

        List<string> siemens = [.. Chain(2, CamDialect.Siemens).Whole.Program.Split('\n')];
        int at = siemens.FindIndex(l => l.StartsWith("M0 ;", StringComparison.Ordinal));
        Assert.Equal("; FIXACAO 2: GIRO X-90, G55 EM X0 Y-15 Z-25 DO G54", siemens[at + 1]);
        Assert.NotNull(FixtureHeader.Read(string.Join('\n', siemens))[at + 1].Step);
    }

    [Theory]
    [InlineData("(FIXACAO 3: GIRO X+90 Z-90, G56 EM X1.5 Y0 Z-20. DO G55)", 2)]
    [InlineData("; FIXACAO 3: SEM GIRO, G56 EM X1.5 Y0 Z-20 DO G55", 0)]
    [InlineData("(FIXACAO 3: GIRO X180, G56 EM X1.5 Y0. Z-20. DO G55)", 1)]
    public void A_linha_lida_volta_igual(string line, int turns)
    {
        FixtureStep step = FixtureHeader.Read("M3\nN20 M0 (VIRAR)\n\n" + line + "\nG56")[2].Step!;
        Assert.Equal((3, turns, 56, 55, new Point3(1.5, 0, -20)), (step.Number, step.Turns.Count, step.Code, step.Base, step.Origin));
        Assert.Equal(line.Trim('(', ')', ';', ' ').Replace("Y0.", "Y0", StringComparison.Ordinal), FixtureHeader.Note(step, line[0] == '('));
    }

    [Theory]
    [InlineData("M00\nG55\n(FIXACAO 2: SEM GIRO, G55 EM X0 Y0 Z0 DO G54)")] // longe do M00
    [InlineData("M00\n(FIXACAO 2: GIRO X-45, G55 EM X0 Y0 Z0 DO G54)")]
    [InlineData("M00\n(FIXACAO 2: GIRO X-90)")]
    public void Linha_que_nao_da_para_ler_nao_vale(string program) => Assert.Null(FixtureHeader.Read(program)[1].Step);

    [Fact]
    public void So_o_m00_conta_como_parada() => Assert.Empty(FixtureHeader.Read("M03 S1000\nM05\nM08\nG0 X0 (M00)\nM01\n; M0"));

    [Fact]
    public void A_posicao_vai_e_volta_e_soma_os_giros()
    {
        PartPose one = PartPose.Step(p => TriangleMesh.Turn(ModelTurn.XMinus90, p), new Point3(0, -15, -25), new Point3(100, 0, 0), null);
        Assert.Equal(new Point3(0, -15, -25), one.ToFirst(new Point3(100, 0, 0)));
        PartPose two = PartPose.Step(p => TriangleMesh.Turn(ModelTurn.ZPlus90, p), new Point3(3, 4, 5), new Point3(1, 1, 1), one);
        var p = new Point3(7, -2, 11);
        Assert.True(two.FromFirst(two.ToFirst(p)).DistanceTo(p) < 1e-9);
        Assert.True(two.ToFirst(new Point3(1, 1, 1)).DistanceTo(one.ToFirst(new Point3(3, 4, 5))) < 1e-9);
        double[] m = two.ToMachineMatrix();
        Point3 f = two.ToFirst(p);
        var back = new Point3((m[0] * f.X) + (m[4] * f.Y) + (m[8] * f.Z) + m[12], (m[1] * f.X) + (m[5] * f.Y) + (m[9] * f.Z) + m[13], (m[2] * f.X) + (m[6] * f.Y) + (m[10] * f.Z) + m[14]);
        Assert.True(back.DistanceTo(p) < 1e-9);
    }

    [Fact]
    public void O_programa_inteiro_usina_o_mesmo_bloco_sem_bater()
    {
        (ProgramAnalysis analysis, MaterialSimulationParts parts) = Open(Two.Value.Whole.Program);
        IReadOnlyList<ProgramFixture> f = analysis.ToolPath.Fixtures;
        Assert.Equal([(1, 54), (2, 55)], f.Select(x => (x.Number, x.WorkOffset)));
        Assert.Null(f[1].Doubt);
        Assert.Equal(f[0].EndMove, f[1].FirstMove);
        VoxelStock v = parts.Voxels!;

        // no M00: só o que a fixação 1 fez
        parts.Simulation.RunToMove(f[1].FirstMove);
        Assert.Same(f[1], analysis.ToolPath.StopAt(parts.Simulation.CurrentMoveIndex, parts.Simulation.ToolPosition));
        Assert.False(Solid(v, f[0], 0, 0, -3));
        Assert.True(Solid(v, f[1], 0, -10, -3));

        parts.Simulation.Advance(1);
        Assert.Null(analysis.ToolPath.StopAt(parts.Simulation.CurrentMoveIndex, parts.Simulation.ToolPosition)); // andou: já é a fixação 2
        parts.Simulation.RunToEnd();
        Assert.Empty(parts.Simulation.RapidCollisions);
        Assert.False(Solid(v, f[0], 0, 0, -3)); // o bolsão da face 1 continua lá
        Assert.False(Solid(v, f[1], 0, -10, -3)); // e agora tem o da face 2
        Assert.True(Solid(v, f[1], 0, -10, -7));
        Assert.False(Solid(v, f[1], 0, 0, 1)); // a sobra de cima da face 2 saiu
        Assert.True(Solid(v, f[1], 35, 0, -1));
        Assert.DoesNotContain(analysis.Diagnostics, d => d.Message.Contains("M00", StringComparison.Ordinal));
    }

    [Fact]
    public void Quatro_fixacoes_tiram_o_mesmo_material_que_o_cam()
    {
        CamFixtureChain chain = Chain(4);
        (ProgramAnalysis analysis, MaterialSimulationParts parts) = Open(chain.Whole.Program);
        parts.Simulation.RunToEnd();
        Assert.Equal(4, analysis.ToolPath.Fixtures.Count);
        Assert.Empty(parts.Simulation.RapidCollisions);
        VoxelStock v = parts.Voxels!;
        for (int k = 0; k < 4; k++)
        {
            ProgramFixture f = analysis.ToolPath.Fixtures[k];
            Assert.False(Solid(v, f, 0, k % 2 == 0 ? 0 : -10, -5), $"bolsão da fixação {k + 1}");
            Assert.False(Solid(v, f, 0, 0, 0.6), $"topo da fixação {k + 1}");
            Assert.True(Solid(v, f, 35, 0, -0.6), $"face da fixação {k + 1}");
        }

        // quatro faces e quatro bolsões; as pontas ficam com a sobra
        ulong[] bits = v.TakeSnapshot();
        double volume = bits.Sum(b => (double)System.Numerics.BitOperations.PopCount(b)) * Math.Pow(v.VoxelSize, 3);
        double pocket = ((40 * 20) - ((4 - Math.PI) * 25)) * 6, expected = (85 * 30 * 50) - (4 * pocket);
        Assert.InRange(volume, expected * 0.98, expected * 1.02);
    }

    [Fact]
    public void Batida_na_fixacao_2_e_contra_a_sobra_virada()
    {
        // desce em rápido fora do bolsão, onde só há material com a peça já virada
        string program = Two.Value.Whole.Program;
        int end = program.LastIndexOf("M9", StringComparison.Ordinal) is > 0 and var c ? c : program.LastIndexOf("M5", StringComparison.Ordinal);
        string bad = program[..end] + "G0 X35. Y0.\nG0 Z-4.\nG0 Z30.\n" + program[end..];
        (ProgramAnalysis analysis, MaterialSimulationParts parts) = Open(bad);
        int line = bad[..bad.IndexOf("G0 Z-4.", StringComparison.Ordinal)].Split('\n').Length;
        PathReport report = PathCheck.Program(analysis.ToolPath, parts, _ => null);
        PathFinding hit = Assert.Single(report.Answers.Single(a => a.Question == PathQuestion.Rapid).Findings);
        Assert.Equal((line, true), (hit.Line, hit.Grave));
    }

    [Fact]
    public void Sem_a_linha_o_code_avisa_e_nao_vira_a_peca()
    {
        string program = string.Join('\n', Two.Value.Whole.Program.Split('\n').Where(l => !l.StartsWith("(FIXACAO 2:", StringComparison.Ordinal)));
        (ProgramAnalysis analysis, MaterialSimulationParts parts) = Open(program);
        ProgramFixture second = analysis.ToolPath.Fixtures[1];
        Assert.Null(second.Pose);
        Assert.Equal(ProgramFixtures.NoNote, second.Doubt);
        Assert.Null(parts.Voxels);
        ParseDiagnostic warning = Assert.Single(analysis.Diagnostics, d => d.LineNumber == second.StopLine && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains("não diz como a peça foi virada", warning.Message, StringComparison.Ordinal);
        PathAnswer rapid = PathCheck.Program(analysis.ToolPath, parts, _ => null).Answers.Single(a => a.Question == PathQuestion.Rapid);
        Assert.Contains($"M00 da linha {second.StopLine}", rapid.Unchecked, StringComparison.Ordinal);
        Assert.DoesNotContain(rapid.Findings, f => f.Grave);
    }

    [Fact]
    public void Zero_trocado_a_mao_depois_da_linha_deixa_de_valer()
    {
        string program = Two.Value.Whole.Program.Replace("\nG55\n", "\nG56\n", StringComparison.Ordinal);
        Assert.Contains("G56", Open(program).Analysis.ToolPath.Fixtures[1].Doubt, StringComparison.Ordinal);
    }

    [Fact]
    public void Parada_antes_ou_depois_da_usinagem_nao_e_fixacao()
    {
        ProgramAnalysis a = Open("G54 G0 X0 Y0 Z5\nM00\nT1 M6\nG1 Z-1 F100\nX10\nG0 Z50\nM00\nG0 X100\nM30").Analysis;
        Assert.Empty(a.ToolPath.Fixtures);
        Assert.DoesNotContain(a.Diagnostics, d => d.Message.StartsWith("M00", StringComparison.Ordinal));
    }

    [Fact]
    public void A_cena_vira_a_peca_e_mostra_so_o_percurso_da_fixacao()
    {
        (ProgramAnalysis analysis, MaterialSimulationParts parts) = Open(Two.Value.Whole.Program);
        ToolPath path = analysis.ToolPath;
        ProgramFixture f = path.Fixtures[1];
        SimulationScene scene = SimulationScene.ForVoxels(parts.Voxels!, path, parts.Profiles);
        scene.SetTool(2, default, f.FirstMove - 1);
        Assert.Equal(SimulationScene.IdentityMatrix, scene.PartMatrix);
        Assert.All(scene.Snapshot().Lines.SelectMany(l => l.Moves), m => Assert.True(m < f.FirstMove));
        scene.SetTool(1, default, f.FirstMove);
        Assert.NotEqual(SimulationScene.IdentityMatrix, scene.PartMatrix);
        Assert.All(scene.Snapshot().Lines.SelectMany(l => l.Moves), m => Assert.True(m >= f.FirstMove));
    }
}
