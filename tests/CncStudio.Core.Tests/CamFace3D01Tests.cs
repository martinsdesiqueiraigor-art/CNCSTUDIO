using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FACE3D-01: acabamento 3D só nas faces escolhidas da peça.</summary>
public class CamFace3D01Tests
{
    private static readonly TriangleMesh Peca = F1Part.Mesh; // a F2 é o mesmo 3D

    private static readonly MeshFeatures Faces = MeshFeatures.Analyze(Peca);

    private static readonly PartGeometryList Lista = PartGeometryList.Of(Faces);

    private static MeshFace Face(string name, double bottom) =>
        Faces.Faces.First(f => Lista.Item(f).Name == name && Math.Abs(f.Box.Min.Z - bottom) < 0.01);

    private static MeshFace Calota => Face("Superfície curva", -10);

    private static MeshFace ChanfroDeFora => Face("Chanfro", -1);

    private const int Acabamento = 2;

    private static CamJob F2(double step, params MeshFace[] faces)
    {
        string path = Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", "F2.casillas-job");
        CamJob job = CamJobJson.FromJson(File.ReadAllText(path)).Job!;
        job.PartMesh = Peca;
        CamOperationSpec s = job.Operations[Acabamento];
        job.Operations[Acabamento] = s with
        {
            ContourIndex = faces.Length > 0 ? -1 : s.ContourIndex,
            Geometry = faces.Length > 0 ? new GeoSource([.. faces.Select(JobGeometry.Of)], LoopFilter.All, []) : null,
            Surface3D = s.Surface3D! with { StepOver = step, Tolerance = 0.01 },
        };
        return job;
    }

    private static CamOperation Corta(CamJob job)
    {
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        return b.Items[Acabamento].Result!.Operation!;
    }

    private static IEnumerable<ToolMove> Cortes(CamOperation op) => op.Moves.Where(m => m.Kind == MoveKind.Feed);

    private static double DoCentro(ToolMove m) => Math.Sqrt(((m.X - Calota.Center.X) * (m.X - Calota.Center.X)) + ((m.Y - Calota.Center.Y) * (m.Y - Calota.Center.Y)));

    [Fact]
    public void Corta_so_na_calota_ate_a_borda_e_sem_entrar_na_peca()
    {
        CamOperation op = Corta(F2(1.5, Calota));
        // a parede do rebaixo fica a 20 do centro e a esférica tem raio 3
        Assert.InRange(Cortes(op).Max(DoCentro), 16.5, 17 + 1e-3);
        Assert.InRange(Cortes(op).Min(m => m.Z), -10 - 1e-3, -9.9);
        var cutter = new DropCutter(Peca, 3);
        Assert.All(Cortes(op), m => Assert.True(m.Z >= cutter.TipHeight(m.X, m.Y)!.Value - 1e-6));
        Assert.Contains(op.Warnings, w => w == "Faces escolhidas: 1 da peça; fora dela não corta." && CamWarnings.Classify(w, false) == CamWarningLevel.Reminder);
    }

    [Fact]
    public void Somar_uma_face_aumenta_o_corte_e_a_ordem_nao_muda_o_programa()
    {
        MeshFace fundo = Face("Fundo Ø40", -10);
        CamOperation one = Corta(F2(1.5, Calota)), two = Corta(F2(1.5, Calota, fundo)), swapped = Corta(F2(1.5, fundo, Calota));
        Assert.Equal(two.Moves, swapped.Moves);
        Assert.NotEqual(one.Moves, two.Moves);
        Assert.Contains(Cortes(two), m => Math.Abs(m.Z + 10) < 1e-6);
    }

