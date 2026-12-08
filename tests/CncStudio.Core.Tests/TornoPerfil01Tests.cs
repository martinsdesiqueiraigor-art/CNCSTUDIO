using System.Globalization;
using System.Text;
using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-PERFIL-01: contornos de fora, furo e face no trabalho; cada operação escolhe modo, trechos e limites de Z.</summary>
public class TornoPerfil01Tests
{
    // ---------------------------------------------------------------- F1: contornos, nomes, DXF e arquivo

    private static Point2 P(double z, double r) => new(z, r);

    /// <summary>Furo da T1 em (Z, raio), da face rumo ao fundo: chanfro 0,5, Ø18 × 15, ombro, Ø12 e ponta 118°.</summary>
    internal static List<Segment2> BoreChain() =>
    [
        Segment2.Line(P(0, 9.5), P(-0.5, 9)),
        Segment2.Line(P(-0.5, 9), P(-15, 9)),
        Segment2.Line(P(-15, 9), P(-15, 6)),
        Segment2.Line(P(-15, 6), P(-30, 6)),
        Segment2.Line(P(-30, 6), P(-33.605, 0)),
    ];

    /// <summary>Face da T1, do contorno de fora (Ø28) para o furo (Ø19), com o canal de face Ø21 a Ø27 × 3.</summary>
    internal static List<Segment2> FaceChain() =>
    [
        Segment2.Line(P(0, 14), P(0, 13.5)),
        Segment2.Line(P(0, 13.5), P(-3, 13.5)),
        Segment2.Line(P(-3, 13.5), P(-3, 10.5)),
        Segment2.Line(P(-3, 10.5), P(0, 10.5)),
        Segment2.Line(P(0, 10.5), P(0, 9.5)),
    ];

