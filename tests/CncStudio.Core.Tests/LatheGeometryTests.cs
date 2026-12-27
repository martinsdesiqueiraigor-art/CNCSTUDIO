using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-GEOM-01: geometrias da peça de torno, campos preenchidos por elas e medidas do Inspecionar.</summary>
public class LatheGeometryTests
{
    private static LatheGeometryList Flange()
    {
        LatheRevolutionResult r = LatheRevolution.FromMesh(TornoStep01Tests.Flange(6));
        return LatheGeometryList.Of(r.Contours!.Outside, r.Contours.Bore, r.Contours.Face, r.Placed);
    }

    private static LatheGeoItem Named(LatheGeometryList list, string start) => list.Items.Single(i => i.Name.StartsWith(start, StringComparison.Ordinal));

    [Fact]
    public void Flange_tem_faces_diametros_furo_e_o_que_nao_e_de_torno()
    {
        LatheGeometryList list = Flange();
        Assert.Equal(["Face da frente Ø44 / Ø24 · Z 0", "Ressalto Ø100 / Ø44 · Z −16", "Face de trás · Z −26"],
            list.Of(LatheGeoGroup.Faces).OrderByDescending(i => i.ZFront).Select(i => $"{i.Name} · {i.ZText}"));
        Assert.Equal(["Ø44 · Z 0 → −16", "Ø100 · Z −16 → −26"], list.Of(LatheGeoGroup.Outside).Select(i => $"{i.Name} · {i.ZText}"));
        Assert.Equal(["Ø24 · Z 0 → −26"], list.Of(LatheGeoGroup.Bore).Select(i => $"{i.Name} · {i.ZText}"));
        LatheGeoItem holes = Assert.Single(list.Of(LatheGeoGroup.NotTurned));
        Assert.EndsWith("Ø9 em Ø70", holes.Name);
        Assert.StartsWith("6 × ", holes.Name);
        Assert.Equal("Z −16 → −26", holes.ZText);
        Assert.Equal(list.Mesh.TriangleCount, list.Items.Sum(i => i.Triangles.Count)); // toda a peça tem dono
    }

    [Fact]
    public void Clique_no_3D_acha_o_trecho()
    {
        LatheGeometryList list = Flange();
        Assert.Equal("Ø44", list.Pick(new Point3(-8, 3, 200), new Point3(0, 0, -1))!.Item.Name);
        Assert.Equal("Ø100", list.Pick(new Point3(-20, 3, 200), new Point3(0, 0, -1))!.Item.Name);
        Assert.True(list.Pick(new Point3(100, 1, 17), new Point3(-1, 0, 0))!.Item.IsFront);
        Assert.Null(list.Pick(new Point3(100, 0, 90), new Point3(-1, 0, 0)));
    }

    [Fact]
    public void Peca_virada_nao_espelha()
    {
        foreach (bool flip in new[] { false, true })
        {
            double volume = LatheRevolution.FromMesh(StepMesh(), RevolutionAxis.X, flip).Placed!.Volume;
            Assert.True(volume > 0, $"virada {flip}: {volume}");
        }
    }

    /// <summary>Degrau maciço Ø20 × 10 e Ø30 × 10, na posição do 3D do torno.</summary>
    private static Core.Cam3D.TriangleMesh StepMesh() => Step().Mesh;

    private static LatheGeometryList Step()
    {
        LatheProfile p = LatheProfile.From([Segment2.Line(new(0, 10), new(-10, 10)), Segment2.Line(new(-10, 10), new(-10, 15)), Segment2.Line(new(-10, 15), new(-20, 15))], out _)!;
        return LatheGeometryList.Of(p, null, null);
    }