    [Fact]
    public void O_fundo_digitado_corta_a_face_naquela_altura()
    {
        CamJob job = F2(1.5, Calota);
        CamOperationSpec s = job.Operations[Acabamento];
        job.Operations[Acabamento] = s with { Levels = s.Levels with { BottomZ = -5 } };
        CamOperation op = Corta(job);
        double r = Cortes(op).Max(DoCentro);
        Assert.InRange(r, 8, Cortes(Corta(F2(1.5, Calota))).Max(DoCentro) - 1);
        // a esfera encosta em Z−5; a ponta fica abaixo, e a operação diz até onde
        Assert.InRange(Cortes(op).Min(m => m.Z), -8, -5.01);
        Assert.Contains(op.Warnings, w => w.StartsWith("A ponta da esférica desce até Z -5,", StringComparison.Ordinal));
    }

    [Fact]
    public void Chanfro_estreito_nao_some_com_passo_maior_que_ele()
    {
        CamJob job = F2(3, ChanfroDeFora);
        CamOperationSpec s = job.Operations[Acabamento];
        job.Operations[Acabamento] = s with { Levels = s.Levels with { BottomZ = -1 } };
        CamOperation op = Corta(job);
        Bounds3 box = ChanfroDeFora.Box;
        // os dois lados ao longo de X têm uma passada comprida, com o centro por fora da borda de baixo
        foreach (bool top in new[] { true, false })
        {
            double length = op.Moves.Zip(op.Moves.Skip(1)).Where(p => p.Second.Kind == MoveKind.Feed && p.First.Y == p.Second.Y
                && (top ? p.Second.Y > box.Max.Y : p.Second.Y < box.Min.Y)).Sum(p => Math.Abs(p.Second.X - p.First.X));
            Assert.True(length > 80, $"{length}");
        }

        Assert.Contains(op.Warnings, w => w.StartsWith("A ponta da esférica desce até Z -", StringComparison.Ordinal) && CamWarnings.Classify(w, false) == CamWarningLevel.Check);
    }

    [Fact]
    public void Menu_da_calota_cria_o_acabamento_com_as_faces_e_os_campos_vazios()
    {
        (string header, IReadOnlyList<JobFaceItem> items) = FaceMenuRules.ForJob(Faces, Calota, 0);
        Assert.StartsWith("Superfície curva · Z 0,0 → ", header);
        Assert.Equal(["Acabamento 3D", "Contorno pela base (por fora, em degraus)"], items.Select(i => i.Label));
        Assert.Contains(FaceMenuRules.ForJob(Faces, ChanfroDeFora, 0).Items, i => i.Kind == JobOpKind.Finish3D);

        var job = new CamJob();
        (IReadOnlyList<int> made, string? error) = CamJobFromGeometry.Add(job, JobOpKind.Finish3D, Faces, [Calota, Face("Fundo Ø40", -10)], [], 0);
        Assert.Null(error);
        CamOperationSpec s = job.Operations[Assert.Single(made)];
        Assert.True(CamSurface3D.FacesOnly(s));
        Assert.Equal((2, -1, -10.0, 0), (s.Geometry!.Refs.Count, s.ContourIndex, s.Levels.BottomZ, job.Contours.Count));
        IReadOnlyList<string> missing = CamJobInfo.MissingFields(s);
        Assert.Contains(CamJobInfo.Surface3DStepOverField, missing);
        Assert.Contains(CamJobInfo.Surface3DToleranceField, missing);
        Assert.True(missing.Count > 2, string.Join(", ", missing)); // e a ferramenta
    }

    [Fact]
    public void Parede_em_pe_furo_face_de_baixo_e_aresta_dizem_por_que_nao_servem()
    {
        string? Why(MeshFace f) => CamJobFromGeometry.Unavailable(JobOpKind.Finish3D, Faces, [Calota, f], [], 0);
        Assert.Contains("em pé", Why(Faces.Faces.First(f => Lista.Item(f).Name == "Parede 100 mm"))!, StringComparison.Ordinal);
        Assert.Contains("furo", Why(Faces.Faces.First(f => f.Kind == FaceKind.Hole))!, StringComparison.Ordinal);
        Assert.Contains("para baixo", Why(Faces.Faces.First(f => f.Kind == FaceKind.Plane && f.Normal.Z < -0.99))!, StringComparison.Ordinal);
        Assert.Contains("não arestas", CamJobFromGeometry.Unavailable(JobOpKind.Finish3D, Faces, [Calota], [Faces.Edges[0]], 0)!, StringComparison.Ordinal);
        Assert.Null(CamJobFromGeometry.Unavailable(JobOpKind.Finish3D, Faces, [Calota, ChanfroDeFora, Face("Fundo Ø40", -10)], [], 0));
    }