    private static string N(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    internal static string Dxf(IEnumerable<(string Layer, Segment2 Seg)> items, double yScale = 1)
    {
        var sb = new StringBuilder("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        foreach ((string layer, Segment2 g) in items)
        {
            if (!g.IsArc)
            {
                sb.Append($"0\nLINE\n8\n{layer}\n10\n{N(g.Start.X)}\n20\n{N(g.Start.Y * yScale)}\n30\n0\n11\n{N(g.End.X)}\n21\n{N(g.End.Y * yScale)}\n31\n0\n");
                continue;
            }

            (Point2 from, Point2 to) = g.Ccw ? (g.Start, g.End) : (g.End, g.Start);
            double a0 = Math.Atan2(from.Y - g.Center.Y, from.X - g.Center.X) * 180 / Math.PI, a1 = Math.Atan2(to.Y - g.Center.Y, to.X - g.Center.X) * 180 / Math.PI;
            sb.Append($"0\nARC\n8\n{layer}\n10\n{N(g.Center.X)}\n20\n{N(g.Center.Y * yScale)}\n30\n0\n40\n{N(g.Radius)}\n50\n{N((a0 + 360) % 360)}\n51\n{N((a1 + 360) % 360)}\n");
        }

        return sb.Append("0\nENDSEC\n0\nEOF\n").ToString();
    }

    private static void SamePoints(IReadOnlyList<Segment2> expected, LatheProfile? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Count, actual!.Segments.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.True(expected[i].Start.DistanceTo(actual.Segments[i].Start) < 1e-6, $"início do trecho {i + 1}");
            Assert.True(expected[i].End.DistanceTo(actual.Segments[i].End) < 1e-6, $"fim do trecho {i + 1}");
        }
    }

    [Fact]
    public void Dxf_de_hoje_da_so_o_contorno_de_fora()
    {
        // o DXF de antes da PERFIL-01: só a camada PERFIL com o contorno de fora
        LatheContourSet? set = LatheContours.FromDxf(Dxf(T1Part.Profile().Segments.Select(s => ("PERFIL", s))), false, out string? error);
        Assert.Null(error);
        Assert.Equal(7, set!.Outside!.Segments.Count);
        Assert.Null(set.Bore);
        Assert.Null(set.Face);
    }

    [Fact]
    public void Dxf_sem_camada_conhecida_da_a_cadeia_inteira_como_contorno_de_fora()
    {
        string dxf = Dxf(T1Part.Profile().Segments.Select(s => ("0", s)));
        LatheContourSet? set = LatheContours.FromDxf(dxf, false, out string? error);
        Assert.Null(error);
        SamePoints([.. T1Part.Profile().Segments], set!.Outside);
        Assert.Null(set.Bore);
    }

    [Fact]
    public void Dxf_por_camadas_da_os_tres_contornos()
    {
        var items = T1Part.Profile().Segments.Select(s => ("fora", s))
            .Concat(BoreChain().Select(s => ("FURO", s)))
            .Concat(FaceChain().Select(s => ("Face", s)))
            .Append(("COTAS", Segment2.Line(P(10, 40), P(20, 40))));
        LatheContourSet? set = LatheContours.FromDxf(Dxf(items), false, out string? error);
        Assert.Null(error);
        SamePoints([.. T1Part.Profile().Segments], set!.Outside);
        SamePoints(BoreChain(), set.Bore);
        SamePoints(FaceChain(), set.Face);
        Assert.Contains("Camada COTAS ignorada.", set.Warnings);
    }

    [Fact]
    public void Dxf_de_meia_secao_divide_na_face_da_frente()
    {
        // uma cadeia só: ponta da broca → furo → face → contorno de fora (sem os trechos sobre o eixo)
        List<Segment2> bore = BoreChain();
        var chain = bore.AsEnumerable().Reverse().Select(s => Segment2.Line(s.End, s.Start))
            .Concat(FaceChain().AsEnumerable().Reverse().Select(s => Segment2.Line(s.End, s.Start)))
            .Concat(T1Part.Profile().Segments)
            .Prepend(Segment2.Line(P(-40, 0), P(-33.605, 0)));
        LatheContourSet? set = LatheContours.FromDxf(Dxf(chain.Select(s => ("0", s))), false, out string? error);
        Assert.Null(error);
        SamePoints([.. T1Part.Profile().Segments], set!.Outside);
        SamePoints(FaceChain(), set.Face);
        SamePoints(BoreChain(), set.Bore);
    }

    [Fact]
    public void Y_em_diametro_vale_para_os_tres()
    {
        var items = T1Part.Profile().Segments.Where(s => !s.IsArc).Select(s => ("FORA", s))
            .Concat(BoreChain().Select(s => ("FURO", s)))
            .Concat(FaceChain().Select(s => ("FACE", s)));
        LatheContourSet? raio = LatheContours.FromDxf(Dxf(items), false, out _);
        LatheContourSet? diam = LatheContours.FromDxf(Dxf(items, 2), true, out string? error);
        Assert.Null(error);
        SamePoints([.. raio!.Bore!.Segments], diam!.Bore);
        SamePoints([.. raio.Face!.Segments], diam.Face);
        SamePoints([.. raio.Outside!.Segments], diam.Outside);
    }

    [Fact]
    public void Nomes_dos_trechos_da_T1()
    {
        Assert.Equal(
            ["Chanfro 1 × 45°", "Cilindro Ø30", "Raio R2", "Ombro Ø34 → Ø40", "Cilindro Ø40", "Cone Ø40 → Ø46", "Cilindro Ø46"],
            LatheContours.SegmentNames(T1Part.Profile(), LatheContourKind.Outside));
        Assert.Equal(
            ["Chanfro 0,5 × 45°", "Cilindro Ø18", "Ombro Ø18 → Ø12", "Cilindro Ø12", "Cone Ø12 → Ø0"],
            LatheContours.SegmentNames(new LatheProfile(BoreChain()), LatheContourKind.Bore));
        Assert.Equal("Face Ø28 → Ø27", LatheContours.SegmentName(FaceChain()[0], LatheContourKind.Face));
        Assert.Equal("Contorno de fora (7 trechos)", LatheContours.TitleOf(LatheContourKind.Outside, T1Part.Profile()));
        Assert.Equal("Furo (5 trechos)", LatheContours.TitleOf(LatheContourKind.Bore, new LatheProfile(BoreChain())));
    }

    [Fact]
    public void Arquivo_com_furo_e_face_vai_e_volta()
    {
        LatheJob job = T1Part.Job();
        job.Bore = new LatheProfile(BoreChain());
        job.FaceProfile = new LatheProfile(FaceChain());
        LatheJob back = LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job!;
        SamePoints(BoreChain(), back.Bore);
        SamePoints(FaceChain(), back.FaceProfile);
        Assert.Equal(LatheJobJson.ToJson(job), LatheJobJson.ToJson(back));
    }

    [Fact]
    public void Dxf_da_T1_da_os_tres_contornos()
    {
        LatheContourSet? set = LatheContours.FromDxf(T1Part.Read("T1.dxf"), false, out string? error);
        Assert.Null(error);
        SamePoints([.. T1Part.Profile().Segments], set!.Outside);
        SamePoints([.. T1Part.BoreProfile().Segments], set.Bore);
        SamePoints([.. T1Part.FaceProfile().Segments], set.Face);
    }

    [Fact]
    public void Arquivo_sem_furo_nao_escreve_as_chaves()
    {
        LatheJob job = T1Part.Job();
        job.Bore = null;
        job.FaceProfile = null;
        job.Operations.RemoveAt(Bore);
        string json = LatheJobJson.ToJson(job);
        Assert.DoesNotContain("\"bore\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"faceProfile\"", json, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- F2: região da operação (modo, trechos e limites)

    private const int Rough = 1; // índice do DESBASTE EXTERNO no T1

    private const int Bore = 7; // INTERNO D18, depois do FURO D12 (o sangramento fica por último)

    private static LatheJob WithRegion(LatheRegion? region, NoseCompensation comp = NoseCompensation.None, int op = Rough)
    {
        LatheJob job = T1Part.Job();
        LatheOperationSpec s = job.Operations[op];
        job.Operations[op] = s with { Turning = s.Turning! with { Region = region, Compensation = comp } };
        return job;
    }

    private static LatheOpResult Item(LatheJob job, int op = Rough) => LatheJobBuilder.BuildOperations(job)[op];

    private static LatheProfile CycleProfile(LatheJob job, int op = Rough)
    {
        LatheOpResult item = Item(job, op);
        Assert.True(item.Ok, item.Error);
        return item.Result!.Operation!.Cycle!.Profile;
    }

    private static void Near(Point2 expected, Point2 actual) =>
        Assert.True(expected.DistanceTo(actual) < 1e-6, $"esperado ({expected.X}; {expected.Y}), veio ({actual.X}; {actual.Y})");

    [Fact]
    public void Perfil_completo_gera_igual()
    {
        string today = LatheJobBuilder.Build(T1Part.Job()).Program;
        LatheJob job = T1Part.Job();
        LatheOperationSpec s = job.Operations[Rough];
        job.Operations[Rough] = s with { Turning = s.Turning! with { Region = new LatheRegion() } };
        Assert.Equal(today, LatheJobBuilder.Build(job).Program);
        // região completa não vai para o arquivo: volta como null
        Assert.Null(LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job!.Operations[Rough].Turning!.Region);
    }

    [Fact]
    public void Trechos_2_a_5_cortam_so_entre_Z_menos_1_e_menos_45()
    {
        LatheProfile p = CycleProfile(WithRegion(new LatheRegion(2, 5)));
        Near(P(-1, 15), p.Start);
        Near(P(-45, 20), p.End);
        Assert.All(p.Segments.SelectMany(g => g.Sample(0.01)), q => Assert.InRange(q.X, -45 - 1e-6, -1 + 1e-6));
    }

    [Fact]
    public void Z_de_tras_menos_30_para_em_menos_30()
    {
        LatheProfile p = CycleProfile(WithRegion(new LatheRegion(2, 5, ZBack: -30)));
        Near(P(-1, 15), p.Start);
        Near(P(-30, 20), p.End);
    }

    [Fact]
    public void Limite_no_meio_do_cone_divide_no_Z_exato()
    {
        LatheProfile p = CycleProfile(WithRegion(new LatheRegion(ZBack: -50)));
        Near(P(-50, 21.5), p.End);
        Near(P(0, 14), p.Start);
    }

    [Fact]
    public void Limite_no_meio_do_arco_divide_no_circulo()
    {
        // arco R2 de Z−23 (R15) a Z−25 (R17), centro (−23; 17): em Z−24 o raio é 17 − √3
        LatheRegionPiece? piece = LatheRegions.Cut(T1Part.Profile(), new LatheRegion(ZBack: -24), false, out string? error);
        Assert.Null(error);
        Near(P(-24, 17 - Math.Sqrt(3)), piece!.Piece.End);
        Assert.True(piece.Piece.Segments[^1].IsArc);
    }

    [Fact]
    public void Fim_no_canto_concavo_com_TNR_nao_corta_a_mais()
    {
        LatheProfile contour = T1Part.Profile();
        LatheRegionPiece piece = LatheRegions.Cut(contour, new LatheRegion(2, 5), false, out _)!;
        NoseCompensationResult r = LatheNoseCompensation.Apply(piece.Split, 0.8, false, LatheToolReference.NoseCenter, piece.First, piece.Last, piece.AtStart, piece.AtEnd);
        Assert.Null(r.Error);
        var part = contour.Segments.SelectMany(g => g.Sample(0.005)).ToList();
        foreach (Point2 c in r.Profile!.Segments.SelectMany(g => g.Sample(0.02)))
        {
            Assert.True(part.Min(q => q.DistanceTo(c)) >= 0.8 - 0.01, $"centro ({c.X}; {c.Y}) a menos de R da peça");
        }

        // e o pedaço com a compensação no computador gera (ponta teórica, como a T1)
        Assert.True(Item(WithRegion(new LatheRegion(2, 5), NoseCompensation.Computer)).Ok);
    }

    [Fact]
    public void Entrada_pela_frente_que_corta_a_peca_da_erro()
    {
        var contour = new LatheProfile([Segment2.Line(P(0, 12), P(-5, 12)), Segment2.Line(P(-5, 12), P(-5, 10)), Segment2.Line(P(-5, 10), P(-20, 10))]);
        Assert.Null(LatheRegions.Cut(contour, new LatheRegion(3, 3), false, out string? error));
        Assert.Equal(LatheRegions.FrontGouge, error);
        Assert.NotNull(LatheRegions.Cut(contour, new LatheRegion(1, 3), false, out _));
    }

    [Fact]
    public void Trechos_inexistentes_dao_erro()
    {
        Assert.Null(LatheRegions.Cut(T1Part.Profile(), new LatheRegion(To: 9), false, out string? error));
        Assert.Equal("Os trechos 8 a 9 não existem no contorno (7 trechos).", error);
        Assert.Equal(error, Item(WithRegion(new LatheRegion(To: 9))).Error);
    }

    [Fact]
    public void Limites_trocados_e_sem_trecho_e_salteados_dao_erro()
    {
        Assert.Null(LatheRegions.Cut(T1Part.Profile(), new LatheRegion(ZFront: -10, ZBack: -5), false, out string? e1));
        Assert.Equal(LatheRegions.LimitsSwapped, e1);
        Assert.Null(LatheRegions.Cut(T1Part.Profile(), new LatheRegion(1, 1, ZFront: -3, ZBack: -5), false, out string? e2));
        Assert.Equal(LatheRegions.NoneInLimits, e2);
        Assert.Null(LatheRegions.FromChecked([1, 3], out string? e3));
        Assert.Equal(LatheRegions.NotContiguous, e3);
        Assert.Equal((2, 5), LatheRegions.FromChecked([5, 2, 3, 4], out _));
    }

    private static LatheOperationSpec Internal(LatheRegion? region, NoseCompensation comp = NoseCompensation.None)
    {
        LatheTool t7 = new(7, "Barra interna R0.4", 150, 3000) { NoseRadius = 0.4, Reference = LatheToolReference.TheoreticalTip, Hand = LatheToolHand.Right };
        return new LatheOperationSpec(LatheOpKind.Turning, t7)
        {
            Label = "INTERNO D18", SafeZ = 50, SafeDiameter = 80, Clearance = 2,
            Turning = new TurningParams(12, true, Rough: true, Finish: true, Clearance: 2, DepthOfCut: 1, Retract: 0.5, AllowanceR: 0.2, AllowanceZ: 0.1, RoughFeed: 0.15, FinishFeed: 0.08)
            { Region = region, Compensation = comp },
        };
    }

    [Fact]
    public void Interno_com_regiao_sem_furo_da_erro_e_o_antigo_usa_o_perfil()
    {
        LatheJob job = T1Part.Job();
        job.Bore = null;
        Assert.Equal(LatheRegions.NoBore, LatheJobBuilder.BuildOperations(job)[Bore].Error);
        Assert.Same(job.Profile, job.ContourFor(Internal(null)));
    }

    [Fact]
    public void Interno_do_furo_da_T1()
    {
        LatheJob job = T1Part.Job();
        job.Operations[Bore] = Internal(new LatheRegion(1, 3));
        LatheProfile p = CycleProfile(job, Bore);
        Near(P(0, 9.5), p.Start);
        Near(P(-15, 6), p.End);
        Assert.All(p.Segments.SelectMany(g => g.Sample(0.01)), q => Assert.InRange(q.Y, 6 - 1e-6, 9.5 + 1e-6));

        job.Operations[Bore] = Internal(new LatheRegion(1, 3), NoseCompensation.Computer);
        Assert.True(Item(job, Bore).Ok, Item(job, Bore).Error);
        // o furo inteiro desce até a ponta da broca (Ø0): o pré-furo Ø12 não cabe
        job.Operations[Bore] = Internal(null);
        Assert.False(Item(job, Bore).Ok);
    }

    [Fact]
    public void Regiao_vai_e_volta_no_arquivo()
    {
        LatheJob job = WithRegion(new LatheRegion(2, 5, ZFront: 0, ZBack: -48), NoseCompensation.Computer);
        string json = LatheJobJson.ToJson(job);
        Assert.Contains("\"region\"", json, StringComparison.Ordinal);
        LatheJob back = LatheJobJson.FromJson(json).Job!;
        Assert.Equal(new LatheRegion(2, 5, 0, -48), back.Operations[Rough].Turning!.Region);
        Assert.Equal(json, LatheJobJson.ToJson(back));
    }

    [Fact]
    public void Limite_com_texto_fica_pendente()
    {
        LatheJob job = T1Part.Job();
        job.Operations[Rough] = job.Operations[Rough] with { MissingFields = ["Z de trás"] };
        LatheOpResult item = Item(job);
        Assert.False(item.Ok);
        Assert.Equal("Falta Z de trás", item.Error);
    }

    [Fact]
    public void Linha_Info_descreve_o_pedaco()
    {
        Assert.Equal("trechos 2 a 5 (Z−1 a Z−45)", LatheRegions.Describe(T1Part.Profile(), new LatheRegion(2, 5), false));
        Assert.Equal("perfil completo", LatheRegions.Describe(T1Part.Profile(), null, false));
    }
}
