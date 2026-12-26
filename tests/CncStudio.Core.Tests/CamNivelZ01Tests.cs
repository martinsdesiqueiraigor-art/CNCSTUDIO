using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-NIVELZ-01: acabamento 3D em nível Z.</summary>
public class CamNivelZ01Tests
{
    private static readonly TriangleMesh Peca = F1Part.Mesh; // a F2 é o mesmo 3D

    private static readonly MeshFeatures Faces = MeshFeatures.Analyze(Peca);

    private static readonly PartGeometryList Lista = PartGeometryList.Of(Faces);

    private static readonly DropCutter Bola = new(Peca, 3);

    private static readonly CamTool Esferica = new(6, 6, 12000, 2000, 500);

    private static MeshFace Face(string name, double bottom) =>
        Faces.Faces.First(f => Lista.Item(f).Name == name && Math.Abs(f.Box.Min.Z - bottom) < 0.01);

    private static MeshFace Calota => Face("Superfície curva", -10);

    private static MeshFace ChanfroDeFora => Face("Chanfro", -1);

    private static CamOperation Percurso(ZLevelParams p, params MeshFace[] faces)
    {
        var chosen = new bool[Peca.TriangleCount];
        foreach (int t in faces.SelectMany(f => f.Triangles))
        {
            chosen[t] = true;
        }

        OperationResult r = SurfaceFinish.ZLevels(Peca, Esferica, new CamLevels(25, 2, 0, faces.Min(f => f.Box.Min.Z), 10), p, null, chosen);
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    /// <summary>A calota com 0,5 e 0,5 (o critério da ficha), calculada uma vez para todos os testes.</summary>
    private static readonly Lazy<CamOperation> Meio = new(() => Percurso(new ZLevelParams(0.5, 0.5, 0.01), Calota));

    private static IEnumerable<(ToolMove From, ToolMove To)> Cortes(CamOperation op) =>
        op.Moves.Zip(op.Moves.Skip(1)).Where(m => m.Second.Kind == MoveKind.Feed);

    private static int Descidas(CamOperation op) => Cortes(op).Count(m => m.From.Kind == MoveKind.Rapid);

    private static double Segundos(CamOperation op) => Cortes(op).Sum(m => Tamanho(m.From, m.To) / m.To.Feed * 60);

    private static double Tamanho(ToolMove a, ToolMove b) =>
        Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    /// <summary>Quanto a reta entre dois pontos do corte passa para dentro da peça (mm em Z).</summary>
    private static double Entra(CamOperation op, DropCutter cutter) => Cortes(op).Max(m => Enumerable.Range(0, 9).Max(k =>
    {
        double t = k / 8.0;
        return cutter.TipHeight(m.From.X + ((m.To.X - m.From.X) * t), m.From.Y + ((m.To.Y - m.From.Y) * t)) is { } tip && (m.From.Kind == MoveKind.Feed || k == 8)
            ? tip - (m.From.Z + ((m.To.Z - m.From.Z) * t)) : 0;
    }));

    /// <summary>Comprimento cortado em altura fixa em cada nível, de cima para baixo.</summary>
    private static List<(double Z, double Length)> Niveis(CamOperation op) =>
        [.. Cortes(op).Where(m => m.From.Kind == MoveKind.Feed && m.From.Z == m.To.Z).GroupBy(m => m.To.Z)
            .Select(g => (g.Key, g.Sum(m => Tamanho(m.From, m.To)))).OrderByDescending(n => n.Key)];

    [Fact]
    public void Calota_sai_com_uma_descida_de_cima_para_baixo_em_ate_70_s()
    {
        CamOperation op = Meio.Value;
        Assert.Equal(1, Descidas(op));
        Assert.InRange(Segundos(op), 30, 70);
        Assert.InRange(Entra(op, Bola), 0, 0.025); // tolerância 0,01 em planta; a varredura dá o mesmo
        double[] z = [.. Cortes(op).Select(m => m.To.Z)];
        Assert.InRange(z[0], -0.05, 0.001);
        Assert.InRange(z[^1], -10, -9.9);
        Assert.All(z.Zip(z.Skip(1)), p => Assert.True(p.Second <= p.First + 0.01, $"subiu de {p.First} para {p.Second}"));
    }

    [Fact]
    public void Voltas_ficam_ate_o_passo_em_Z_e_ate_o_passo_lateral()
    {
        CamOperation op = Meio.Value;
        // raio de cada volta inteira da calota
        List<(double Z, double R)> rings = [.. Niveis(op).Where(n => n.Length > 1).Select(n => (n.Z, n.Length / (2 * Math.PI)))];
        Assert.All(rings.Zip(rings.Skip(1)), p =>
        {
            Assert.InRange(p.First.Z - p.Second.Z, 0, 0.5 + 1e-6);
            Assert.InRange(p.Second.R - p.First.R, 0, 0.55);
        });
        Assert.Contains(op.Warnings, w => w.StartsWith("Nível Z: ", StringComparison.Ordinal) && w.Contains(" extras nas partes rasas) · 1 descida.", StringComparison.Ordinal));
        // sem precisar de extra, o passo em Z manda
        Assert.True(Niveis(Percurso(new ZLevelParams(0.5, 3, 0.01), Calota)).Count < rings.Count);
    }

    [Fact]
    public void Tolerancia_fina_nao_parte_as_voltas()
    {
        CamOperation op = Percurso(new ZLevelParams(0.5, 0.5, 0.002), Calota); // a tolerância da F2
        Assert.Equal(1, Descidas(op));
        Assert.InRange(Segundos(op), 30, 70);
        Assert.InRange(Entra(op, Bola), 0, 0.005);
    }

    [Fact]
    public void Volta_fechada_corta_concordante()
    {
        CamOperation op = Percurso(new ZLevelParams(1, 1, 0.01), Calota);
        // fuso horário com a peça (o centro da calota) à direita: a volta anda no sentido horário
        double turn = Cortes(op).Where(m => m.From.Z == m.To.Z && m.From.Kind == MoveKind.Feed).Sum(m =>
            ((m.From.X - Calota.Center.X) * (m.To.Y - Calota.Center.Y)) - ((m.From.Y - Calota.Center.Y) * (m.To.X - Calota.Center.X)));
        Assert.True(turn < -1000, $"{turn}");
    }

    [Fact]
    public void Descendo_a_superficie_o_Z_nao_passa_do_avanco_em_Z()
    {
        CamOperation op = Meio.Value;
        Assert.All(Cortes(op).Where(m => m.To.Z < m.From.Z - 1e-6), m =>
            Assert.True((m.From.Z - m.To.Z) / Tamanho(m.From, m.To) * m.To.Feed <= Esferica.FeedZ + 1e-6));
        Assert.DoesNotContain(op.Moves.Zip(op.Moves.Skip(1)), m => m.Second.Kind == MoveKind.Rapid && m.Second.Z < 2 - 1e-9);
    }

    [Fact]
    public void Chanfro_com_borda_aberta_e_cortado_em_volta_toda_sem_entrar_na_vizinha()
    {
        CamOperation op = Percurso(new ZLevelParams(0.5, 0.5, 0.01), ChanfroDeFora);
        Assert.InRange(Entra(op, Bola), 0, 0.025);
        Bounds3 b = ChanfroDeFora.Box;
        double around = 2 * (b.Max.X - b.Min.X + b.Max.Y - b.Min.Y);
        Assert.True(Niveis(op).Count(n => n.Length > 0.85 * around) >= 2, string.Join("; ", Niveis(op)));
        // passo maior que o chanfro: ele não some
        CamOperation wide = Percurso(new ZLevelParams(3, 3, 0.01), ChanfroDeFora);
        Assert.Contains(Niveis(wide), n => n.Length > 0.85 * around);
        Assert.Contains(op.Warnings, w => w.StartsWith("A ponta da esférica desce até Z -", StringComparison.Ordinal));
    }

    [Fact]
    public void Duas_areas_separadas_terminam_uma_de_cada_vez()
    {
        TriangleMesh two = Morros((0, 0, 12, 12), (30, 0, 12, 12));
        OperationResult r = SurfaceFinish.ZLevels(two, Esferica, new CamLevels(30, 12, 8, 1, 10), new ZLevelParams(0.8, 0.8, 0.01), Quadro(-14, -14, 44, 14));
        Assert.True(r.Ok, r.Error);
        bool[] right = [.. Cortes(r.Operation!).Where(m => m.To.Z > 1.2).Select(m => m.To.X > 15)];
        Assert.Contains(true, right);
        Assert.Contains(false, right);
        Assert.Equal(1, right.Zip(right.Skip(1)).Count(p => p.First != p.Second));
        Assert.InRange(Entra(r.Operation!, new DropCutter(two, 3)), 0, 0.04);
    }

    [Fact]
    public void Volta_extra_entra_so_no_lado_raso()
    {
        // morro esticado: raso ao longo de X, íngreme ao longo de Y
        TriangleMesh hill = Morros((15, 0, 28, 10));
        OperationResult r = SurfaceFinish.ZLevels(hill, Esferica, new CamLevels(30, 12, 8, 1, 10), new ZLevelParams(1, 1, 0.01), Quadro(-14, -14, 44, 14));
        Assert.True(r.Ok, r.Error);
        List<(double Z, double Length)> levels = Niveis(r.Operation!);
        double longest = levels.Max(n => n.Length);
        Assert.Contains(levels, n => n.Z < 6 && n.Length < 0.6 * longest);
        List<(ToolMove From, ToolMove To)> low = [.. Cortes(r.Operation!).Where(m => m.To.Z < 6 && m.From.Z == m.To.Z)];
        int Heights(Func<ToolMove, bool> where) => low.Where(m => where(m.To)).Select(m => m.To.Z).Distinct().Count();
        Assert.True(Heights(m => Math.Abs(m.X - 15) > 12) > Heights(m => Math.Abs(m.X - 15) < 3), "extras também no lado íngreme");
    }

    [Fact]
    public void Area_plana_fica_sem_corte_e_diz_para_usar_a_varredura()
    {
        CamOperation op = Percurso(new ZLevelParams(0.5, 0.5, 0.01), Calota, Faces.Faces.Where(f => f.Kind == FaceKind.Plane && f.Normal.Z > 0.99).MaxBy(f => f.Box.Max.Z)!);
        Assert.Contains(op.Warnings, w => w.StartsWith("Área plana sem corte no nível Z: ", StringComparison.Ordinal) && w.EndsWith("Use a Varredura em X nela.", StringComparison.Ordinal));

        TriangleMesh top = Morros();
        OperationResult flat = SurfaceFinish.ZLevels(top, Esferica, new CamLevels(30, 12, 8, 0, 10), new ZLevelParams(1, 1, 0.01), Quadro(-10, -10, 10, 10));
        Assert.Equal("Nível Z: a área escolhida é plana e não tem nível para seguir. Use a Varredura em X.", flat.Error);
    }

    [Fact]
    public void Dentro_de_um_limite_nao_sai_dele_e_nao_corta_parede_em_pe()
    {
        double r = 17, x = Calota.Center.X, y = Calota.Center.Y;
        Point2[] limit = [.. Enumerable.Range(0, 90).Select(i => new Point2(x + (r * Math.Cos(i * Math.PI / 45)), y + (r * Math.Sin(i * Math.PI / 45))))];
        OperationResult done = SurfaceFinish.ZLevels(Peca, Esferica, new CamLevels(25, 2, 0, -10, 10), new ZLevelParams(1, 1, 0.01), limit);
        Assert.True(done.Ok, done.Error);
        Assert.All(Cortes(done.Operation!), m => Assert.True(Math.Sqrt(((m.To.X - x) * (m.To.X - x)) + ((m.To.Y - y) * (m.To.Y - y))) <= r + 1e-6));
        Assert.InRange(Entra(done.Operation!, Bola), 0, 0.025);
    }

    [Fact]
    public void Sai_em_Fanuc_e_em_Siemens()
    {
        CamOperation op = Percurso(new ZLevelParams(1, 1, 0.01), Calota);
        foreach (CamDialect dialect in new[] { CamDialect.Fanuc, CamDialect.Siemens })
        {
            string program = CamPost.Generate([op], new PostOptions(dialect));
            Assert.Contains("NIVEL Z 3D BOLA D6", program);
            var analysis = ProgramAnalyzer.Analyze(program, dialect == CamDialect.Fanuc ? Dialects.Dialect.Fanuc : Dialects.Dialect.Siemens);
            Assert.InRange(analysis.ToolPath.Moves.Count, op.Moves.Count / 2, op.Moves.Count + 20);
        }
    }

    [Fact]
    public void Valida_parametros()
    {
        var levels = new CamLevels(25, 2, 0, -10, 10);
        Assert.Equal("O passo em Z precisa ser maior que zero.", SurfaceFinish.ZLevels(Peca, Esferica, levels, new ZLevelParams(0, 1, 0.01)).Error);
        Assert.Contains("passo lateral", SurfaceFinish.ZLevels(Peca, Esferica, levels, new ZLevelParams(1, 7, 0.01)).Error!, StringComparison.Ordinal);
        Assert.Contains("Tolerância", SurfaceFinish.ZLevels(Peca, Esferica, levels, new ZLevelParams(1, 1, 0)).Error!, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------- operação no trabalho (F2)

    private const int Acabamento = 2;

    /// <summary>A F2 com o acabamento na calota ainda na varredura em X.</summary>
    private static CamJob F2(params MeshFace[] faces)
    {
        string path = Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", "F2.casillas-job");
        CamJob job = CamJobJson.FromJson(File.ReadAllText(path)).Job!;
        job.PartMesh = Peca;
        CamOperationSpec s = job.Operations[Acabamento];
        job.Operations[Acabamento] = s with
        {
            ContourIndex = -1,
            Levels = s.Levels with { BottomZ = faces.Min(f => f.Box.Min.Z) },
            Geometry = new GeoSource([.. faces.Select(JobGeometry.Of)], LoopFilter.All, []),
            Surface3D = s.Surface3D! with { StepOver = 1.5, Tolerance = 0.01 },
        };
        return job;
    }

    private static CamJob NivelZ(double step, double over, params MeshFace[] faces)
    {
        CamJob job = F2(faces);
        job.Operations[Acabamento] = Digita(CamSurface3D.WithZLevels(job.Operations[Acabamento], true), step, over);
        return job;
    }

    private static CamOperationSpec Digita(CamOperationSpec s, double step, double over) => CamJobInfo.SetMissing(CamJobInfo.SetMissing(
        s with { Surface3D = s.Surface3D! with { ZLevelStep = step, ZLevelStepOver = over } }, CamJobInfo.ZLevelStepField, false), CamJobInfo.ZLevelStepOverField, false);

    private static string Programa(CamJob job)
    {
        JobBuild b = CamJobBuilder.Build(job, null);
        Assert.True(b.Ok, string.Join("; ", b.Errors));
        return b.Program;
    }

    [Fact]
    public void Nivel_Z_nasce_com_os_passos_vazios_e_apagar_um_deles_para_o_programa()
    {
        CamJob job = F2(Calota);
        CamOperationSpec on = CamSurface3D.WithZLevels(job.Operations[Acabamento], true);
        Assert.Equal([CamJobInfo.ZLevelStepField, CamJobInfo.ZLevelStepOverField], CamJobInfo.MissingFields(on));
        job.Operations[Acabamento] = on;
        Assert.False(CamJobBuilder.Build(job, null).Ok);

        job.Operations[Acabamento] = Digita(on, 1, 1);
        Programa(job);
        Assert.Contains(CamJobBuilder.Build(job, null).Items[Acabamento].Result!.Operation!.Warnings, w => w.StartsWith("Nível Z: ", StringComparison.Ordinal));
        foreach (string field in new[] { CamJobInfo.ZLevelStepField, CamJobInfo.ZLevelStepOverField, CamJobInfo.Surface3DToleranceField })
        {
            CamJob empty = NivelZ(1, 1, Calota);
            empty.Operations[Acabamento] = CamJobInfo.SetMissing(empty.Operations[Acabamento], field, true);
            Assert.Equal([field], CamJobInfo.MissingFields(empty.Operations[Acabamento]));
            Assert.False(CamJobBuilder.Build(empty, null).Ok);
        }

        // o passo da varredura vazio não segura o nível Z, e os do nível Z não seguram a varredura
        CamOperationSpec other = CamJobInfo.SetMissing(job.Operations[Acabamento], CamJobInfo.Surface3DStepOverField, true);
        Assert.Empty(CamJobInfo.MissingFields(other));
        Assert.Equal([CamJobInfo.Surface3DStepOverField], CamJobInfo.MissingFields(CamSurface3D.WithZLevels(other, false)));
        Assert.Empty(CamJobInfo.MissingFields(CamSurface3D.WithZLevels(on, false)));
    }

    [Fact]
    public void Voltar_para_a_varredura_da_o_programa_de_antes()
    {
        CamJob job = F2(Calota);
        string before = Programa(job), file = CamJobJson.ToJson(job);
        job.Operations[Acabamento] = Digita(CamSurface3D.WithZLevels(job.Operations[Acabamento], true), 1, 1);
        Assert.NotEqual(before, Programa(job));
        job.Operations[Acabamento] = CamSurface3D.WithZLevels(job.Operations[Acabamento], false);
        Assert.Equal(before, Programa(job));
        Assert.Equal(file, CamJobJson.ToJson(job)); // a estratégia só vai para o arquivo quando é a nova
        Assert.DoesNotContain("nivelZ", file, StringComparison.Ordinal);
    }

    [Fact]
    public void Salvar_e_abrir_da_o_mesmo_programa_em_Fanuc_e_em_Siemens()
    {
        CamJob job = NivelZ(1, 0.8, Calota);
        foreach (CamDialect dialect in new[] { CamDialect.Fanuc, CamDialect.Siemens })
        {
            job.Dialect = dialect;
            CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
            again.PartMesh = Peca;
            Assert.Equal(job.Operations[Acabamento].Surface3D, again.Operations[Acabamento].Surface3D);
            Assert.Equal(Programa(job), Programa(again));
        }
    }

    [Fact]
    public void Calota_fica_com_menos_de_10_mm3_de_sobra_e_sem_corte_na_peca()
    {
        CamJob job = NivelZ(0.5, 0.5, Calota);
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, F1Part.Bank());
        CamStockCompare compare = CamStockCompare.Create(timeline, job, Peca, out string? problem)!;
        Assert.Null(problem);
        CamLeftoverResult after = CamLeftover.Create(timeline, job, compare).After(Acabamento)!;
        Assert.InRange(after.GougeVolume, 0, 0.5);
        // o canto com a parede do rebaixo a esférica não alcança: conta só em cima da calota
        double radius = ((Calota.Box.Max.X - Calota.Box.Min.X) / 2) - 0.3, volume = 0, top = 0;
        for (int k = 0; k < after.Heights.Count; k++)
        {
            double x = after.OriginX + (((k % after.Columns) + 0.5) * after.CellSize) - Calota.Center.X, y = after.OriginY + (((k / after.Columns) + 0.5) * after.CellSize) - Calota.Center.Y;
            double r = Math.Sqrt((x * x) + (y * y)), left = after.Heights[k] - after.Floor[k];
            volume += r <= radius && left > 0 ? left * after.CellSize * after.CellSize : 0;
            top = r < 5 ? Math.Max(top, left) : top;
        }

        Assert.InRange(volume, 0.1, 10);
        Assert.InRange(top, 0, 0.05);
    }

    [Fact]
    public void Textos_do_nivel_Z_sao_lembretes_e_a_area_plana_e_para_conferir()
    {
        Assert.Equal(CamWarningLevel.Reminder, CamWarnings.Classify("Nível Z: 39 voltas (31 extras nas partes rasas) · 1 descida.", false));
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify("Área plana sem corte no nível Z: 12 mm². Use a Varredura em X nela.", false));
    }

    private static Point2[] Quadro(double x0, double y0, double x1, double y1) => [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];

    /// <summary>Chapa plana em Z0 com morros de 8 mm de altura (superfície lisa em malha de 0,5 mm).</summary>
    private static TriangleMesh Morros(params (double X, double Y, double Rx, double Ry)[] hills)
    {
        const double step = 0.5;
        double Height(double x, double y) => hills.Sum(h =>
        {
            double u = (x - h.X) / h.Rx, v = (y - h.Y) / h.Ry, d = Math.Sqrt((u * u) + (v * v));
            return d >= 1 ? 0 : 4 * (1 + Math.Cos(Math.PI * d));
        });
        Point3 At(int i, int j) => new(-15 + (i * step), -15 + (j * step), Height(-15 + (i * step), -15 + (j * step)));
        var t = new List<(Point3, Point3, Point3)>();
        for (int i = 0; i < 120; i++)
        {
            for (int j = 0; j < 60; j++)
            {
                t.Add((At(i, j), At(i + 1, j), At(i + 1, j + 1)));
                t.Add((At(i, j), At(i + 1, j + 1), At(i, j + 1)));
            }
        }

        return new TriangleMesh(t);
    }
}
