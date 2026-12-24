using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-SUPERF-01: passada do desbaste 3D que segue a superfície depois dos níveis.</summary>
public class CamSuperf01Tests
{
    private static readonly CamTool Flat = new(1, 6, 12000, 1500, 400, "Topo D6");
    private static readonly CamLevels Levels = new(40, 30, 15, 0, 5);

    private static readonly RoughParams Plain = new(3, AxialStock: 0.3, RadialStock: 0.3);

    private static List<ToolMove> Moves(CutterShape shape, RoughParams p, IReadOnlyList<Point2>? region = null)
    {
        OperationResult r = SurfaceRoughing.Run(SurfaceRoughingTests.Dome(), Flat, Levels, p, shape, shape == CutterShape.BullNose ? 1 : 0, (-4, -4, 34, 34), region);
        Assert.True(r.Ok, r.Error);
        return [.. r.Operation!.Moves];
    }

    private static CamJob F2(Func<Surface3DParams, Surface3DParams>? tweak = null)
    {
        string folder = Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2");
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(folder, "F2.casillas-job"))).Job!;
        job.PartMesh = StlReader.Read(File.ReadAllBytes(Path.Combine(folder, "F2.stl"))).Mesh!;
        if (tweak is not null)
        {
            job.Operations[1] = job.Operations[1] with { Surface3D = tweak(job.Operations[1].Surface3D!) };
        }

        return job;
    }

    [Fact]
    public void Os_niveis_saem_iguais_e_a_passada_vem_depois()
    {
        List<ToolMove> before = Moves(CutterShape.Flat, Plain), with = Moves(CutterShape.Flat, Plain with { SurfaceStepOver = 1.5 });
        int levels = before.Count - 1; // o último é a subida ao Z seguro
        Assert.Equal(before.Take(levels), with.Take(levels));
        Assert.True(with.Count > before.Count);
        Assert.Contains(with.Skip(levels), m => m.Kind == MoveKind.Feed && m.Z > 0.5 && Math.Abs(m.Z - 5) > 0.5 && Math.Abs(m.Z - 10) > 0.5);
    }

    [Theory]
    [InlineData(CutterShape.Flat)]
    [InlineData(CutterShape.BullNose)]
    [InlineData(CutterShape.Ball)]
    public void Nunca_corta_abaixo_da_sobra_nem_entre_os_pontos(CutterShape shape)
    {
        ITipCutter cutter = SurfaceCutters.Create(SurfaceRoughingTests.Dome(), shape, Flat.Radius + 0.3, shape == CutterShape.BullNose ? 1.3 : 0);
        List<ToolMove> moves = Moves(shape, Plain with { SurfaceStepOver = 2 });
        double worst = 0;
        foreach (ToolMove m in moves.Skip(Moves(shape, Plain).Count - 1).Where(m => m.Kind == MoveKind.Feed))
        {
            worst = Math.Max(worst, Floor(m.X, m.Y) - m.Z);
        }

        for (int i = Moves(shape, Plain).Count; i < moves.Count; i++)
        {
            ToolMove a = moves[i - 1], b = moves[i];
            if (a.Kind != MoveKind.Feed || b.Kind != MoveKind.Feed)
            {
                continue;
            }

            for (double t = 0.05; t < 1; t += 0.05)
            {
                worst = Math.Max(worst, Floor(a.X + (t * (b.X - a.X)), a.Y) - (a.Z + (t * (b.Z - a.Z))));
            }
        }

        Assert.True(worst < 0.005, $"entrou {worst:0.####} mm na sobra");

        double Floor(double x, double y) => cutter.TipHeight(x, y) is { } z ? Math.Max(z + 0.3, 0) : 0;
    }

    [Fact]
    public void Na_descida_a_velocidade_em_Z_nao_passa_do_avanco_em_Z()
    {
        List<ToolMove> moves = Moves(CutterShape.Flat, Plain with { SurfaceStepOver = 1.5 });
        int down = 0;
        for (int i = 1; i < moves.Count; i++)
        {
            ToolMove a = moves[i - 1], b = moves[i];
            double dz = a.Z - b.Z;
            if (b.Kind == MoveKind.Feed && dz > 1e-6)
            {
                double length = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2) + (dz * dz));
                Assert.True(b.Feed * dz / length <= Flat.FeedZ + 1e-6);
                Assert.True(b.Feed > 0 && b.Feed <= Flat.FeedXY);
                down++;
            }
        }

        Assert.True(down > 10);
    }

    [Fact]
    public void Respeita_o_limite_e_recusa_passo_invalido()
    {
        List<Point2> region = Contour.Circle(new Point2(15, 15), 12).Sample(0.01);
        Assert.All(Moves(CutterShape.Flat, Plain with { SurfaceStepOver = 1.5 }, region),
            m => Assert.True(Math.Sqrt(Math.Pow(m.X - 15, 2) + Math.Pow(m.Y - 15, 2)) <= 12.01));
        foreach (double bad in new[] { 0, -1, 6.1, double.NaN })
        {
            OperationResult r = SurfaceRoughing.Run(SurfaceRoughingTests.Dome(), Flat, Levels, Plain with { SurfaceStepOver = bad }, CutterShape.Flat, 0, null);
            Assert.Contains("passada na superfície", r.Error);
        }
    }

    [Fact]
    public void Na_F2_a_calota_fica_com_menos_sobra_sem_corte_alem_da_peca()
    {
        (double before, _) = AfterRoughing(F2());
        (double after, double gouge) = AfterRoughing(F2(p => p with { FollowSurface = true, FollowStepOver = 1.5 }));
        Assert.True(after < before - 1500, $"de {before:0} para {after:0} mm³");
        Assert.Equal(0, gouge, 1);

        static (double Excess, double Gouge) AfterRoughing(CamJob job)
        {
            CamStockTimeline timeline = CamStockTimeline.Compute(job, null, F1Part.Bank(), Simulation.SimulationFactory.DesktopCells);
            TriangleMesh part = CamJobPart.Place(job.PartMesh!, job.PartStep!.Turns, job.PartStep.TopAtZero);
            CamStockCompare compare = CamStockCompare.Create(timeline, job, part, out string? why)!;
            Assert.True(compare is not null, why);
            CamStockCompareResult r = compare.After(1)!;
            return (r.ExcessVolume, r.GougeVolume);
        }
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void O_programa_sai_nos_dois_comandos(CamDialect dialect)
    {
        OperationResult r = SurfaceRoughing.Run(SurfaceRoughingTests.Dome(), Flat, Levels, Plain with { SurfaceStepOver = 1.5 }, CutterShape.Flat, 0, null);
        string program = CamPost.Generate([r.Operation!], new PostOptions(dialect));
        var analysis = ProgramAnalyzer.Analyze(program, dialect == CamDialect.Fanuc ? Dialects.Dialect.Fanuc : Dialects.Dialect.Siemens);
        Assert.DoesNotContain(analysis.Diagnostics, d => d.Severity == Parsing.DiagnosticSeverity.Error);
        Assert.Contains(r.Operation!.Warnings, w => w.StartsWith("Passada na superfície depois dos níveis", StringComparison.Ordinal));
    }

    [Fact]
    public void Ligar_sem_passo_deixa_incompleta_e_desligar_volta_ao_programa_de_antes()
    {
        CamJob job = F2();
        string before = CamJobJson.ToJson(job);
        Assert.DoesNotContain("acompanharSuperficie", before);
        CamOperationSpec original = job.Operations[1];
        IReadOnlyList<ToolMove> moves = CamSurface3D.Build(job, original).Operation!.Moves;

        CamOperationSpec on = CamSurface3D.WithFollow(original, true);
        Assert.Equal([CamJobInfo.Surface3DFollowField], CamJobInfo.MissingFields(on));

        // desligada, o campo vazio não conta
        CamOperationSpec off = CamSurface3D.WithFollow(on, false);
        Assert.Empty(CamJobInfo.MissingFields(off));
        Assert.Equal(moves, CamSurface3D.Build(job, off).Operation!.Moves);
    }

    [Fact]
    public void A_caixa_e_o_passo_voltam_do_arquivo()
    {
        CamJob job = F2(p => p with { FollowSurface = true, FollowStepOver = 1.5 });
        Surface3DParams back = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!.Operations[1].Surface3D!;
        Assert.True(back.FollowSurface);
        Assert.Equal(1.5, back.FollowStepOver);
    }
}
