using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Tests;

/// <summary>Lote B2: centro do giro por trabalho, zero no centro do giro, quina pelo bruto e desconto do sobremetal.</summary>
public class LoteB2CentroTests
{
    private static MachineProfile Machine(double y = 0, double z = 0, string letter = "A") => new()
    {
        Name = "Teste",
        Axes = [new RotaryAxisConfig { Letter = letter, Carrier = RotaryCarrier.Table, MinAngle = -360, MaxAngle = 360, PivotY = letter == "A" ? y : 0, PivotX = letter == "B" ? y : 0, PivotZ = z }],
    };

    private static Contour Rect(double x, double y, double w, double h) => new(
    [
        Segment2.Line(new Point2(x, y), new Point2(x + w, y)), Segment2.Line(new Point2(x + w, y), new Point2(x + w, y + h)),
        Segment2.Line(new Point2(x + w, y + h), new Point2(x, y + h)), Segment2.Line(new Point2(x, y + h), new Point2(x, y)),
    ]);

    private static readonly JobStockShape Margins = new(StockShapeKind.Margins) { XMinus = 2, XPlus = 4, YMinus = 3, YPlus = 5, ZTop = 1, ZBottom = 6 };

    /// <summary>Peça 80×80×50 com a origem do desenho no centro: uma operação em cima e uma na face a 90°.</summary>
    private static CamJob Cube(JobZero? zero = null, bool asks = true, string axis = "A")
    {
        var job = new CamJob { Name = "CUBO", ProgramNumber = 1, WorkOffset = 54, PartHeight = 50, AsksCenter = asks, Zero = zero ?? new JobZero(ZeroPoint.Center, ZeroLevel.Top), StockShape = Margins };
        job.Contours.Add(Rect(-40, -40, 80, 80));
        var tool = new CamTool(1, 10, 5000, 800, 200);
        var levels = new CamLevels(20, 2, 0, -2, 1);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, tool, levels) { PocketParams = new PocketParams(60, 0, 2), ContourIndex = 0 });
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, tool, levels) { PocketParams = new PocketParams(60, 0, 2), ContourIndex = 0, Face = new RotaryFaceSpec(axis, 90, 40) });
        return job;
    }

    /// <summary>Barra Ø50 × 100 (bruto Ø50 × 104) deitada em X, com um texto enrolado.</summary>
    private static CamJob Bar(ZeroEnd end = ZeroEnd.Low)
    {
        var job = new CamJob
        {
            Name = "BARRA", ProgramNumber = 2, WorkOffset = 54, PartHeight = 50, AsksCenter = true, Zero = JobZero.AtCenter(new CenterZero("A", end)),
            StockShape = new JobStockShape(StockShapeKind.Cylinder) { Axis = StockAxis.X, Diameter = 50, Length = 104 },
        };
        job.Contours.Add(Rect(0, 0, 100, 50));
        job.Operations.Add(new CamOperationSpec(JobOpKind.WrapText, new CamTool(1, 0.2, 8000, 200, 60), new CamLevels(20, 2, 0, -1, 1)) { Wrap = new WrapSpec("AB", 5, "A", new WrapSetup(50, 10)) });
        return job;
    }

    private static JobBuild Build(CamJob job, MachineProfile? machine = null) => CamJobBuilder.Build(job, machine ?? Machine());

    [Fact]
    public void Trabalho_novo_sem_centro_nao_gera_nem_com_o_perfil_preenchido()
    {
        CamJob job = Cube();
        JobBuild build = Build(job, Machine(0, -25));
        Assert.False(build.Ok);
        Assert.Contains("Falta o centro do giro (eixo A)", CamJobZero.Problems(job));
        Assert.True(CamJobZero.IsZeroProblem("Falta o centro do giro (eixo A)"));
        Assert.Single(CamJobInfo.Pending(job, build), p => p.Contains("centro do giro", StringComparison.Ordinal));
        Assert.Single(CamWarnings.List(new CamWarningInput(job, build)), w => w.Text.Contains("centro do giro", StringComparison.OrdinalIgnoreCase));
        Assert.Equal((0, -25), CamRotaryCenter.Suggestion(Machine(0, -25), "A"));
        Assert.Null(CamRotaryCenter.Suggestion(Machine(), "A")); // tudo em 0 pode ser só perfil em branco
        // digitado ainda não é confirmado; metade do centro não confirma
        Assert.True(CamRotaryCenter.Set(job, "A", 0, -25, confirmed: false));
        Assert.Contains("Centro do giro a confirmar (eixo A)", CamJobZero.Problems(job));
        Assert.False(Build(job).Ok);
        CamRotaryCenter.Set(job, "A", 0, null, confirmed: true);
        Assert.False(Build(job).Ok);
        CamRotaryCenter.Set(job, "A", 0, 0, confirmed: true); // 0 confirmado é valor válido
        Assert.True(Build(job).Ok);
    }

    [Fact]
    public void O_programa_usa_o_centro_do_trabalho_e_nao_o_do_perfil()
    {
        CamJob job = Cube();
        CamRotaryCenter.Set(job, "A", 0, -25, confirmed: true);
        string right = Build(job, Machine(0, -25)).Program, other = Build(job, Machine(7, -90)).Program;
        Assert.Equal(right, other);
        Assert.Contains("(4O EIXO A NA MESA CENTRO Y0 Z-25 CONFIRMADO)", right);
        // o Code não estranha o perfil diferente, mas segue conferindo o sentido
        MachineProfile away = Machine(7, -90);
        Assert.Null(ProgramAnalyzer.AnalyzeTurned(right, Dialects.Dialect.Fanuc, Execution.MachineSettings.Default, away).Rotary.Doubt);
        away.Axes[0].Reversed = true;
        Assert.NotNull(ProgramAnalyzer.AnalyzeTurned(right, Dialects.Dialect.Fanuc, Execution.MachineSettings.Default, away).Rotary.Doubt);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void Trocar_o_zero_so_desloca_o_programa(string axis)
    {
        // o mesmo lugar físico, visto de dois zeros: cada ponto do programa difere só pela distância entre os zeros
        CamJob center = Cube(axis: axis), corner = Cube(new JobZero(ZeroPoint.XMinYMin, ZeroLevel.Bottom), axis: axis);
        CamRotaryCenter.Set(center, axis, 0, -25, true);
        CamRotaryCenter.Set(corner, axis, 40, 25, true);
        MachineProfile m = Machine(letter: axis);
        IReadOnlyList<CamOperation> a = Build(center, m).Operations, b = Build(corner, m).Operations;
        Assert.Equal(2, a.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Moves, b[i].Moves); // no referencial interno são iguais
        }

        Assert.Contains($"CENTRO {CamRotaryCenter.HorizontalName(axis)}40 Z25", Build(corner, m).Program);
    }

    [Fact]
    public void Trocar_o_zero_refaz_a_conta_e_derruba_a_confirmacao()
    {
        CamJob job = Cube();
        CamRotaryCenter.Set(job, "A", 0, -25, true);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Bottom);
        RotaryCenterState s = CamRotaryCenter.State(job, "A");
        Assert.Equal((0, 25, false, true), (s.Horizontal, s.Z, s.Confirmed, s.Moved));
        Assert.False(Build(job).Ok);
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top); // voltou: é o mesmo centro confirmado
        Assert.True(CamRotaryCenter.State(job, "A").Confirmed);
        // andar só ao longo do eixo não muda o centro
        job.Zero = new JobZero(ZeroPoint.XMinYMid, ZeroLevel.Top);
        Assert.True(CamRotaryCenter.State(job, "A").Confirmed);
        // a altura da peça com Z0 na base também muda de onde se mede
        job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Bottom);
        CamRotaryCenter.Set(job, "A", 0, 25, true);
        job.PartHeight = 60;
        Assert.Equal((35, false), (CamRotaryCenter.State(job, "A").Z, CamRotaryCenter.State(job, "A").Confirmed));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, -25)]
    public void Trabalho_antigo_gera_igual_com_centro_nao_conferido(double y, double z)
    {
        CamJob old = Cube(new JobZero(ZeroPoint.Drawing, ZeroLevel.Top), asks: false);
        JobBuild build = Build(old, Machine(y, z));
        Assert.True(build.Ok);
        Assert.DoesNotContain("CONFIRMADO", build.Program);
        IReadOnlyList<CamWarning> list = CamWarnings.List(new CamWarningInput(old, build));
        Assert.Contains(list, w => w is { Level: CamWarningLevel.NotChecked, Text: CamRotaryCenter.NotChecked, Target: "zero" });
        CamGate gate = CamGate.Of([new CamWarning(CamWarningLevel.NotChecked, CamRotaryCenter.NotChecked)], false, false, 2);
        Assert.Equal(("pending", "Pode gerar, centro não conferido", true), (gate.Kind, gate.Title, gate.CanGenerate));

        // passa a guardar o centro: mesmo valor, trava até confirmar e depois sai o mesmo percurso
        CamRotaryCenter.Adopt(old, Machine(y, z));
        Assert.False(Build(old, Machine(y, z)).Ok);
        CamRotaryCenter.Set(old, "A", y, z, true);
        JobBuild after = Build(old, Machine(y, z));
        Assert.Equal(build.Program, after.Program.Replace(" CONFIRMADO", "", StringComparison.Ordinal));
        Assert.DoesNotContain(CamWarnings.List(new CamWarningInput(old, after)), w => w.Text == CamRotaryCenter.NotChecked);
    }

    [Theory]
    [InlineData(ZeroEnd.Low, "ESQUERDA", 10, -2)]
    [InlineData(ZeroEnd.High, "DIREITA", -90, 2)]
    public void Barra_com_zero_no_centro_do_giro(ZeroEnd end, string name, double firstX, double face)
    {
        CamJob job = Bar(end);
        JobBuild build = Build(job, Machine(9, -9));
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Contains($"(ZERO G54: CENTRO DO GIRO DO EIXO A, X0 NA PONTA {name} DA PECA)", build.Program);
        Assert.Contains("CENTRO Y0 Z0 CONFIRMADO", build.Program);
        HandoffStock stock = HandoffStock.InProgram(job)!; // no Code a barra gira em volta de Y0 Z0
        Assert.Equal((end == ZeroEnd.Low ? -2 : -102, 0, 0, 50), (stock.X, stock.Y, stock.Z, stock.Diameter));
        Assert.Contains(build.Warnings, w => w.Contains("a superfície fica em Z25 (centro do eixo Z0 + raio 25)", StringComparison.Ordinal));
        Point3 zero = CamJobZero.Position(job)!.Value;
        Assert.Equal(firstX, build.Operations[0].Moves.Min(m => m.X) - zero.X, 3);
        Assert.Equal(24.7, build.Operations[0].Moves.Min(m => m.Z) - zero.Z, 3); // superfície 25 menos 0,3
        RotaryReach reach = CamRotaryCenter.Reach(job, "A")!;
        Assert.Equal((25, 35, 50), (reach.Top, reach.WithGap, reach.BarDiameter));
        Assert.Equal($"Para zerar pelo bruto: a ponta {name.ToLowerInvariant()} do bruto fica em X{face}.", CamRotaryCenter.StockTouch(job));
    }

    [Fact]
    public void Zero_no_centro_com_bruto_quadrado_pede_onde_a_linha_passa()
    {
        CamJob job = Cube(JobZero.AtCenter(new CenterZero("A")));
        Assert.Contains(CamJobZero.LineMissing, CamJobZero.Problems(job));
        job.Zero = JobZero.AtCenter(new CenterZero("A") { Horizontal = 0, Z = -25 });
        Assert.Contains("Centro do giro a confirmar (eixo A)", CamJobZero.Problems(job));
        Assert.False(Build(job).Ok);
        job.Zero = JobZero.AtCenter(new CenterZero("A") { Horizontal = 0, Z = -25, Confirmed = true });
        Assert.True(Build(job).Ok);
        Assert.Equal(new Point3(-40, 0, -25), CamJobZero.Position(job));
        job.Operations[1] = job.Operations[1] with { Face = new RotaryFaceSpec("B", 90, 40) };
        Assert.Contains("Zero no centro do giro do eixo A, mas há operação que gira no B", CamJobZero.Problems(job));
        job.Operations[1] = job.Operations[1] with { Face = new RotaryFaceSpec("A", 30, 40) { Axis2 = "C" } };
        Assert.Contains(CamJobZero.RotaryBlocked, CamJobZero.Problems(job)); // 3+2 segue só na origem do desenho
    }

    [Fact]
    public void Quina_sai_do_bruto_e_nao_da_peca()
    {
        CamJob job = Cube();
        CamRotaryCenter.Set(job, "A", 0, -25, true);
        RotaryReach r = CamRotaryCenter.Reach(job, "A")!;
        // bruto: Y de -43 a 45, Z de -56 a 1; centro em Z-25
        double radius = Math.Sqrt((45 * 45) + (31 * 31));
        Assert.Equal(radius, r.Radius, 9);
        Assert.Equal(radius - 25, r.Top, 9);
        Assert.Equal(radius - 15, r.WithGap, 9);
        job.StockShape = null;
        Assert.Null(CamRotaryCenter.Reach(job, "A"));
        Assert.Contains("não calculado", CamRotaryCenter.ReachText(job, "A"));
        // cubo do desenho aprovado: sem sobremetal, 47,2 e Z32,2
        job.Stock = new JobStock(-40, -40, 80, 80, 50);
        Assert.Equal("Quina mais distante do bruto: 47,2 mm do centro. Girando, o bruto chega a Z22,2; com 10 mm de folga, Z32,2.", CamRotaryCenter.ReachText(job, "A"));
    }

    [Theory]
    [InlineData(ZeroPoint.XMinYMin, ZeroLevel.Top, "a face esquerda do bruto fica em X-2, a da frente em Y-3 e o topo em Z1.")]
    [InlineData(ZeroPoint.XMaxYMax, ZeroLevel.Bottom, "a face direita do bruto fica em X4, a do fundo em Y5 e a base em Z-6.")]
    [InlineData(ZeroPoint.Center, ZeroLevel.Top, "a face esquerda do bruto fica em X-42, a direita em X44, a da frente em Y-43, a do fundo em Y45 e o topo em Z1.")]
    public void Desconto_do_sobremetal_usa_cada_lado(ZeroPoint point, ZeroLevel level, string expected)
    {
        CamJob job = Cube(new JobZero(point, level));
        Assert.Equal("Para zerar pelo bruto: " + expected, CamRotaryCenter.StockTouch(job));
        job.StockShape = null;
        Assert.Equal("Para zerar pelo bruto: não calculado (falta o bruto).", CamRotaryCenter.StockTouch(job));
        job.Contours.Clear();
        Assert.Equal("Para zerar pelo bruto: não calculado (falta a peça).", CamRotaryCenter.StockTouch(job));
    }

    [Fact]
    public void Arquivo_guarda_o_centro_e_o_zero_no_giro()
    {
        CamJob job = Cube();
        CamRotaryCenter.Set(job, "A", 1.5, -25, true);
        string json = CamJobJson.ToJson(job);
        Assert.Contains("\"version\": 11", json);
        CamJob back = CamJobJson.FromJson(json).Job!;
        Assert.True(back.AsksCenter);
        Assert.Equal(job.Centers, back.Centers);
        Assert.Equal(json, CamJobJson.ToJson(back));
        Assert.Equal(Build(job).Program, Build(back).Program);
        Assert.Equal(job.Centers, job.Copy().Centers);
        Assert.True(job.Copy().AsksCenter);

        CamJob bar = Bar(ZeroEnd.High);
        bar.Zero = JobZero.AtCenter(bar.Zero!.Center! with { Chuck = ZeroEnd.Low });
        Assert.Equal(bar.Zero, CamJobJson.FromJson(CamJobJson.ToJson(bar)).Job!.Zero);

        // antigo com giro: centro do perfil; antigo sem giro: ao ganhar uma face girada, pede o centro
        CamJob old = Cube(asks: false);
        Assert.DoesNotContain("rotaryCenter", CamJobJson.ToJson(old));
        Assert.False(CamJobJson.FromJson(CamJobJson.ToJson(old)).Job!.AsksCenter);
        old.Operations.RemoveAt(1);
        Assert.True(CamJobJson.FromJson(CamJobJson.ToJson(old)).Job!.AsksCenter);
    }

    [Fact]
    public void Simulacao_por_operacao_gira_no_centro_do_trabalho()
    {
        CamJob job = Cube(new JobZero(ZeroPoint.XMinYMin, ZeroLevel.Top));
        CamRotaryCenter.Set(job, "A", 40, -25, true);
        CamStockTimeline good = CamStockTimeline.Compute(job, Machine(99, 99), null, 60);
        Assert.Null(good.Problem);
        RotaryPartFrame frame = good.States[1].Path!.PartFrame!;
        Assert.Equal((40, -25), (frame.AY, frame.AZ));
    }

    [Theory]
    [InlineData("A", false)]
    [InlineData("A", true)]
    [InlineData("B", false)]
    [InlineData("B", true)]
    public void Seta_segue_o_giro_da_simulacao(string axis, bool reversed)
    {
        MachineProfile m = Machine(3, -25, axis);
        m.Axes[0].Reversed = reversed;
        bool b = axis == "B";
        Point3 center = b ? new Point3(3, 0, -25) : new Point3(0, 3, -25);
        double[] turn = RotaryPartFrame.From(m)!.ToMachineMatrix(Point3.Origin, b ? new RotaryAngles(0, 10, 0) : new RotaryAngles(10, 0, 0));
        IReadOnlyList<Point3> arc = CamRotaryCenter.TurnArrow(axis, reversed, center, 8)[0];
        for (int i = 1; i < arc.Count; i++)
        {
            Point3 p = arc[i - 1]; // cada trecho da seta é um giro positivo de 10 graus
            Assert.Equal((turn[0] * p.X) + (turn[4] * p.Y) + (turn[8] * p.Z) + turn[12], arc[i].X, 6);
            Assert.Equal((turn[1] * p.X) + (turn[5] * p.Y) + (turn[9] * p.Z) + turn[13], arc[i].Y, 6);
            Assert.Equal((turn[2] * p.X) + (turn[6] * p.Y) + (turn[10] * p.Z) + turn[14], arc[i].Z, 6);
        }

        // na vista pela ponta: de cima (arco[6]) o ponto vai para a esquerda = anti-horário
        double side = b ? arc[7].X - center.X : arc[7].Y - center.Y;
        Assert.Equal(side < 0, CamRotaryCenter.Counterclockwise(axis, reversed));
    }
}
