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
        LatheContourSet? set = LatheContours.FromDxf(T1Part.Read("T1.dxf"), false, out string? error);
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
    public void Arquivo_sem_furo_nao_escreve_as_chaves()
    {
        string json = LatheJobJson.ToJson(T1Part.Job());
        Assert.DoesNotContain("\"bore\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"faceProfile\"", json, StringComparison.Ordinal);
    }
}
