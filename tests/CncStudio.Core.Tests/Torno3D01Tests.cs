using System.Buffers.Binary;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-3D-01: perfil do torno a partir da malha de uma peça de revolução.</summary>
public class Torno3D01Tests
{
    /// <summary>Gira o polígono (Z, raio) fechado em volta do eixo, com <paramref name="n"/> meridianos; centro do eixo em <paramref name="at"/>.</summary>
    internal static List<(Point3, Point3, Point3)> Revolve(IReadOnlyList<Point2> polygon, int n, RevolutionAxis axis = RevolutionAxis.Z, Point3 at = default)
    {
        Point3 P(Point2 q, int k)
        {
            double a = 2 * Math.PI * k / n, u = q.Y * Math.Cos(a), v = q.Y * Math.Sin(a);
            Point3 local = axis switch
            {
                RevolutionAxis.X => new Point3(q.X, u, v),
                RevolutionAxis.Y => new Point3(v, q.X, u),
                _ => new Point3(u, v, q.X),
            };
            return local + at;
        }

        var tris = new List<(Point3, Point3, Point3)>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Point2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            for (int k = 0; k < n; k++)
            {
                Point3 a0 = P(a, k), a1 = P(a, k + 1), b0 = P(b, k), b1 = P(b, k + 1);
                if (a.Y > 1e-12)
                {
                    tris.Add((a0, a1, b1));
                }

                if (b.Y > 1e-12)
                {
                    tris.Add((a0, b1, b0));
                }
            }
        }

