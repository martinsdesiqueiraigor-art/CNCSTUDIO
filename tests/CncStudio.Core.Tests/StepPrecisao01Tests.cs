using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>STEP-PRECISAO-01: o acabamento 3D de peça STEP numa leitura mais fina que a do resto do trabalho.</summary>
public class StepPrecisao01Tests
{
    private const int Finish = 9; // calota da F1, nível Z

    private static readonly TriangleMesh Usual = F1Part.Mesh;

    private static readonly ToolBank Bank = F1Part.Bank();

    private static CamJob Job(double tolerance, CamFinePart? fine, bool levels = true, bool all = false)
    {
        CamJob job = F1Part.MainJob();
        job.PartMesh = Usual;
        job.FinePart = fine;
        CamOperationSpec s = job.Operations[Finish];
        job.Operations[Finish] = s with { Surface3D = s.Surface3D! with { Tolerance = tolerance, ZLevels = levels, StepOver = 1 } };
        for (int i = 0; i < job.Operations.Count && !all; i++)
        {
            job.Operations[i] = job.Operations[i] with { Enabled = i == Finish }; // só o acabamento: o resto não interessa aqui
        }

        return job;
    }

    private static JobOpResult Item(CamJob job) => CamJobBuilder.Build(job, null, Bank).Items[Finish];

    private static CamOperation Cut(CamJob job)
    {
        JobOpResult item = Item(job);
        Assert.True(item.Ok, item.Error);
        return item.Result!.Operation!;
    }

    private static CamFinePart Read(double tolerance, TriangleMesh? mesh)
    {
        double d = CamFinePart.DeflectionFor(tolerance);
        return CamFinePart.Empty.With(d, mesh, [d]);
    }

    private static TriangleMesh Lower(double z) => Usual.Translated(0, 0, -z);

    [Theory]
    [InlineData(0.02, 0.01)]
    [InlineData(0.05, 0.025)]
    [InlineData(0.004, 0.005)] // para no menor
    [InlineData(0.3, 0.05)] // não passa da malha de sempre
    public void A_malha_leva_metade_da_tolerancia(double tolerance, double deflection) =>
        Assert.Equal(deflection, CamFinePart.DeflectionFor(tolerance));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void O_acabamento_corta_a_leitura_fina_com_metade_da_tolerancia(bool levels)
    {
        CamOperation op = Cut(Job(0.02, Read(0.02, Lower(0.3)), levels));
        CamJob same = Job(0.01, null, levels);
        same.PartMesh = Lower(0.3);
        Assert.Equal(Cut(same).Moves, op.Moves);
        Assert.NotEqual(Cut(Job(0.02, null, levels)).Moves, op.Moves);
    }

    [Fact]
    public void As_outras_operacoes_continuam_na_malha_de_sempre()
    {
        JobBuild before = CamJobBuilder.Build(Job(0.02, null, all: true), null, Bank), after = CamJobBuilder.Build(Job(0.02, Read(0.02, Lower(0.3)), all: true), null, Bank);
        Assert.True(after.Ok, string.Join("; ", after.Errors));
        foreach (JobOpResult r in before.Items.Where(r => r.Index != Finish && !r.Skipped))
        {
            Assert.Equal(r.Result!.Operation!.Moves, after.Items[r.Index].Result!.Operation!.Moves);
        }
    }

    [Fact]
    public void Sem_a_leitura_a_operacao_espera_e_nao_e_falta()
    {
        CamJob job = Job(0.02, CamFinePart.Empty);
        JobBuild build = CamJobBuilder.Build(job, null, Bank);
        Assert.True(CamJobBuilder.WaitsFine(build.Items[Finish]));
        Assert.Equal("", build.Program);
        Assert.DoesNotContain(CamWarnings.List(new CamWarningInput(job, build) { Bank = Bank }), w => w.Level == CamWarningLevel.Missing);
    }

    [Fact]
    public void Tolerancia_que_a_malha_de_sempre_atende_nao_pede_leitura()
    {
        CamJob job = Job(0.1, CamFinePart.Empty);
        Assert.Empty(CamFinePart.Used(job));
        Assert.Equal(Cut(Job(0.05, null)).Moves, Cut(job).Moves);
    }

    [Fact]
    public void Na_tela_o_percurso_novo_espera_o_calculo_de_fora()
    {
        CamFinePart fine = Read(0.02, Lower(0.4));
        CamJob job = Job(0.02, fine.WithDeferred(true));
        Assert.True(CamJobBuilder.WaitsFine(Item(job)));
        CamOperation made = Cut(Job(0.02, fine)); // fora da tela, mesma malha
        Assert.Equal(made.Moves, Cut(job).Moves);
    }

