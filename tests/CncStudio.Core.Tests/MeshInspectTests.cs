using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests;

/// <summary>CAM-GEOM-01: medidas do Inspecionar na fresa.</summary>
public class MeshInspectTests
{
    /// <summary>Bloco 60 × 40 × 20 com o topo em Z0.</summary>
    private static MeshFeatures Block()
    {
        Point3 P(int x, int y, int z) => new(x * 60, y * 40, (z * 20) - 20);
        var t = new List<(Point3, Point3, Point3)>();
        void Quad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            t.Add((a, b, c));
            t.Add((a, c, d));
        }

        Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1));
        Quad(P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0));
        Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1));
        Quad(P(1, 1, 0), P(0, 1, 0), P(0, 1, 1), P(1, 1, 1));
        Quad(P(0, 1, 0), P(0, 0, 0), P(0, 0, 1), P(0, 1, 1));
        Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1));
        return MeshFeatures.Analyze(new TriangleMesh(t));
    }

    [Fact]
    public void Face_aresta_e_distancia()
    {
        MeshFeatures f = Block();
        PartGeometryList list = PartGeometryList.Of(f);
        MeshFace Face(double x, double y, double z) => f.Faces.Single(q => q.Normal.Dot(new Point3(x, y, z)) > 0.99);
        InspectFacts top = MeshInspect.Of(list.Item(Face(0, 0, 1)), Face(0, 0, 1));
        Assert.Equal(("Topo", "60 × 40 mm"), (top.Kind, top.Value));
        Assert.Equal(("Z", "0"), top.Lines[^1]);
        InspectFacts side = MeshInspect.Of(list.Item(Face(1, 0, 0)), Face(1, 0, 0));
        Assert.Equal(("Parede", "40 × 20 mm"), (side.Kind, side.Value));
        Assert.Equal("20 mm", MeshInspect.Gap(Face(0, 0, 1), new Point3(5, 5, 0), Face(0, 0, -1))!.Text);
        Assert.Equal(new Point3(60, 5, -5), MeshInspect.Gap(Face(-1, 0, 0), new Point3(0, 5, -5), Face(1, 0, 0))!.B);
        Assert.Null(MeshInspect.Gap(Face(0, 0, 1), default, Face(1, 0, 0)));

        MeshEdge[] along = [.. f.Edges.Where(e => e.Kind == EdgeKind.Line && Math.Abs(e.Length - 60) < 1e-6 && e.Center.Z > -1)];
        Assert.Equal(2, along.Length);
        Assert.Equal("40 mm", MeshInspect.Gap(along[0], along[1])!.Text);
        Assert.Equal("60 mm", MeshInspect.Of(list.Item(along[0]), along[0]).Value);
    }
}
