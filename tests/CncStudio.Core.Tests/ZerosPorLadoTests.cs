using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ZEROS-01: um G5x por lado no 4º eixo, em um programa só.</summary>
public class ZerosPorLadoTests
{
    private static MachineProfile Machine(bool reversed = false) => new()
    {
        Name = "Teste",
        Axes = [new RotaryAxisConfig { Letter = "A", Carrier = RotaryCarrier.Table, MinAngle = -360, MaxAngle = 360, Reversed = reversed }],
    };

    private static Contour Rect(double x, double y, double w, double h) => new(
    [
        Segment2.Line(new Point2(x, y), new Point2(x + w, y)), Segment2.Line(new Point2(x + w, y), new Point2(x + w, y + h)),
        Segment2.Line(new Point2(x + w, y + h), new Point2(x, y + h)), Segment2.Line(new Point2(x, y + h), new Point2(x, y)),
    ]);

    /// <summary>O cubo do desenho aprovado: 80×80×50, zero no centro do topo, centro do giro Y0 Z-25; lados em −90, 180 e 90.</summary>
    private static CamJob Cube(CamDialect dialect = CamDialect.Fanuc, params double[] angles)
    {
        var job = new CamJob
        {
            Name = "CUBO", Dialect = dialect, ProgramNumber = 1, WorkOffset = 54, PartHeight = 50, AsksCenter = true, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 1, ZBottom = 1 },
        };
        job.Contours.Add(Rect(-40, -40, 80, 80));
        job.Contours.Add(Rect(-15, -15, 30, 30));
        var tool = new CamTool(1, 10, 5000, 800, 200);
        var levels = new CamLevels(20, 2, 0, -2, 1);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, tool, levels) { PocketParams = new PocketParams(60, 0, 2), ContourIndex = 1 });
        foreach (double a in angles)
        {
            job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, tool, levels) { PocketParams = new PocketParams(60, 0, 2), ContourIndex = 1, Face = new RotaryFaceSpec("A", a, a == 180 ? 25 : 40) });
        }

        CamRotaryCenter.Set(job, "A", 0, -25, confirmed: true);
        job.Sides = [.. angles.Select((a, i) => new JobSide("A", 55 + i, a, ZeroPoint.Center))];
        job.SideZeros = true;
        return job;
    }

    private static string Program(CamJob job, MachineProfile? machine = null)
    {
        JobBuild build = CamJobBuilder.Build(job, machine ?? Machine());
        Assert.True(build.Ok, string.Join("; ", CamJobInfo.Pending(job, build)));
        return build.Program;
    }

    private static ToolPath Path(string program, CamDialect dialect = CamDialect.Fanuc, MachineSettings? settings = null, MachineProfile? machine = null) =>
        ProgramAnalyzer.AnalyzeTurned(program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc, settings ?? MachineSettings.Default, machine ?? Machine()).ToolPath;

    [Fact]
    public void A_conta_de_cada_lado_e_a_da_tabela_aprovada()
    {
        CamJob job = Cube(angles: [-90, 180, 90]);
        Assert.Empty(CamJobSides.Problems(job));
        Assert.Equal(new Point3(0, 0, 0), CamJobSides.Shift(job, 0));
        Assert.Equal(new Point3(0, 0, 15), CamJobSides.Shift(job, 1));
        Assert.Equal(new Point3(0, 0, 0), CamJobSides.Shift(job, 2));
        Assert.Equal(new Point3(0, 0, 15), CamJobSides.Shift(job, 3));
        Assert.Equal("G54 + X0 Y0 Z15", CamJobSides.ValueText(job, 1));
        Assert.Equal("Lado 2 · G55 · A-90", CamJobSides.Title(job, 1));
        // canto da face, vista de frente: em X a ponta, em Y a metade da altura da peça
        job.Sides = [job.Sides[0] with { Point = ZeroPoint.XMinYMin }, .. job.Sides.Skip(1)];
        Assert.Equal(new Point3(-40, -25, 15), CamJobSides.Shift(job, 1));
    }

    [Theory]
    [InlineData(CamDialect.Fanuc, false)]
    [InlineData(CamDialect.Fanuc, true)]
    [InlineData(CamDialect.Siemens, false)]
    public void O_mesmo_corte_na_maquina_com_um_zero_ou_com_um_por_lado(CamDialect dialect, bool reversed)
    {
        CamJob sides = Cube(dialect, -90, 180, 90), one = sides.Copy();
        one.SideZeros = false;
        MachineProfile m = Machine(reversed);
        string a = Program(one, m), b = Program(sides, m);
        Assert.DoesNotContain("G55", a);
        Assert.Contains("ZERO G55: G54 + X0 Y0 Z15", b);
        ToolPath pa = Path(a, dialect, machine: m), pb = Path(b, dialect, machine: m);
        Assert.Equal(pa.Moves.Where(x => !x.IsRapid).Select(x => (x.Start, x.End)), pb.Moves.Where(x => !x.IsRapid).Select(x => (x.Start, x.End)));
        // e na peça parada, com o centro medido do G54
        Assert.Equal(CutsInPart(pa), CutsInPart(pb));
    }

    private static List<Point3> CutsInPart(ToolPath path)
    {
        var list = new List<Point3>();
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Move m = path.Moves[i];
            if (!m.IsRapid && path.PartFrame is { } frame)
            {
                Point3 p = frame.ToPart(m.End, path.Modals[m.ModalId].TurnOffset, path.RotaryAt(i));
                list.Add(new Point3(Math.Round(p.X, 3) + 0.0, Math.Round(p.Y, 3) + 0.0, Math.Round(p.Z, 3) + 0.0));
            }
        }

        Assert.NotEmpty(list);
        return list;
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void O_G5x_troca_com_o_Z_no_limite_e_antes_da_posicao(CamDialect dialect)
    {
        string[] lines = [.. Program(Cube(dialect, -90)).Split('\n').Select(l => l.Trim())];
        int g55 = Array.FindIndex(lines, l => l.Contains("G55", StringComparison.Ordinal) && !l.Contains("ZERO", StringComparison.Ordinal));
        Assert.True(g55 > 0);
        int before = Array.FindLastIndex(lines, g55, l => l.Contains('X', StringComparison.Ordinal) && l.Contains('Y', StringComparison.Ordinal));
        string between = string.Join("\n", lines[(before + 1)..g55]);
        Assert.Contains(dialect == CamDialect.Siemens ? "G0 G53 Z0" : "G91 G28 Z0", between);
        Assert.Contains("G0 A-90", between);
        Assert.Contains("X", string.Join("\n", lines.Skip(g55 + 1).Take(2)));
        // termina de volta no zero do Lado 1
        int last = Array.FindLastIndex(lines, l => l.EndsWith("G54", StringComparison.Ordinal));
        Assert.True(last > g55, string.Join("\n", lines));
    }

    [Fact]
    public void O_zero_do_lado_vale_no_simulador_mesmo_com_outro_valor_na_tabela()
    {
        string program = Program(Cube(angles: [-90]));
        MachineSettings table = MachineSettings.Default with { WorkOffsets = new Dictionary<int, Point3> { [54] = new(100, 50, -200), [55] = new(1, 2, 3) } };
        ToolPath zero = Path(program), moved = Path(program, settings: table);
        Point3 a = zero.Moves[^1].Start, b = moved.Moves[^1].Start;
        Assert.Contains(moved.Modals, x => x.WorkOffsetCode == 55 && x.Offset == new Point3(100, 50, -185) && x.TurnOffset == new Point3(100, 50, -200));
        Assert.Equal(new Point3(a.X + 100, a.Y + 50, a.Z - 200), b);
        // sem a linha do cabeçalho vale a tabela, como antes
        Assert.Empty(WorkOffsetHeader.Read("O1\nG55 X0 Y0\n(ZERO G55 NA FACE)\n"));
    }

    [Fact]
    public void Travas_dos_lados()
    {
        CamJob job = Cube(angles: [-90, 90]);
        void Has(string text) => Assert.Contains(CamJobZero.Problems(job), p => p.Contains(text, StringComparison.Ordinal) && CamJobZero.IsZeroProblem(p));
        job.Sides = [job.Sides[0], job.Sides[1] with { WorkOffset = 55 }];
        Has("G55 já é de outro lado");
        job.Sides = [job.Sides[0] with { WorkOffset = 54 }, job.Sides[1]];
        Has("G54 já é de outro lado");
        job.Sides = [new JobSide("A"), job.Sides[1]];
        Has("falta o G5x");
        Has("falta o giro do eixo A");
        Has("falta o ponto do zero");
        Has("Operação em A-90 sem lado com esse giro");
        Assert.False(CamJobBuilder.Build(job, Machine()).Ok);
        job.Sides = [new JobSide("A", 55, 270, ZeroPoint.Center), job.Sides[1] with { WorkOffset = 56 }]; // 270° é a mesma face de -90°
        Assert.Empty(CamJobSides.Problems(job));
        job.SideZeros = false; // um zero só: os lados ficam guardados e não travam
        job.Sides = [new JobSide("A")];
        Assert.Empty(CamJobSides.Problems(job));
    }

    [Fact]
    public void Limite_de_lados_e_o_do_controle()
    {
        Assert.Equal(56, CamJobSides.NextFree(Cube(angles: [-90])));
        Assert.True(CamJobSides.CanAdd(Cube(CamDialect.Siemens, -90, 180)));
        // autorizado pelo Igor em 29/12/2026: no Siemens, depois do G57 vem o G505 (antes parava em 4 lados)
        Assert.True(CamJobSides.CanAdd(Cube(CamDialect.Siemens, -90, 180, 90)));
        Assert.Equal(505, CamJobSides.NextFree(Cube(CamDialect.Siemens, -90, 180, 90)));
        Assert.True(CamJobSides.CanAdd(Cube(CamDialect.Fanuc, -90, 180, 90)));
        Assert.False(CamJobSides.CanAdd(Cube(CamDialect.Fanuc, -90, 180, 90, 45, 135)));
        Assert.Null(CamJobSides.NextFree(Cube(CamDialect.Fanuc, -90, 180, 90, 45, 135)));
    }

    [Fact]
    public void Centro_novo_muda_a_conta_do_lado()
    {
        CamJob job = Cube(angles: [-90]);
        CamRotaryCenter.Set(job, "A", 0, -25.2, confirmed: true);
        Assert.Equal(14.8, CamJobSides.Shift(job, 1)!.Value.Z);
        Assert.Contains("G55 = G54 + X0 Y0,2 Z14,8", CamJobSides.Reminder(job));
    }

    [Fact]
    public void Face_inclinada_usa_a_distancia_das_operacoes()
    {
        CamJob job = Cube(angles: [45]);
        Assert.Equal(15, CamJobSides.Shift(job, 1)!.Value.Z); // 40 acima do centro em Z-25
        job.Operations.Add(job.Operations[1] with { Face = new RotaryFaceSpec("A", 45, 38) });
        Assert.Contains(CamJobSides.Problems(job), p => p.Contains("distâncias diferentes", StringComparison.Ordinal));
    }

    [Fact]
    public void Arquivo_guarda_os_lados_ate_incompletos()
    {
        CamJob job = Cube(angles: [-90]);
        job.Sides = [job.Sides[0], new JobSide("A")];
        CamJob back = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        Assert.Contains("\"version\": 12", CamJobJson.ToJson(job)); // o app do lote B2 (11) recusa em vez de abrir sem os lados
        Assert.True(back.SideZeros);
        Assert.Equal(job.Sides, back.Sides);
        Assert.Equal(CamJobJson.ToJson(job), CamJobJson.ToJson(back));
        Assert.Equal(job.Sides, job.Copy().Sides);
        CamJob one = Cube(angles: [-90]);
        one.SideZeros = false;
        one.Sides = [];
        Assert.DoesNotContain("sides", CamJobJson.ToJson(one));
        Assert.Contains("\"version\": 11", CamJobJson.ToJson(one)); // sem lados, a versão de antes
    }

    [Fact]
    public void A_conferencia_do_percurso_casa_com_o_programa_por_lado()
    {
        CamJob job = Cube(angles: [-90, 180]);
        JobBuild build = CamJobBuilder.Build(job, Machine());
        PathProgram read = PathProgram.Read(job, build, CamHandoff.Create(job, build.Program, Machine(), null));
        Assert.Null(read.Difference);
    }

    [Fact]
    public void Folha_de_setup_e_rodape_dizem_os_zeros()
    {
        CamJob job = Cube(angles: [-90]);
        string Sheet() => System.Net.WebUtility.HtmlDecode(CamSetupSheet.Mill(job, null, Machine(), new Dictionary<int, TimeSpan?>(), [], new DateTime(2026, 12, 29)));
        Assert.Contains("Lado 2 · G55 · A-90", Sheet());
        Assert.Contains("G54 + X0 Y0 Z15", Sheet());
        Assert.Equal("1 programa, G54 e G55", CamJobSides.ProgramText(job));
        Assert.Equal("centro da face da frente", CamJobSides.ZeroText(job.Sides[0]));
        job.SideZeros = false;
        Assert.DoesNotContain("G55", Sheet());
        Assert.Null(CamJobSides.ProgramText(job));
    }
}