        return tris;
    }

    private static List<Point2> Poly(params double[] zr) => [.. Enumerable.Range(0, zr.Length / 2).Select(i => new Point2(zr[2 * i], zr[(2 * i) + 1]))];

    /// <summary>Polígono da meia seção da T1 (frente em Z0, peça até Z-70), com o raio R2 em 18 pedaços.</summary>
    internal static List<Point2> T1Polygon()
    {
        var p = new List<Point2>();
        foreach (Segment2 s in T1Part.FaceProfile().Segments.Concat(T1Part.BoreProfile().Segments))
        {
            p.Add(s.Start);
        }

        p.Add(new Point2(-33.605, 0));
        p.Add(new Point2(-70, 0));
        foreach (Segment2 s in T1Part.Profile().Segments.Reverse())
        {
            if (!s.IsArc)
            {
                p.Add(s.End);
                continue;
            }

            // arco do fim ao início, em 18 passos
            double a0 = Math.Atan2(s.End.Y - s.Center.Y, s.End.X - s.Center.X), a1 = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X);
            double sweep = a1 - a0;
            if (sweep > Math.PI)
            {
                sweep -= 2 * Math.PI;
            }
            else if (sweep < -Math.PI)
            {
                sweep += 2 * Math.PI;
            }

            for (int k = 0; k < 18; k++)
            {
                double a = a0 + (sweep * k / 18);
                p.Add(new Point2(s.Center.X + (s.Radius * Math.Cos(a)), s.Center.Y + (s.Radius * Math.Sin(a))));
            }
        }

        return p;
    }

    internal static byte[] BinaryStl(IReadOnlyList<(Point3 A, Point3 B, Point3 C)> tris)
    {
        byte[] data = new byte[84 + (50 * tris.Count)];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(80, 4), (uint)tris.Count);
        int o = 84;
        foreach (var (a, b, c) in tris)
        {
            o += 12;
            foreach (Point3 p in new[] { a, b, c })
            {
                BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(o, 4), (float)p.X);
                BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(o + 4, 4), (float)p.Y);
                BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(o + 8, 4), (float)p.Z);
                o += 12;
            }

            o += 2;
        }

        return data;
    }

    private static void SameProfile(LatheProfile expected, LatheProfile? actual, double tol = 0.01)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Segments.Count, actual.Segments.Count);
        for (int i = 0; i < expected.Segments.Count; i++)
        {
            Segment2 e = expected.Segments[i], a = actual.Segments[i];
            Assert.True(e.Start.DistanceTo(a.Start) <= tol && e.End.DistanceTo(a.End) <= tol, $"trecho {i + 1}: esperado {e.Start}→{e.End}, veio {a.Start}→{a.End}");
            Assert.Equal(e.IsArc, a.IsArc);
            if (e.IsArc)
            {
                Assert.Equal(e.Radius, a.Radius, 2);
                Assert.Equal(e.Ccw, a.Ccw);
            }
        }
    }

    [Fact]
    public void CilindroMacicoDaFaceEContornoDeFora()
    {
        var mesh = new TriangleMesh(Revolve(Poly(0, 0, 0, 20, -50, 20, -50, 0), 36));
        LatheRevolutionResult r = LatheRevolution.FromMesh(mesh);
        Assert.True(r.Ok, r.Error);
        Assert.Equal(RevolutionAxis.Z, r.Axis);
        SameProfile(new LatheProfile([Segment2.Line(new Point2(0, 20), new Point2(-50, 20))]), r.Contours!.Outside);
        Assert.Null(r.Contours.Bore);
        Assert.NotNull(r.Contours.Face);
        Assert.Empty(r.Contours.Warnings);
    }

    [Theory]
    [InlineData(RevolutionAxis.X)]
    [InlineData(RevolutionAxis.Y)]
    public void AchaOEixoSozinhoEViraAPeca(RevolutionAxis axis)
    {
        // eixo com degrau: Ø20 × 10 na frente (Z alto) e Ø40 × 30 atrás, fora da origem
        List<Point2> shaft = Poly(10, 0, 10, 10, 0, 10, 0, 20, -30, 20, -30, 0);
        var mesh = new TriangleMesh(Revolve(shaft, 48, axis, new Point3(5, -7, 3)));
        LatheRevolutionResult r = LatheRevolution.FromMesh(mesh);
        Assert.True(r.Ok, r.Error);
        Assert.Equal(axis, r.Axis);
        SameProfile(new LatheProfile(
        [
            Segment2.Line(new Point2(0, 10), new Point2(-10, 10)),
            Segment2.Line(new Point2(-10, 10), new Point2(-10, 20)),
            Segment2.Line(new Point2(-10, 20), new Point2(-40, 20)),
        ]), r.Contours!.Outside);

        // virada: o Ø40 vai para a frente
        LatheRevolutionResult flipped = LatheRevolution.FromMesh(mesh, axis, flip: true);
        Assert.True(flipped.Ok, flipped.Error);
        Assert.Equal(20, flipped.Contours!.Outside!.Segments[0].Start.Y, 3);
    }

    [Fact]
    public void T1GiradaDaOMesmoPerfilDoDxf()
    {
        byte[] stl = BinaryStl(Revolve(T1Polygon(), 72));
        StlResult read = StlReader.Read(stl);
        Assert.True(read.Ok, read.Error);
        LatheRevolutionResult r = LatheRevolution.FromMesh(read.Mesh!);
        Assert.True(r.Ok, r.Error);
        LatheContourSet dxf = LatheContours.FromDxf(T1Part.Read("T1.dxf"), false, out string? error)!;
        Assert.Null(error);
        SameProfile(dxf.Outside!, r.Contours!.Outside);
        SameProfile(dxf.Bore!, r.Contours.Bore);
        SameProfile(dxf.Face!, r.Contours.Face);
        Assert.Empty(r.Contours.Warnings);
    }

    [Fact]
    public void ArquivoT1StlDaOMesmoPerfilDoDxf()
    {
        // T1.stl refeito na TORNO-3D-01 pelo gera_T1_stl.py: outra malha (2° por meridiano), feita fora do C#
        StlResult read = StlReader.Read(File.ReadAllBytes(T1Part.PathOf("T1.stl")));
        Assert.True(read.Ok, read.Error);
        LatheRevolutionResult r = LatheRevolution.FromMesh(read.Mesh!);
        Assert.True(r.Ok, r.Error);
        SameProfile(T1Part.Profile(), r.Contours!.Outside);
        SameProfile(T1Part.BoreProfile(), r.Contours.Bore);
        SameProfile(T1Part.FaceProfile(), r.Contours.Face);
    }

    [Fact]
    public void T1ComPerfilDoStlGeraOMesmoT1Nc()
    {
        LatheRevolutionResult r = LatheRevolution.FromMesh(StlReader.Read(File.ReadAllBytes(T1Part.PathOf("T1.stl"))).Mesh!);
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        job.Profile = r.Contours!.Outside;
        job.Bore = r.Contours.Bore;
        job.FaceProfile = r.Contours.Face;
        ToolBank bank = ToolBankJson.Parse(T1Part.Read("T1.casillas-ferramentas")).Bank!;
        LatheBuild build = LatheJobBuilder.Build(job, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Assert.Equal(T1Part.Read("T1.nc"), build.Program.Replace("\r\n", "\n"));
    }

    [Fact]
    public void FuroPassanteAbreOLacoNaFaceDeTras()
    {
        // bucha Ø40 × Ø20 × 30, furo passante
        var mesh = new TriangleMesh(Revolve(Poly(0, 10, 0, 20, -30, 20, -30, 10), 36));
        LatheRevolutionResult r = LatheRevolution.FromMesh(mesh);
        Assert.True(r.Ok, r.Error);
        SameProfile(new LatheProfile([Segment2.Line(new Point2(0, 20), new Point2(-30, 20))]), r.Contours!.Outside);
        SameProfile(new LatheProfile([Segment2.Line(new Point2(0, 10), new Point2(-30, 10))]), r.Contours.Bore);
        SameProfile(new LatheProfile([Segment2.Line(new Point2(0, 20), new Point2(0, 10))]), r.Contours.Face);
    }

    [Fact]
    public void RessaltoForaDoEixoViraAvisoEOCorteFogeDele()
    {
        // cilindro Ø40 × 50 com um ressalto (caixa) num lado, de Z-30 a Z-20
        List<(Point3, Point3, Point3)> tris = Revolve(Poly(0, 0, 0, 20, -50, 20, -50, 0), 36);
        tris.AddRange(Box(new Point3(15, -3, -30), new Point3(26, 3, -20)));
        LatheRevolutionResult r = LatheRevolution.FromMesh(new TriangleMesh(tris), RevolutionAxis.Z);
        Assert.True(r.Ok, r.Error);
        SameProfile(new LatheProfile([Segment2.Line(new Point2(0, 20), new Point2(-50, 20))]), r.Contours!.Outside);
        string warning = Assert.Single(r.Contours.Warnings);
        Assert.Contains("Não é de revolução entre Z-30 e Z-20", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void ModeloVazioOuDeLadoDaErro()
    {
        Assert.False(LatheRevolution.FromMesh(new TriangleMesh([])).Ok);

        // cilindro em Z lido como se o eixo fosse X
        var mesh = new TriangleMesh(Revolve(Poly(0, 0, 0, 20, -50, 20, -50, 0), 36));
        LatheRevolutionResult r = LatheRevolution.FromMesh(mesh, RevolutionAxis.X);
        Assert.False(r.Ok);
        Assert.Contains("Troque o eixo", r.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void JuntaPontosDoCirculoNumArcoEDaRetaNumaReta()
    {
        var pts = new List<Point2> { new(0, 0), new(5, 0), new(10, 0) };
        for (int k = 1; k <= 9; k++)
        {
            double a = -Math.PI / 2 + (Math.PI / 2 * k / 9);
            pts.Add(new Point2(10 + (5 * Math.Cos(a)), 5 + (5 * Math.Sin(a))));
        }

        List<Segment2> fit = LatheRevolution.Fit(pts, 0.01);
        Assert.Equal(2, fit.Count);
        Assert.False(fit[0].IsArc);
        Assert.True(fit[1].IsArc);
        Assert.Equal(5, fit[1].Radius, 6);
        Assert.True(fit[1].Ccw);
    }

    [Fact]
    public void TrabalhoGuardaEReabreAOrigem3D()
    {
        LatheJob job = T1Part.Job();
        job.Model = new LatheModelSource("T1.stl", RevolutionAxis.Y, true);
        string json = LatheJobJson.ToJson(job);
        Assert.Contains("\"model\"", json, StringComparison.Ordinal);
        LatheJob back = LatheJobJson.FromJson(json).Job!;
        Assert.Equal(job.Model, back.Model);
        Assert.Equal(json, LatheJobJson.ToJson(back));
    }

    [Fact]
    public void TrabalhoSemModeloRegravaIgual()
    {
        string text = T1Part.Read("T1.casillas-job");
        LatheJob job = LatheJobJson.FromJson(text).Job!;
        Assert.Null(job.Model);
        Assert.DoesNotContain("\"model\"", LatheJobJson.ToJson(job), StringComparison.Ordinal);
    }

    [Fact]
    public void EixoDesconhecidoNoArquivoDaErro()
    {
        string json = LatheJobJson.ToJson(T1Part.Job()).Replace("\"profile\"", "\"model\": { \"file\": \"a.stl\", \"axis\": \"W\" },\n  \"profile\"", StringComparison.Ordinal);
        Assert.Null(LatheJobJson.FromJson(json).Job);
    }

    private static IEnumerable<(Point3, Point3, Point3)> Box(Point3 lo, Point3 hi)
    {
        Point3 V(int i) => new((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z);
        int[][] faces = [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]];
        foreach (int[] f in faces)
        {
            yield return (V(f[0]), V(f[1]), V(f[2]));
            yield return (V(f[0]), V(f[2]), V(f[3]));
        }
    }
}
