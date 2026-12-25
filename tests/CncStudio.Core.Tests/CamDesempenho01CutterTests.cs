using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.Referencia;

namespace CncStudio.Core.Tests;

/// <summary>CAM-DESEMPENHO-01: com os descartes, a altura e o contato saem iguais aos de antes, bit a bit.</summary>
public class CamDesempenho01CutterTests
{
    private static readonly TriangleMesh F2 = Resto3D.F2Mesh();

    /// <summary>Superfície ondulada com triângulos tortos, paredes a prumo e um triângulo que cruza a peça inteira.</summary>
    private static TriangleMesh Waves()
    {
        var random = new Random(7);
        const int n = 40;
        var p = new Point3[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
        {
            for (int j = 0; j <= n; j++)
            {
                double x = i + (random.NextDouble() * 0.8), y = j + (random.NextDouble() * 0.8);
                p[i, j] = new Point3(x, y, (3 * Math.Sin(x / 4) * Math.Cos(y / 5)) + random.NextDouble() + (i > 25 ? 6 : 0));
            }
        }

        var all = new List<(Point3, Point3, Point3)> { (new Point3(0, 0, -4), new Point3(40, 0, -4), new Point3(0, 40, 9)) };
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                all.Add((p[i, j], p[i + 1, j], p[i + 1, j + 1]));
                all.Add((p[i, j], p[i + 1, j + 1], p[i, j + 1]));
            }
        }

        for (int k = 0; k < 40; k++)
        {
            all.Add((new Point3(12, k, -5), new Point3(12, k + 1, -5), new Point3(12, k, 8)));
        }

        return new TriangleMesh(all);
    }

    public static TheoryData<string, double> Cases => new()
    {
        { "F2", 0.05 }, { "F2", 1 }, { "F2", 3 }, { "F2", 8.3 }, { "ondas", 0.05 }, { "ondas", 0.5 }, { "ondas", 2 }, { "ondas", 6 }, { "ondas", 30 },
    };

    private static IEnumerable<(double X, double Y)> Points(TriangleMesh mesh, double r)
    {
        var random = new Random(3);
        Point3 min = mesh.Bounds.Min, size = mesh.Size;
        for (int k = 0; k < 2500; k++)
        {
            yield return (min.X - (1.5 * r) + (random.NextDouble() * (size.X + (3 * r))), min.Y - (1.5 * r) + (random.NextDouble() * (size.Y + (3 * r))));
        }

        // em cima de vértices e na distância exata do raio
        for (int k = 0; k < Math.Min(mesh.TriangleCount, 500); k++)
        {
            Point3 v = mesh.Triangle(k * (mesh.TriangleCount / Math.Min(mesh.TriangleCount, 500))).A;
            yield return (v.X, v.Y);
            yield return (v.X + r, v.Y);
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Altura_igual_a_de_antes(string name, double r)
    {
        TriangleMesh mesh = name == "F2" ? F2 : Waves();
        (DropCutter ball, OldDropCutter oldBall) = (new DropCutter(mesh, r), new OldDropCutter(mesh, r));
        (FlatCutter flat, OldFlatCutter oldFlat) = (new FlatCutter(mesh, r), new OldFlatCutter(mesh, r));
        int found = 0;
        foreach ((double x, double y) in Points(mesh, r))
        {
            double? z = oldBall.TipHeight(x, y);
            Assert.True(z.Equals(ball.TipHeight(x, y)), $"esférica X{x} Y{y}: antes {z}, agora {ball.TipHeight(x, y)}");
            Assert.True(oldFlat.TipHeight(x, y).Equals(flat.TipHeight(x, y)), $"topo X{x} Y{y}: antes {oldFlat.TipHeight(x, y)}, agora {flat.TipHeight(x, y)}");
            found += z is null ? 0 : 1;
        }

        Assert.True(found > 1000);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Contato_nas_faces_igual_ao_de_antes(string name, double r)
    {
        TriangleMesh mesh = name == "F2" ? F2 : Waves();
        (DropCutter ball, OldDropCutter old) = (new DropCutter(mesh, r), new OldDropCutter(mesh, r));
        bool[] faces = [.. Enumerable.Range(0, mesh.TriangleCount).Select(t => mesh.Triangle(t).A.X < mesh.Bounds.Min.X + (mesh.Size.X * 0.6) && t % 7 != 0)];
        DropCutter.ChosenFaces chosen = ball.Choose(faces);
        int on = 0;
        foreach ((double x, double y) in Points(mesh, r))
        {
            (double, bool OnFaces, double)? before = old.Contact(x, y, faces);
            Assert.Equal(before, ball.Contact(x, y, chosen));
            on += before is { OnFaces: true } ? 1 : 0;
        }

        Assert.True(on > 50, $"{on} contatos");
    }
}