    [Fact]
    public void Sem_arquivo_3D_a_peca_vem_do_perfil_girado()
    {
        LatheGeometryList list = Step();
        Assert.Equal(["Face da frente Ø20", "Ressalto Ø30 / Ø20", "Face de trás", "Ø20", "Ø30"], list.Items.Select(i => i.Name).OrderBy(n => n is "Ø20" ? 3 : n is "Ø30" ? 4 : n[5] == 'd' ? n.Contains("frente") ? 0 : 2 : 1));
        Assert.True(list.Mesh.IsClosed);
        Assert.Equal(Math.PI * 10 * (100 + 225), list.Mesh.Volume, 15.0);
        Assert.All(list.Items, i => Assert.NotEmpty(i.Triangles));
    }

    [Fact]
    public void Campos_saem_da_geometria_e_o_resto_fica_vazio()
    {
        LatheGeometryList list = Flange();
        LatheGeoItem hub = Named(list, "Ø44"), bore = Named(list, "Ø24"), front = list.Items.Single(i => i.IsFront), back = list.Find(LatheGeoItem.BackKey)!;
        LatheOperationSpec Make(LatheOpKind kind, bool bored, LatheGeoItem item) => LatheFromGeometry.Create(new(kind, bored, ""), [item], null).Spec!;

        LatheOperationSpec s = Make(LatheOpKind.Turning, false, hub);
        Assert.Equal((hub.Number, hub.Number), (s.Turning!.Region!.From, s.Turning.Region.To));
        Assert.Contains(LatheJobInfo.ToolNumberField, s.MissingFields);

        s = Make(LatheOpKind.Facing, false, front);
        Assert.Equal(0, s.Facing!.FinalFaceZ, 6);
        Assert.DoesNotContain("Z da face pronta", s.MissingFields);
        Assert.Contains("Passe em Z", s.MissingFields);

        s = Make(LatheOpKind.Grooving, false, hub);
        Assert.Equal((44.0, 0.0, 16.0), (s.Groove!.BottomDiameter, s.Groove.ZStart, s.Groove.Width));
        Assert.Contains("Ø da superfície", s.MissingFields);

        s = Make(LatheOpKind.Threading, false, hub);
        Assert.Equal((44.0, 0.0, -16.0), (s.Thread!.MajorDiameter, s.Thread.StartZ, s.Thread.EndZ));
        Assert.Contains("Passo", s.MissingFields);

        s = Make(LatheOpKind.Threading, true, bore); // o furo não é o Ø nominal da rosca
        Assert.Equal(-26, s.Thread!.EndZ, 6);
        Assert.Contains("Ø nominal (raiz)", s.MissingFields);

        Assert.Equal(-26, Make(LatheOpKind.Drilling, false, bore).Drill!.BottomZ, 6);
        Assert.Equal(-26, Make(LatheOpKind.Parting, false, back).Parting!.CutZ, 6);
        Assert.NotNull(LatheFromGeometry.Fill(s, hub).Why);
        Assert.NotNull(LatheFromGeometry.Fill(LatheJobInfo.NewBlank(LatheOpKind.Facing, false), Named(list, "Ressalto")).Why);
    }

    [Fact]
    public void Escolha_diz_as_operacoes_e_onde_e_usada()
    {
        LatheGeometryList list = Flange();
        LatheGeoItem hub = Named(list, "Ø44"), shoulder = Named(list, "Ressalto"), bore = Named(list, "Ø24");
        string[] Labels(params LatheGeoItem[] items) => [.. LatheFromGeometry.Choices(items).Select(c => c.Label)];
        Assert.Equal(["Torneamento externo", "Canal radial", "Rosca externa"], Labels(hub));
        Assert.Equal(["Torneamento externo"], Labels(hub, shoulder));
        Assert.Equal(["Torneamento interno", "Furação", "Canal interno", "Rosca interna"], Labels(bore));
        Assert.Empty(Labels(hub, bore));
        Assert.Empty(Labels(hub, Named(list, "Ø100"))); // salteados
        Assert.Empty(Labels(list.Of(LatheGeoGroup.NotTurned)[0]));

        LatheRevolutionResult r = LatheRevolution.FromMesh(TornoStep01Tests.Flange(6));
        LatheJob job = LatheJob.Blank("T");
        (job.Profile, job.Bore, job.FaceProfile) = (r.Contours!.Outside, r.Contours.Bore, r.Contours.Face);
        job.Operations.Add(LatheFromGeometry.Create(new(LatheOpKind.Turning, false, ""), [hub], null).Spec!);
        job.Operations.Add(LatheFromGeometry.Create(new(LatheOpKind.Drilling, false, ""), [bore], null).Spec!);
        Assert.Equal([1], LatheFromGeometry.UsedIn(job, hub));
        Assert.Equal([2], LatheFromGeometry.UsedIn(job, bore));
        Assert.Empty(LatheFromGeometry.UsedIn(job, shoulder));
    }

