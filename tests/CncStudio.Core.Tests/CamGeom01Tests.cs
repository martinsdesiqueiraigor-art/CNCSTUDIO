using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-GEOM-01: nome, alturas e grupo das faces e arestas da peça, e o limite do 3D escolhido por uma aresta.</summary>
public class CamGeom01Tests
{
    private static readonly MeshFeatures F1 = MeshFeatures.Analyze(F1Part.Mesh.PlacedTopAtZero());

    private static readonly PartGeometryList Lista = PartGeometryList.Of(F1);

    private static string[] Linhas(PartGroup g) => [.. Lista.RowsOf(g).Select(r => $"{r.Name} | {r.ZText}")];

    [Fact]
    public void F1_tem_cada_face_e_aresta_uma_vez_no_grupo_certo()
    {
        Assert.Equal((9, 11, 3, 36), (Lista.CountOf(PartGroup.FloorsAndTops), Lista.CountOf(PartGroup.HolesAndBosses),
            Lista.CountOf(PartGroup.CurvesAndChamfers), Lista.CountOf(PartGroup.Walls)));
        Assert.Equal((30, 9), (Lista.CountOf(PartGroup.ClosedEdges), Lista.CountOf(PartGroup.OpenEdges)));
        Assert.Equal(F1.Faces.Count, Lista.Rows.SelectMany(r => r.Items).Where(i => i.Kind == GeoKind.Face).Select(i => i.Id).Distinct().Count());
        Assert.Equal(F1.Edges.Count, Lista.Rows.SelectMany(r => r.Items).Where(i => i.Kind == GeoKind.Edge).Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void Furos_iguais_ficam_numa_linha_e_o_furo_de_lado_mostra_a_altura_do_centro()
    {
        Assert.Equal(["4 × Furo Ø9 | Z 0 → −40", "2 × Furo Ø6,8 | Z 0 → −15", "Furo Ø40 | Z 0 → −10", "Furo Ø20 | Z −13 → −40",
            "2 × Furo Ø6 de lado | Z −25", "Pino Ø16 | Z 0 → −12"], Linhas(PartGroup.HolesAndBosses));
    }

    [Fact]
    public void Calota_e_superficie_curva_e_a_borda_inclinada_e_chanfro()
    {
        Assert.Equal(["Superfície curva | Z 0 → −10", "Chanfro | Z 0 → −1", "Chanfro | Z −12 → −13"], Linhas(PartGroup.CurvesAndChamfers));
    }

    [Fact]
    public void Topo_fundo_e_aresta_levam_a_medida_no_nome()
    {
        string[] planas = Linhas(PartGroup.FloorsAndTops);
        Assert.Contains("Topo Ø16 | Z 0", planas);
        Assert.Contains("Fundo Ø40 | Z −10", planas); // a calota no meio não muda a borda de fora
        Assert.Contains("Fundo 50 × 40 | Z −12", planas);
        Assert.Contains("Círculo Ø40 | Z 0", Linhas(PartGroup.ClosedEdges));
        Assert.Contains("Contorno 50 × 40 | Z 0", Linhas(PartGroup.ClosedEdges));
        Assert.All(Lista.Rows, r => Assert.DoesNotContain("−0 ", r.ZText + " ", StringComparison.Ordinal));
    }

    /// <summary>A malha da F1 tem triângulos finos tortos na parede dos furos Ø9: não é contrassaída.</summary>
    [Fact]
    public void Furos_da_F1_aceitam_contorno_por_dentro_e_recusam_por_fora_pelo_motivo_certo()
    {
        MeshFace[] holes = [.. Lista.RowsOf(PartGroup.HolesAndBosses).First().Items.Select(i => F1.Faces[i.Id])];
        Assert.Equal(4, holes.Length);
        Assert.Null(CamJobFromGeometry.Unavailable(JobOpKind.Contour, F1, holes, [], 0, ContourSide.Inside));
        Assert.StartsWith("O material fica fora desta parede", CamJobFromGeometry.Unavailable(JobOpKind.Contour, F1, holes, [], 0, ContourSide.Outside), StringComparison.Ordinal);
    }

    /// <summary>
    /// Bolsão 34 × 44 com cantos R3 e vértices só nas pontas das paredes, como o STEP entrega: todos os vértices caem perto de um círculo,
    /// e a parede inteira saía como um "raio interno" só.
    /// </summary>
    [Fact]
    public void Paredes_com_raio_nos_cantos_nao_viram_um_cilindro()
    {
        var ring = new List<Point2>();
        (double X, double Y, double Start)[] corners = [(22, 17, 0), (-22, 17, 90), (-22, -17, 180), (22, -17, 270)];
        foreach ((double cx, double cy, double start) in corners)
        {
            for (int k = 0; k <= 8; k++)
            {
                double a = (start + (90.0 * k / 8)) * Math.PI / 180;
                ring.Add(new Point2(cx + (3 * Math.Cos(a)), cy + (3 * Math.Sin(a))));
            }
        }

        var tris = new List<(Point3, Point3, Point3)>();
        for (int i = 0; i < ring.Count; i++)
        {
            Point2 p = ring[i], q = ring[(i + 1) % ring.Count];
            // normal para dentro do bolsão
            tris.Add((new(p.X, p.Y, -12), new(q.X, q.Y, 0), new(q.X, q.Y, -12)));
            tris.Add((new(p.X, p.Y, -12), new(p.X, p.Y, 0), new(q.X, q.Y, 0)));
        }

        MeshFeatures features = MeshFeatures.Analyze(new TriangleMesh(tris));
        Assert.Equal(4, features.Faces.Count(f => f.Kind == FaceKind.Plane));
        Assert.Equal(4, features.Faces.Count(f => f.Kind == FaceKind.ConcaveCurve && Math.Abs(f.Diameter - 6) < 0.05));
        Assert.Equal(8, features.Faces.Count);
    }
}
