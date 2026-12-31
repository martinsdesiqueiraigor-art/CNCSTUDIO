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

    private static readonly MeshFeatures NoLugar = MeshFeatures.Analyze(F1Part.Mesh);

    private static MeshEdge Circulo40() =>
        NoLugar.Edges.Where(e => e.Kind == EdgeKind.Circle && Math.Abs(e.Diameter - 40) < 0.05).MaxBy(e => e.Center.Z)!;

    private static CamJob Trabalho()
    {
        CamJob job = CamJobJson.FromJson(F1Part.Read("F1.casillas-job")).Job!;
        job.PartMesh = F1Part.Mesh;
        return job;
    }

    private const int Desbaste3D = 6;

    [Fact]
    public void Limite_pela_aresta_da_o_mesmo_programa_que_o_circulo_da_lista()
    {
        // F2: desbaste e acabamento da calota com o círculo Ø40 da lista como limite
        CamJob list = CalotaF2(), edge = CalotaF2();
        Assert.All([0, 1], i => Assert.Null(CamJobFromGeometry.SetLimit(edge, i, Circulo40())));
        JobBuild a = CamJobBuilder.Build(list, null), b = CamJobBuilder.Build(edge, null);
        Assert.True(a.Ok && b.Ok, string.Join("; ", a.Errors.Concat(b.Errors)));
        Assert.Equal(a.Program, b.Program);
        Assert.All(b.Operations, o => Assert.Contains(o.Warnings, w => w.StartsWith("Limite: contorno da peça, Círculo Ø40 · Z 0 (", StringComparison.Ordinal)));
    }

    private static CamJob CalotaF2()
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(F1Part.Folder, "..", "F2", "F2.casillas-job"))).Job!;
        job.PartMesh = F1Part.Mesh;
        job.Operations.RemoveAll(o => o.Kind is not (JobOpKind.Rough3D or JobOpKind.Finish3D));
        return job;
    }

    [Fact]
    public void Limite_pela_aresta_continua_depois_de_salvar_e_abrir_e_a_aresta_perdida_deixa_a_operacao_incompleta()
    {
        CamJob job = Trabalho();
        Assert.Null(CamJobFromGeometry.SetLimit(job, Desbaste3D, Circulo40()));
        CamJob read = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        CamOperationSpec op = read.Operations[Desbaste3D];
        Assert.Equal("Círculo Ø40 · Z 0", JobGeometry.LimitName(read, op));
        Assert.Equal(0, CamJobFromGeometry.Reconcile(read, NoLugar));
        Assert.Empty(CamJobInfo.MissingFields(read.Operations[Desbaste3D]));

        // outra peça, sem essa aresta
        CamJobFromGeometry.Reconcile(read, MeshFeatures.Analyze(F1Part.Mesh.PlacedTopAtZero().Subset([0, 1])));
        Assert.Contains(CamJobFromGeometry.ReselectField, CamJobInfo.MissingFields(read.Operations[Desbaste3D]));
        read.Operations[Desbaste3D] = CamJobFromGeometry.WithListLimit(read.Operations[Desbaste3D], -1);
        Assert.Empty(CamJobInfo.MissingFields(read.Operations[Desbaste3D]));
        Assert.Null(read.Operations[Desbaste3D].Geometry);
    }

    [Fact]
    public void Aresta_aberta_ou_em_pe_nao_vira_limite_e_escolher_de_novo_nao_junta_contornos()
    {
        CamJob job = Trabalho();
        int before = job.Contours.Count, limit = job.Operations[Desbaste3D].ContourIndex; // a F1 já vem com o limite Ø40 do desenho
        MeshEdge open = NoLugar.Edges.First(e => !e.Closed), side = NoLugar.Edges.First(e => e.Closed && e.Points.Max(p => p.Z) - e.Points.Min(p => p.Z) > 1);
        Assert.Contains("aberta", CamJobFromGeometry.SetLimit(job, Desbaste3D, open), StringComparison.Ordinal);
        Assert.Contains("deitada", CamJobFromGeometry.SetLimit(job, Desbaste3D, side), StringComparison.Ordinal);
        Assert.Equal((before, limit), (job.Contours.Count, job.Operations[Desbaste3D].ContourIndex));

        for (int k = 0; k < 2; k++)
        {
            Assert.Null(CamJobFromGeometry.SetLimit(job, Desbaste3D, Circulo40()));
            job.Operations[Desbaste3D] = CamJobFromGeometry.WithListLimit(job.Operations[Desbaste3D], -1);
        }

        Assert.Equal(before + 1, job.Contours.Count);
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