    [Fact]
    public void Sobra_e_cobrada_so_nas_faces_escolhidas()
    {
        CamJob job = F2(0.5, Calota);
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, F1Part.Bank());
        CamStockCompare compare = CamStockCompare.Create(timeline, job, Peca, out string? problem)!;
        Assert.Null(problem);
        CamLeftoverResult after = CamLeftover.Create(timeline, job, compare).After(Acabamento)!;
        Assert.InRange(after.GougeVolume, 0, 0.5);
        // o topo da peça e os outros bolsões não são desta operação
        LeftoverRegion? mine = after.Operations.FirstOrDefault(o => o.Operation == Acabamento);
        Assert.True(mine is null || (mine.MinX > 6 && mine.MaxX < 48 && mine.MinY > -15 && mine.MaxY < 27), $"{mine}");
        Assert.True(mine is null || mine.Volume < 350, $"{mine}");
    }

    [Fact]
    public void Trocar_as_faces_guarda_no_arquivo_e_volta_ao_mesmo_programa()
    {
        CamJob job = F2(1.5, Calota);
        string first = CamJobBuilder.Build(job, null).Program;
        MeshFace fundo = Face("Fundo Ø40", -10);
        Assert.Null(CamJobFromGeometry.Update(job, Acabamento, Faces, [Calota, fundo], [], LoopFilter.All, 0));
        Assert.NotEqual(first, CamJobBuilder.Build(job, null).Program);

        CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        again.PartMesh = Peca;
        Assert.Equal(2, again.Operations[Acabamento].Geometry!.Refs.Count);
        Assert.Equal(0, CamJobFromGeometry.Reconcile(again, Faces));
        Assert.Equal(CamJobBuilder.Build(job, null).Program, CamJobBuilder.Build(again, null).Program);

        Assert.Null(CamJobFromGeometry.Update(again, Acabamento, Faces, [Calota], [], LoopFilter.All, 0));
        Assert.Equal(first, CamJobBuilder.Build(again, null).Program);

        // de um limite para faces e de volta: um de cada vez
        CamJob limit = F2(1.5);
        int contour = limit.Operations[Acabamento].ContourIndex;
        Assert.Null(CamJobFromGeometry.Update(limit, Acabamento, Faces, [Calota], [], LoopFilter.All, 0));
        Assert.Equal(-1, limit.Operations[Acabamento].ContourIndex);
        CamOperationSpec back = CamJobFromGeometry.WithListLimit(limit.Operations[Acabamento], contour);
        Assert.False(CamSurface3D.FacesOnly(back));
    }

    [Fact]
    public void Sai_em_Fanuc_e_em_Siemens_e_face_nao_achada_nao_gera()
    {
        CamJob job = F2(1.5, Calota);
        string fanuc = CamJobBuilder.Build(job, null).Program;
        job.Dialect = CamDialect.Siemens;
        JobBuild siemens = CamJobBuilder.Build(job, null);
        Assert.True(siemens.Ok, string.Join("; ", siemens.Errors));
        Assert.NotEqual(fanuc, siemens.Program);

        GeoRef lost = JobGeometry.Of(Calota) with { Center = new Point3(0, 0, 0) };
        job.Operations[Acabamento] = job.Operations[Acabamento] with { Geometry = new GeoSource([lost], LoopFilter.All, []) };
        Assert.Contains(CamJobBuilder.Build(job, null).Errors, e => e.Contains("não foi achada nesta peça", StringComparison.Ordinal));
    }
}
