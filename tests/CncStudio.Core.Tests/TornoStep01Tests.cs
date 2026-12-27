using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-STEP-01: peça de revolução com furos fora do eixo, e bruto menor que a peça.</summary>
public class TornoStep01Tests
{
    /// <summary>
    /// Flange em Z: disco Ø100 de Z0 a Z10, cubo Ø44 até Z26, furo Ø24 passante e <paramref name="holes"/> furos Ø9 em Ø70. As faces do
    /// disco são recortadas de verdade em volta dos furos (como a malha do STEP).
    /// </summary>
    internal static TriangleMesh Flange(int holes)
    {
        const int n = 72, hn = 24;
        const double pitch = 35, hr = 4.5;
        var tris = new List<(Point3, Point3, Point3)>();
        Point3 P(double r, double a, double z) => new(r * Math.Cos(a), r * Math.Sin(a), z);
        void Quad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            tris.Add((a, b, c));
            tris.Add((a, c, d));
        }

        void Wall(double r, double z0, double z1)
        {
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * k / n, b = 2 * Math.PI * (k + 1) / n;
                Quad(P(r, a, z0), P(r, b, z0), P(r, b, z1), P(r, a, z1));
            }
        }

        void Ring(double r0, double r1, double z)
        {
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * k / n, b = 2 * Math.PI * (k + 1) / n;
                Quad(P(r0, a, z), P(r1, a, z), P(r1, b, z), P(r0, b, z));
            }
        }

        Wall(50, 0, 10);
        Wall(22, 10, 26);
        Wall(12, 0, 26);
        Ring(12, 22, 26);
        Ring(12, 22, 0);

        // coroa Ø44 a Ø100 das duas faces do disco: cada setor de furo (±10°) vira um leque em volta do furo
        const int half = 2; // setor de ±10° (passos de 5°)
        foreach (double z in new[] { 0.0, 10.0 })
        {
            for (int k = 0; k < n; k++)
            {
                int near = (int)Math.Round((double)k * holes / n);
                double c0 = (double)near * n / holes;
                if (k >= c0 - half && k < c0 + half)
                {
                    continue;
                }

                double c1 = (double)((int)Math.Floor((double)k * holes / n) + 1) * n / holes;
                if (k >= c1 - half && k < c1 + half)
                {
                    continue;
                }

                double a = 2 * Math.PI * k / n, b = 2 * Math.PI * (k + 1) / n;
                Quad(P(22, a, z), P(50, a, z), P(50, b, z), P(22, b, z));
            }
        }

        for (int h = 0; h < holes; h++)
        {
            double mid = 2 * Math.PI * h / holes;
            double cx = pitch * Math.Cos(mid), cy = pitch * Math.Sin(mid);
            Point3 H(int k, double z) => new(cx + (hr * Math.Cos(mid + (2 * Math.PI * k / hn))), cy + (hr * Math.Sin(mid + (2 * Math.PI * k / hn))), z);
            for (int k = 0; k < hn; k++)
            {
                Quad(H(k, 0), H(k + 1, 0), H(k + 1, 10), H(k, 10));
            }

            // contorno do setor: arco de fora (5 pontos) e arco de dentro (5 pontos)
            foreach (double z in new[] { 0.0, 10.0 })
            {
                var edge = new List<Point3>();
                for (int k = -half; k <= half; k++)
                {
                    edge.Add(P(50, mid + (2 * Math.PI * k / n), z));
                }

                for (int k = half; k >= -half; k--)
                {
                    edge.Add(P(22, mid + (2 * Math.PI * k / n), z));
                }

                Bridge(edge, [.. Enumerable.Range(0, hn).Select(k => H(k, z))], new Point3(cx, cy, z), mid);
            }
        }

        return new TriangleMesh(tris);

        // costura dois laços em volta do centro do furo, pelo ângulo de cada ponto
        void Bridge(List<Point3> outer, List<Point3> inner, Point3 c, double mid)
        {
            double A(Point3 p)
            {
                double a = Math.Atan2(p.Y - c.Y, p.X - c.X) - mid;
                return ((a % (2 * Math.PI)) + (2 * Math.PI) + 1e-9) % (2 * Math.PI);
            }

            List<Point3> o = [.. outer.OrderBy(A)], q = [.. inner.OrderBy(A)];
            int i = 0, j = 0;
            while (i < o.Count || j < q.Count)
            {
                double ao = i + 1 <= o.Count ? (i + 1 < o.Count ? A(o[i + 1]) : A(o[0]) + (2 * Math.PI)) : double.MaxValue;
                double aq = j + 1 <= q.Count ? (j + 1 < q.Count ? A(q[j + 1]) : A(q[0]) + (2 * Math.PI)) : double.MaxValue;
                if (ao <= aq)
                {
                    tris.Add((o[i % o.Count], o[(i + 1) % o.Count], q[j % q.Count]));
                    i++;
                }
                else
                {
                    tris.Add((o[i % o.Count], q[(j + 1) % q.Count], q[j % q.Count]));
                    j++;
                }
            }
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void FlangeComFurosDaODiametroDeFora(int holes)
    {
        LatheRevolutionResult r = LatheRevolution.FromMesh(Flange(holes));
        Assert.True(r.Ok, r.Error);
        Assert.Equal(RevolutionAxis.Z, r.Axis);
        (double Z, double D)[] outside = [.. r.Contours!.Outside!.Segments.Select(s => (Math.Round(s.End.X, 3), Math.Round(2 * s.End.Y, 3)))];
        Assert.Equal([(-16, 44), (-16, 100), (-26, 100)], outside);
        Segment2 bore = Assert.Single(r.Contours.Bore!.Segments);
        Assert.Equal((24.0, -26.0), (Math.Round(2 * bore.End.Y, 3), Math.Round(bore.End.X, 3)));
        Assert.Contains("Não é de revolução entre Z-26 e Z-16", Assert.Single(r.Contours.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void CilindrosComVerticesEmAngulosDiferentesDaoODiametroExato()
    {
        // cilindro e cone com os anéis de vértices defasados: nenhum meridiano passa pelos vértices de todos
        var tris = new List<(Point3, Point3, Point3)>();
        void Band(double z0, double r0, double z1, double r1, double turn)
        {
            Point3 P(double r, int k, double z) => new(r * Math.Cos(turn + (k * Math.PI / 18)), r * Math.Sin(turn + (k * Math.PI / 18)), z);
            for (int k = 0; k < 36; k++)
            {
                tris.Add((P(r0, k, z0), P(r0, k + 1, z0), P(r1, k + 1, z1)));
                tris.Add((P(r0, k, z0), P(r1, k + 1, z1), P(r1, k, z1)));
            }
        }

        Band(0, 10, 0, 10.5, 0); // face da frente, depois as paredes
        Band(0, 10.5, -20, 10.5, 0);
        Band(-20, 10.5, -30, 20, 0);
        var mesh = new TriangleMesh([.. tris.Select(t => (Turn(t.Item1), Turn(t.Item2), Turn(t.Item3)))]);
        LatheRevolutionResult r = LatheRevolution.FromMesh(mesh, RevolutionAxis.Z);
        Assert.True(r.Ok, r.Error);
        Assert.All(r.Chain, s => Assert.Contains(Math.Round(s.End.Y, 3), new[] { 10, 10.5, 20 }));

        // gira cada anel conforme o Z
        static Point3 Turn(Point3 p)
        {
            double a = p.Z * 0.01;
            return new Point3((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)), (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)), p.Z);
        }
    }

    [Fact]
    public void BrutoMenorQueAPecaTravaGerar()
    {
        LatheJob job = T1Part.Job();
        double part = 2 * job.Profile!.Segments.Max(s => Math.Max(s.Start.Y, s.End.Y));
        job.Stock = job.Stock! with { Diameter = part };
        Assert.Null(LatheJobInfo.StockProblem(job));

        job.Stock = job.Stock with { Diameter = part - 1 };
        LatheBuild build = LatheJobBuilder.Build(job);
        Assert.False(build.Ok);
        Assert.Contains(build.Errors, e => e.Contains("menor que a peça", StringComparison.Ordinal));
        Assert.Contains(LatheJobInfo.Pending(job, build), p => p.Contains("menor que a peça", StringComparison.Ordinal));

        // Salvar não trava, e sem perfil ou sem Ø não há o que comparar
        Assert.NotNull(LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job);
        job.Profile = null;
        Assert.Null(LatheJobInfo.StockTooSmall(job));
    }
}
