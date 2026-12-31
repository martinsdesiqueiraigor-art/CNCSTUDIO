using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CONFERIDOR-01, fatia 2: o corte contra a peça 3D, movimento por movimento. Erro de propósito acusa; F1 e F2 certas não.</summary>
public class Conferidor01PartTests
{
    internal static (CamJob Job, TriangleMesh Mesh) Load(string part, CamDialect dialect = CamDialect.Fanuc)
    {
        string folder = Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, part);
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(folder, part + ".casillas-job"))).Job!;
        TriangleMesh mesh = StlReader.Read(File.ReadAllBytes(Path.Combine(folder, part + ".stl"))).Mesh!;
        job.PartMesh = mesh;
        job.Dialect = dialect;
        return (job, mesh);
    }

    internal static ToolBank BankOf(string part) => part == "F1" ? F1Part.Bank()
        : ToolBankJson.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, part, part + ".casillas-ferramentas"))).Bank!;

    /// <param name="placed">Peça de outro jeito só para o conferidor (erro de propósito).</param>
    internal static PathReport Run(CamJob job, TriangleMesh mesh, ToolBank bank, Func<TriangleMesh, TriangleMesh>? placed = null)
    {
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, timeline, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return PathCheck.Run(job, build, null, bank, timeline, placed?.Invoke(mesh) ?? mesh);
    }

    [Theory]
    [InlineData("F1", CamDialect.Fanuc)]
    [InlineData("F1", CamDialect.Siemens)]
    [InlineData("F2", CamDialect.Fanuc)]
    [InlineData("F2", CamDialect.Siemens)]
    public void Peca_certa_nao_tem_alarme_falso(string part, CamDialect dialect)
    {
        (CamJob job, TriangleMesh mesh) = Load(part, dialect);
        PathReport report = Run(job, mesh, BankOf(part));
        Assert.Equal((PathState.Clear, PathState.Clear), (report[PathQuestion.Rapid]!.State, report[PathQuestion.Cut]!.State));
        Assert.DoesNotContain(report.Answers.SelectMany(a => a.Findings), f => f.Grave);
    }

    [Fact]
    public void Operacao_4_mm_mais_funda_acusa_so_ela_com_a_linha()
    {
        (CamJob job, TriangleMesh mesh) = Load("F1");
        CamOperationSpec s = job.Operations[7];
        job.Operations[7] = s with { Levels = s.Levels with { BottomZ = s.Levels.BottomZ - 4 } };
        PathFinding f = Assert.Single(Run(job, mesh, BankOf("F1"))[PathQuestion.Cut]!.Findings);
        Assert.Equal((7, true, "Corta 4 mm abaixo da peça"), (f.Operation, f.Grave, f.Text));
        Assert.NotNull(f.Line);
    }

    [Fact]
    public void Desvio_de_lado_de_dois_decimos_e_acusado()
    {
        (CamJob job, TriangleMesh mesh) = Load("F1");
        IReadOnlyList<PathFinding> found = Run(job, mesh, BankOf("F1"), m => m.Translated(0.2, 0, 0))[PathQuestion.Cut]!.Findings;
        Assert.Contains(found, f => f.Grave && f.Text.StartsWith("Entra 0,", StringComparison.Ordinal) && f.Text.EndsWith(" mm de lado na peça", StringComparison.Ordinal));
    }

    [Fact]
    public void Ferramenta_sem_forma_no_armario_fica_nao_conferida()
    {
        (CamJob job, TriangleMesh mesh) = Load("F2");
        ToolBank bank = BankOf("F2");
        JobBuild build = CamJobBuilder.BuildFrom(job, null, CamStockTimeline.Compute(job, null, bank), bank);
        ToolBank noType = bank with { Tools = [.. bank.Tools.Select(t => t with { Type = null })] };
        PathAnswer cut = PathCheck.Run(job, build, null, noType, null, mesh)[PathQuestion.Cut]!;
        Assert.Equal(PathState.NotChecked, cut.State);
        Assert.Contains("o armário não diz a forma da ferramenta", cut.Unchecked);
    }
}