    [Fact]
    public void Leitura_que_falhou_usa_a_malha_de_sempre_e_pede_conferencia()
    {
        CamOperation op = Cut(Job(0.02, Read(0.02, null)));
        Assert.Equal(Cut(Job(0.01, null)).Moves, op.Moves);
        Assert.Contains(CamSurface3D.FineNotRead, op.Warnings);
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify(CamSurface3D.FineNotRead, true));
    }

    [Fact]
    public void Face_que_a_malha_fina_nao_tem_usa_a_de_sempre_e_pede_conferencia()
    {
        MeshFeatures features = MeshFeatures.Analyze(Usual);
        PartGeometryList list = PartGeometryList.Of(features);
        MeshFace dome = features.Faces.First(f => list.Item(f).Name == "Superfície curva" && Math.Abs(f.Box.Min.Z - -10) < 0.01);
        CamJob OnFace(CamFinePart fine)
        {
            CamJob job = Job(0.02, fine, levels: false);
            CamOperationSpec s = job.Operations[Finish];
            job.Operations[Finish] = s with { ContourIndex = -1, Geometry = new GeoSource([JobGeometry.Of(dome)], LoopFilter.All, []) };
            return job;
        }

        Assert.DoesNotContain(CamSurface3D.FineWithoutFace, Cut(OnFace(Read(0.02, Lower(0)))).Warnings);
        CamOperation op = Cut(OnFace(Read(0.02, Lower(3))));
        Assert.Contains(CamSurface3D.FineWithoutFace, op.Warnings);
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify(CamSurface3D.FineWithoutFace, true));
    }

    [Fact]
    public void Tolerancia_menor_que_a_malha_acompanha_pede_conferencia()
    {
        Assert.Contains(CamSurface3D.FineLimit, Cut(Job(0.006, Read(0.006, Lower(0)))).Warnings);
        Assert.DoesNotContain(CamSurface3D.FineLimit, Cut(Job(0.01, Read(0.01, Lower(0)))).Warnings);
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify(CamSurface3D.FineLimit, true));
    }

    [Fact]
    public void O_conferidor_usa_a_mesma_malha_do_acabamento()
    {
        CamJob job = Job(0.02, Read(0.02, Lower(0.3)));
        JobBuild build = CamJobBuilder.Build(job, null, Bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        PathAnswer Cuts(TriangleMesh part) => PathCheck.Run(job, build, null, Bank, null, part)[PathQuestion.Cut]!;
        Assert.DoesNotContain(Cuts(Usual).Findings, f => f.Operation == Finish);
        // contra uma peça dada de fora, o corte 0,3 mm mais fundo aparece
        Assert.Contains(Cuts(Usual.Translated(0, 0, 0)).Findings, f => f.Operation == Finish);
    }

    [Fact]
    public void Peca_em_stl_avisa_que_a_precisao_e_a_do_arquivo()
    {
        CamJob job = Job(0.02, null);
        job.PartStep = CamJobPart.Import("F1.stl", Usual, [], true);
        var input = new CamWarningInput(job, CamJobBuilder.Build(job, null, Bank)) { Bank = Bank, StlPrecision = true };
        CamWarning w = Assert.Single(CamWarnings.List(input), x => x.Text == CamSurface3D.StlPrecision);
        Assert.Equal((CamWarningLevel.Check, Finish), (w.Level, w.Operation));
        job.PartStep = CamJobPart.Import("F1.step", Usual, [], true);
        Assert.DoesNotContain(CamWarnings.List(input), x => x.Text == CamSurface3D.StlPrecision);
    }

    [Fact]
    public void A_leitura_fina_fica_no_lugar_da_de_sempre()
    {
        // a mesma peça com um canto 0,03 mm mais para fora: medir pela caixa dela tiraria tudo do lugar
        ModelTurn[] turns = [ModelTurn.XPlus90];
        TriangleMesh fine = new([.. Enumerable.Range(0, Usual.TriangleCount).Select(Usual.Triangle), (new Point3(-0.03, 0, 0), new Point3(1, 0, 0), new Point3(1, 1, 0))]);
        TriangleMesh usual = CamJobPart.Place(Usual, turns, true), placed = CamJobPart.PlaceLike(fine, Usual, turns, true);
        Assert.Equal(usual.Triangle(0), placed.Triangle(0));
        Assert.Equal(CamJobPart.Place(Usual, turns, false).Triangle(0), CamJobPart.PlaceLike(fine, Usual, turns, false).Triangle(0));
    }

    [Fact]
    public void Guarda_poucas_leituras_sem_perder_as_usadas()
    {
        double[] used = [0.01, 0.011, 0.012, 0.013, 0.014, 0.015];
        CamFinePart fine = used.Aggregate(CamFinePart.Empty.With(0.02, Usual, used), (all, d) => all.With(d, Usual, used));
        Assert.All(used, d => Assert.True(fine.Knows(d)));
        Assert.False(fine.Knows(0.02));
        Assert.Same(fine, new CamJob { FinePart = fine }.Copy().FinePart);
    }
}