    [Fact]
    public void T1_todo_trecho_aparece_uma_vez()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        LatheGeometryList list = LatheGeometryList.Of(job.Profile, job.Bore, job.FaceProfile);
        int lines = job.Profile!.Segments.Count + job.Bore!.Segments.Count + job.FaceProfile!.Segments.Count;
        Assert.Equal(lines, list.Items.Count(i => i.Contour is not null));
        Assert.All(list.Items, i => Assert.NotEmpty(i.Triangles));
        Assert.Equal(list.Items.Count, list.Items.Select(i => i.Key).Distinct().Count());
    }

    private static string Text(Core.Cam3D.InspectFacts f) => $"{f.Kind} | {f.Value} | {string.Join(" | ", f.Lines.Select(l => $"{l.Label} {l.Text}"))}";

    [Fact]
    public void Inspecionar_mostra_as_medidas_do_perfil()
    {
        LatheGeometryList list = Flange();
        Assert.Equal("Diâmetro externo | Ø100 mm | Comprimento 10 mm | Z −16 → −26", Text(LatheInspect.Of(Named(list, "Ø100"))));
        Assert.Equal("Ressalto | Ø100 / Ø44 mm | Largura no raio 28 mm | Z −16", Text(LatheInspect.Of(Named(list, "Ressalto"))));
        Assert.EndsWith(" | Ø9 mm | Quantidade 6 | Centros em Ø70 mm | Profundidade 10 mm | Z −16 → −26", Text(LatheInspect.Of(list.Of(LatheGeoGroup.NotTurned)[0])));

        LatheProfile p = LatheProfile.From([Segment2.Line(new(0, 20), new(-2, 22)), Segment2.Line(new(-2, 22), new(-20, 28)),
            Segment2.Arc(new(-20, 28), new(-23, 31), new(-20, 31), ccw: false), Segment2.Line(new(-23, 31), new(-40, 31))], out _)!;
        Assert.Equal(["2×45°", "18,4°", "R3", null], LatheGeometryList.Of(p, null, null).Of(LatheGeoGroup.Outside).Select(LatheInspect.ShortText));
    }

    [Fact]
    public void Distancia_so_entre_paralelas()
    {
        LatheGeometryList list = Flange();
        LatheGeoItem hub = Named(list, "Ø44"), disc = Named(list, "Ø100"), front = list.Items.Single(i => i.IsFront), shoulder = Named(list, "Ressalto"), hole = list.Of(LatheGeoGroup.NotTurned)[0];
        Core.Cam3D.InspectGap? Gap(LatheGeoItem a, LatheGeoItem b) => LatheInspect.Gap(list, list.PickOf(a), list.PickOf(b));
        Assert.Equal(("16 mm", "28 mm"), (Gap(front, shoulder)!.Text, Gap(hub, disc)!.Text));
        Assert.Equal("35 mm", Gap(hub, hole)!.Text); // centro do furo até o eixo
        Assert.Null(Gap(front, hub));

        // dois furos vizinhos do mesmo grupo: 6 em Ø70 ficam a 35, 60,6 ou 70 mm
        LatheGeoPick first = list.PickOf(hole);
        LatheGeoPick other = hole.Triangles.Select(t => first with { Triangle = t }).First(x => list.FaceOf(x)!.Id != list.FaceOf(first)!.Id);
        Assert.Contains(Math.Round(LatheInspect.Gap(list, first, other)!.Value, 1), new[] { 35, 60.6, 70 });
    }
}