/// <summary>CONFERIDOR-01, fatia 2: só com DXF, o corte contra o contorno do desenho.</summary>
public class Conferidor01ContourTests
{
    /// <summary>Gera com o desenho certo e confere com <paramref name="drawing"/>: é o percurso errado de propósito.</summary>
    private static PathAnswer Cut(CamJob job, Contour? drawing = null, ToolBank? bank = null)
    {
        bank ??= Conferidor01Jobs.Bank;
        JobBuild build = CamJobBuilder.Build(job, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        if (drawing is not null)
        {
            job.Contours[0] = drawing;
        }

        return PathCheck.Run(job, build, null, bank, null, null)[PathQuestion.Cut]!;
    }

    private static CamJob With(params CamOperationSpec[] specs)
    {
        CamJob job = Conferidor01Jobs.Empty();
        job.Operations.AddRange(specs);
        return job;
    }

    private static CamOperationSpec Contour(ContourSide side, bool comp = false) =>
        Conferidor01Jobs.Spec(JobOpKind.Contour, side: side) with { ContourParams = new ContourParams(side, ControllerComp: comp, LeadRadius: comp ? 6 : 3) };

    [Fact]
    public void Percurso_certo_encosta_no_contorno_e_nao_acusa()
    {
        Assert.Equal(PathState.Clear, Cut(With(Contour(ContourSide.Outside))).State);
        Assert.Equal(PathState.Clear, Cut(With(Contour(ContourSide.Inside))).State);
        Assert.Equal(PathState.Clear, Cut(With(Contour(ContourSide.Outside, comp: true))).State);
        Assert.Equal(PathState.Clear, Cut(Conferidor01Jobs.Pocket()).State);
    }

    [Theory]
    [InlineData(ContourSide.Outside, 0.2, "0,29")] // no canto vivo, a diagonal de 0,2 × 0,2
    [InlineData(ContourSide.Inside, -0.2, "0,2")]
    public void Corte_que_passa_do_contorno_e_grave(ContourSide side, double grow, string over)
    {
        PathFinding f = Assert.Single(Cut(With(Contour(side)), Core.Cam.Contour.Rectangle(-grow, -grow, 60 + (2 * grow), 40 + (2 * grow))).Findings);
        Assert.Equal((0, true, $"Corta {over} mm além do contorno"), (f.Operation, f.Grave, f.Text));
        Assert.NotNull(f.Line);
    }

    [Fact]
    public void Ilha_do_bolsao_tambem_e_parede()
    {
        CamJob job = With(Conferidor01Jobs.Spec(JobOpKind.Pocket) with { Islands = true });
        job.Contours.Add(Core.Cam.Contour.Circle(new Point2(30, 20), 5));
        Assert.Equal(PathState.Clear, Cut(job).State);

        JobBuild build = CamJobBuilder.Build(job, null, Conferidor01Jobs.Bank);
        job.Contours[1] = Core.Cam.Contour.Circle(new Point2(30, 20), 5.5);
        PathFinding f = Assert.Single(PathCheck.Run(job, build, null, Conferidor01Jobs.Bank, null, null)[PathQuestion.Cut]!.Findings);
        Assert.StartsWith("Corta 0,5", f.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Contorno_sobre_a_linha_nao_tem_lado_e_fica_nao_conferido()
    {
        PathAnswer cut = Cut(With(Contour(ContourSide.OnLine)));
        Assert.Equal((PathState.NotChecked, "Corte no contorno: não conferido (op. 1: contorno sobre a linha não tem lado da peça)"), (cut.State, cut.Unchecked));
    }

    [Fact]
    public void Furo_menor_que_a_broca_e_grave_e_o_de_rosca_e_conferir()
    {
        PathFinding Drill(double diameter)
        {
            CamJob job = With(Conferidor01Jobs.Spec(JobOpKind.Drilling) with { ContourIndex = 1, Drill = new DrillSpec() });
            job.Contours.Add(Core.Cam.Contour.Circle(new Point2(30, 20), diameter / 2));
            return Assert.Single(Cut(job).Findings);
        }

        Assert.True(Drill(8).Grave);
        Assert.False(Drill(9.8).Grave);
    }

    [Fact]
    public void Chanfro_passa_do_contorno_de_proposito_e_e_conferir()
    {
        CamOperationSpec s = Conferidor01Jobs.Spec(JobOpKind.Chamfer) with { Chamfer = new ChamferParams(ContourSide.Outside, 90, 1, 2, 3) };
        PathFinding f = Assert.Single(Cut(With(s)).Findings);
        Assert.False(f.Grave);
        Assert.StartsWith("O chanfro passa 1 mm do contorno", f.Text, StringComparison.Ordinal);
    }
}
