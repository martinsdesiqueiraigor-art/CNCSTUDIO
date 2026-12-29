using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FIXACOES-01: uma morsa, várias fixações. O exemplo é o do desenho aprovado: bruto 85×35×55, peça 80×30×50.</summary>
public class CamFixacoesTests
{
    private static readonly TriangleMesh Raw = CamJobStepStockTests.BoxMesh(0, 0, 0, 80, 30, 50);

    private static readonly ToolBank Bank = new("b", "b", ToolBankMachine.Mill)
    {
        Tools = [new BankTool(1) { Type = BankToolType.FaceMill, Diameter = 50, CuttingLength = 60 }, new BankTool(2) { Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 60 }],
    };

    private static Contour Rect(double x, double y, double w, double h) => new(
    [
        Segment2.Line(new Point2(x, y), new Point2(x + w, y)), Segment2.Line(new Point2(x + w, y), new Point2(x + w, y + h)),
        Segment2.Line(new Point2(x + w, y + h), new Point2(x, y + h)), Segment2.Line(new Point2(x, y + h), new Point2(x, y)),
    ]);

    private static MachineProfile Machine(double? x = null, double? y = 0) => new() { Name = "Morsa", ParkX = x, ParkY = y };

    private static void Face(CamJob job)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(Rect(-5, -5, p.SizeX + 10, p.SizeY + 10));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Facing, new CamTool(1, 50, 2000, 600, 200) { F = 1 }, new CamLevels(30, 5, 2.5, 0, 2.5)) { ContourIndex = 0, FacingStepOverPercent = 60 });
    }

    /// <summary>As duas pontas pela lateral; em Y a fresa passa fora do bruto.</summary>
    private static void Ends(CamJob job)
    {
        StepStockSummary p = job.PartStep!.Summary;
        job.Contours.Add(Rect(0, -20, p.SizeX, p.SizeY + 40));
        job.Operations.Add(new CamOperationSpec(JobOpKind.Contour, new CamTool(2, 10, 5000, 800, 200) { F = 2 }, new CamLevels(30, 5, 2.5, -32.5, 7))
        {
            ContourIndex = job.Contours.Count - 1, ContourParams = new ContourParams(ContourSide.Outside),
        });
    }

    private static CamJob First(CamDialect dialect = CamDialect.Fanuc)
    {
        var job = new CamJob
        {
            Name = "BLOCO", Dialect = dialect, ProgramNumber = 1, WorkOffset = 54, AsksCenter = true, PartHeight = 50, Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top),
            PartStep = CamJobPart.Import("C:/pecas/bloco.step", Raw, [], true),
            StockShape = new JobStockShape(StockShapeKind.Margins) { XMinus = 2.5, XPlus = 2.5, YMinus = 2.5, YPlus = 2.5, ZTop = 2.5, ZBottom = 2.5 },
        };
        Face(job);
        return job;
    }

    /// <summary>As quatro faces, girando X −90° a cada fixação; as pontas saem na segunda.</summary>
    private static CamJob Four(CamDialect dialect = CamDialect.Fanuc, int count = 4)
    {
        CamJob job = First(dialect);
        for (int k = 1; k < count; k++)
        {
            job = CamFixtures.Add(job);
            CamFixtures.SetTurns(job, [ModelTurn.XMinus90]);
            CamFixtures.Confirm(job);
            job.WorkOffset = CamFixtures.NextFree(job);
            job.Zero = new JobZero(ZeroPoint.Center, ZeroLevel.Top);
            Face(job);
            if (k == 1)
            {
                Ends(job);
            }
        }

        return job;
    }

    private static (double, double, double) Size(CamJob job)
    {
        StockSolid s = CamJobStock.Check(job).Solid!;
        return (Math.Round(s.SizeX, 3), Math.Round(s.SizeY, 3), Math.Round(s.SizeZ, 3));
    }

    [Fact]
    public void Cada_fixacao_comeca_com_as_medidas_que_sobraram_da_anterior()
    {
        CamFixtureChain chain = CamFixtureChain.Compute(Four(), Machine(), Bank, Raw);
        Assert.True(chain.Whole.Ok, string.Join("\n", chain.Whole.Errors));
        Assert.Equal([(85, 35, 55), (85, 52.5, 35), (80, 32.5, 52.5), (80, 50, 32.5)], chain.Items.Select(i => Size(i.Job)));
        // a última fixação deixa a peça pronta
        Assert.Equal(new JobStockShape(StockShapeKind.Margins) { XMinus = 0, XPlus = 0, YMinus = 0, YPlus = 0, ZTop = 0, ZBottom = 0 }, chain.Items[3].Next);
    }

    [Fact]
    public void Mudou_uma_operacao_o_bruto_das_seguintes_muda_e_o_resto_e_reaproveitado()
    {
        CamJob job = Four();
        CamFixtureChain before = CamFixtureChain.Compute(job, Machine(), Bank, Raw);
        Assert.All(CamFixtureChain.Compute(job, Machine(), Bank, Raw, previous: before).Items.Zip(before.Items), x => Assert.Same(x.Second, x.First));

        job = CamFixtures.Open(job, 1);
        job.Operations[1] = job.Operations[1] with { Enabled = false }; // sem as pontas
        CamFixtureChain after = CamFixtureChain.Compute(job, Machine(), Bank, Raw, previous: before);
        Assert.Same(before.Items[0], after.Items[0]);
        Assert.Equal([(85, 35, 55), (85, 52.5, 35), (85, 32.5, 52.5), (85, 50, 32.5)], after.Items.Select(i => Size(i.Job)));
    }

    [Fact]
    public void Programa_unico_para_com_m00_na_posicao_de_parada_e_chama_tudo_de_novo()
    {
        string text = CamFixtureChain.Compute(Four(count: 2), Machine(), Bank, Raw).Whole.Program;
        List<string> lines = [.. text.Split('\n').Select(l => l.Trim())];
        int stop = lines.FindIndex(l => l.StartsWith("M00", StringComparison.Ordinal));
        Assert.Equal(["M5", "G91 G28 Z0", "G90", "G0 G53 Y0.", "M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)", "(FIXACAO 2: GIRO X-90, G55 EM X0 Y-15. Z-25. DO G54)", "G55"], lines.GetRange(stop - 4, 7));
        List<string> after = lines.GetRange(stop + 3, lines.Count - stop - 3);
        Assert.StartsWith("T1 M6", after[1]); // depois do nome da operação
        Assert.Contains(after, l => l.StartsWith("S2000 M3", StringComparison.Ordinal));
        Assert.Contains(after, l => l.Contains("G43", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith("M00", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith("M30", StringComparison.Ordinal));
        Assert.DoesNotContain(after, l => l.Contains("G53", StringComparison.Ordinal)); // no fim do programa fica desmarcado
    }

    [Fact]
    public void Siemens_para_com_m0_e_o_zero_da_maquina_sem_corretor()
    {
        string text = CamFixtureChain.Compute(Four(CamDialect.Siemens, 2), Machine(-100, 0), Bank, Raw).Whole.Program;
        List<string> lines = [.. text.Split('\n').Select(l => l.Trim())];
        int stop = lines.FindIndex(l => l.StartsWith("M0 ;", StringComparison.Ordinal));
        Assert.Equal("M0 ; FIXACAO 2 - FACE 1 NO MORDENTE FIXO", lines[stop]);
        Assert.Equal("; FIXACAO 2: GIRO X-90, G55 EM X0 Y-15 Z-25 DO G54", lines[stop + 1]);
        Assert.Equal("G55", lines[stop + 2]);
        Assert.StartsWith("G0 G53 X-100", lines[stop - 1]);
        Assert.Contains("G0 G53 Z0 D0", lines.GetRange(stop - 4, 4));
    }

    [Fact]
    public void Sem_posicao_de_parada_so_o_z_sai_e_a_tela_avisa()
    {
        CamJob job = Four(count: 2);
        CamFixtureChain chain = CamFixtureChain.Compute(job, Machine(null, null), Bank, Raw);
        Assert.True(chain.Whole.Ok);
        Assert.DoesNotContain("G53", chain.Whole.Program);
        Assert.Contains(CamFixtures.Warnings(job, null), w => w.Text.Contains("posição de parada", StringComparison.Ordinal));
        Assert.DoesNotContain(CamFixtures.Warnings(job, Machine()), w => w.Text.Contains("posição de parada", StringComparison.Ordinal));
    }

    [Fact]
    public void Parada_no_fim_do_programa_so_quando_marcada()
    {
        MachineProfile machine = Machine();
        machine.ParkAtStop = false;
        machine.ParkAtEnd = true;
        List<string> lines = [.. CamFixtureChain.Compute(Four(count: 2), machine, Bank, Raw).Whole.Program.Split('\n').Select(l => l.Trim())];
        int park = lines.FindIndex(l => l.StartsWith("G0 G53 Y0", StringComparison.Ordinal));
        Assert.True(park > lines.FindIndex(l => l.StartsWith("M00", StringComparison.Ordinal)));
        Assert.Single(lines, l => l.StartsWith("G0 G53", StringComparison.Ordinal));
    }

    [Fact]
    public void Fixacao_nova_sem_posicao_confirmada_e_g5x_repetido_travam()
    {
        CamJob job = Four(count: 2);
        CamFixtures.SetTurns(CamFixtures.Add(job), [ModelTurn.XMinus90]); // o original não muda
        Assert.Equal(2, CamFixtures.Count(job));

        job.WorkOffset = 54;
        Assert.Contains(CamFixtureChain.Compute(job, Machine(), Bank, Raw).Whole.Errors, e => e.Contains("mesmo G54", StringComparison.Ordinal));
        job.Fixtures = job.Fixtures! with { Split = true };
        Assert.DoesNotContain(CamFixtures.PlanProblems(job), e => e.Contains("mesmo G54", StringComparison.Ordinal));

        CamJob next = CamFixtures.Add(job);
        Assert.Null(next.WorkOffset);
        Assert.Contains(CamFixtures.PlaceMissing, CamFixtures.OwnProblems(next));
        Assert.Contains(CamFixtureChain.Compute(next, Machine(), Bank, Raw).Whole.Errors, e => e.StartsWith("Fixação 3: ", StringComparison.Ordinal));
    }

    [Fact]
    public void Giros_novos_acompanham_as_faces()
    {
        CamJob job = Four();
        Assert.Equal("Face 1 no mordente fixo, face 2 para cima, face 4 no apoio", CamFixtures.PlaceText(job, 1));
        Assert.Equal("FIXACAO 3 - FACE 2 NO MORDENTE FIXO", CamFixtures.StopText(job, 2));
        Assert.Equal(new Point3(-1, 2, -3), TriangleMesh.Turn(ModelTurn.FlipY, new Point3(1, 2, 3)));
        Assert.Equal(new Point3(-2, 1, 3), TriangleMesh.Turn(ModelTurn.ZPlus90, new Point3(1, 2, 3)));
        Assert.Equal(new Point3(2, -1, 3), TriangleMesh.Turn(ModelTurn.ZMinus90, new Point3(1, 2, 3)));
        Assert.Empty(CamFixtures.Shortest([ModelTurn.ZPlus90, ModelTurn.ZMinus90]));
        Assert.Single(CamFixtures.Shortest([ModelTurn.XPlus90, ModelTurn.XPlus90]));
    }

    [Fact]
    public void Pela_face_leva_a_face_ao_destino_e_rodar_nao_a_tira_de_la()
    {
        // topo no mordente fixo = o mesmo que girar X −90°
        Assert.Equal([ModelTurn.XMinus90], CamFixtures.PlaceFace([], new Point3(0, 0, 1), FixtureTarget.FixedJaw));
        Point3[] normals = [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
        foreach (Point3 normal in normals)
        {
            foreach ((FixtureTarget target, Point3 to) in new[] { (FixtureTarget.FixedJaw, new Point3(0, 1, 0)), (FixtureTarget.Support, new Point3(0, 0, -1)), (FixtureTarget.Up, new Point3(0, 0, 1)) })
            {
                IReadOnlyList<ModelTurn> turns = CamFixtures.PlaceFace([], normal, target)!;
                Assert.True(turns.Aggregate(normal, (p, t) => TriangleMesh.Turn(t, p)).DistanceTo(to) < 1e-9);
                Assert.True(CamFixtures.Spin(turns, target, true).Aggregate(normal, (p, t) => TriangleMesh.Turn(t, p)).DistanceTo(to) < 1e-9);
            }
        }

        Assert.Null(CamFixtures.PlaceFace([], new Point3(0, 0.7, 0.7), FixtureTarget.Support));
    }

    [Fact]
    public void So_gira_fixacao_sem_operacao_e_a_quarta_volta_nao_mexe_nas_outras()
    {
        CamJob job = Four();
        Assert.Contains("fixação 4", CamFixtures.CannotTurn(job));
        Assert.Throws<InvalidOperationException>(() => CamFixtures.SetTurns(job, []));
        job = CamFixtures.RemoveLast(job);
        Assert.Equal((3, 2), (CamFixtures.Count(job), CamFixtures.Index(job)));
        Assert.Single(CamFixtures.All(CamFixtures.RemoveLast(CamFixtures.RemoveLast(job))));
        Assert.Null(CamFixtures.RemoveLast(CamFixtures.RemoveLast(job)).Fixtures);
    }

    [Fact]
    public void Arquivo_guarda_as_fixacoes_e_nao_depende_de_qual_esta_aberta()
    {
        CamJob job = Four();
        string json = CamJobJson.ToJson(job);
        Assert.Equal(json, CamJobJson.ToJson(CamFixtures.Open(job, 0)));
        JobLoadResult back = CamJobJson.FromJson(json);
        Assert.True(back.Ok, back.Error);
        Assert.Equal(json, CamJobJson.ToJson(back.Job!));
        Assert.Equal(CamFixtureChain.Compute(job, Machine(), Bank, Raw).Whole.Program, CamFixtureChain.Compute(back.Job!, Machine(), Bank, Raw).Whole.Program);
        Assert.False(CamJobJson.FromJson(json.Replace("\"XMinus90\"", "\"Torto\"", StringComparison.Ordinal)).Ok);
        Assert.DoesNotContain("fixtures", CamJobJson.ToJson(First()));
        // versão 13: o app anterior (12) recusa, em vez de abrir só com a primeira fixação; com uma só, a versão de antes
        Assert.Contains("\n  \"version\": 13,", json.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.DoesNotContain("\"version\": 13", CamJobJson.ToJson(First()), StringComparison.Ordinal);
    }

    [Fact]
    public void Posicao_de_parada_volta_do_perfil_e_perfil_antigo_abre_vazio()
    {
        MachineProfile back = MachineProfileJson.Parse(MachineProfileJson.Serialize(Machine(-250.5, 0))).Profile!;
        Assert.Equal((-250.5, 0d, true, false), (back.ParkX, back.ParkY, back.ParkAtStop, back.ParkAtEnd));
        Assert.Null(Machine(null, null).Clone().ParkY);
        Assert.Equal(-250.5, back.Clone().ParkX);
    }

    [Fact]
    public void Fixacao_sem_esquadro_e_contorno_na_ponta_avisam()
    {
        CamJob job = Four(count: 2);
        Assert.Contains(CamFixtures.Warnings(job, Machine()), w => w.Operation == 1 && w.Text.Contains("batente", StringComparison.Ordinal));
        Assert.DoesNotContain(CamFixtures.Warnings(job, Machine()), w => w.Text.Contains("esquadro", StringComparison.Ordinal));
        CamJob ends = CamFixtures.Add(First());
        CamFixtures.SetTurns(ends, [ModelTurn.YPlus90]); // a face 1 vai para o lado, solta
        CamFixtures.Confirm(ends);
        Assert.Contains(CamFixtures.Warnings(ends, Machine()), w => w.Text.Contains("esquadro", StringComparison.Ordinal));
    }

    [Fact]
    public void Desenho_dxf_nao_ganha_fixacao_nova()
    {
        CamJob job = First();
        job.PartStep = null;
        Assert.Contains("STEP", CamFixtures.CannotAdd(job));
    }
}
