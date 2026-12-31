using System.Diagnostics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Step;
using Xunit.Abstractions;

namespace CncStudio.Step.Tests;

/// <summary>
/// STEP-PRECISAO-01: quanto o acabamento 3D entra na peça do CAD, medido também entre os pontos programados, com o STEP lido na precisão
/// pedida pela tolerância.
/// </summary>
public class StepPrecisao01MeshTests(ITestOutputHelper output)
{
    private const int Finish = 9;
    private const double Tolerance = 0.02;

    private static byte[] File(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name));

    private static string Text(string name) => System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static TriangleMesh Read(byte[] step, double deflection) => StepMeshReader.Read(step, deflection, CamFinePart.AngularDeflection).Mesh!;

    private static CamFinePart Fine(byte[] step, double tolerance)
    {
        double d = CamFinePart.DeflectionFor(tolerance);
        return CamFinePart.Empty.With(d, Read(step, d), [d]);
    }

    /// <summary>Pontos a cada <paramref name="step"/> mm ao longo dos cortes.</summary>
    private static IEnumerable<Point3> Along(IReadOnlyList<ToolMove> moves, double step)
    {
        for (int i = 1; i < moves.Count; i++)
        {
            ToolMove a = moves[i - 1], b = moves[i];
            if (a.Kind != MoveKind.Feed || b.Kind != MoveKind.Feed)
            {
                continue;
            }

            double length = Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)) + ((b.Z - a.Z) * (b.Z - a.Z)));
            int n = Math.Max(1, (int)(length / step));
            for (int k = 0; k < n; k++)
            {
                double t = (double)k / n;
                yield return new Point3(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
            }
        }
    }

    private static CamJob F1(TriangleMesh mesh, CamFinePart? fine)
    {
        CamJob job = CamJobJson.FromJson(Text("F1/F1.casillas-job")).Job!;
        job.PartMesh = mesh;
        job.FinePart = fine;
        CamOperationSpec s = job.Operations[Finish];
        job.Operations[Finish] = s with { Surface3D = s.Surface3D! with { Tolerance = Tolerance } };
        return job;
    }

    private static JobBuild Build(CamJob job)
    {
        JobBuild build = CamJobBuilder.Build(job, null, ToolBankJson.Parse(Text("F1/F1.casillas-ferramentas")).Bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return build;
    }

    [Fact]
    public void Calota_da_F1_fica_dentro_da_tolerancia_e_o_resto_do_programa_nao_muda()
    {
        byte[] step = File("F1/F1.step");
        TriangleMesh usual = Read(step, CamFinePart.BaseDeflection);
        JobBuild before = Build(F1(usual, null));
        var clock = Stopwatch.StartNew();
        JobBuild after = Build(F1(usual, Fine(step, Tolerance)));
        double seconds = clock.Elapsed.TotalSeconds;

        // esfera R16,25 com centro em X27 Y6 Z-16,25; a ponta da esférica Ø6 anda na esfera R19,25 com o centro 3 mm abaixo
        double Deepest(JobBuild b) => Along(b.Items[Finish].Result!.Operation!.Moves, 0.05).Select(p =>
        {
            double x = p.X - 27, y = p.Y - 6, z = p.Z + 19.25, r = Math.Sqrt((x * x) + (y * y));
            double e = Math.Sqrt((r * r) + (z * z)) - 19.25;
            return Math.Atan2(r, z) * 180 / Math.PI > 58 || Math.Abs(e) > 0.3 ? 0 : -e; // só a calota, sem o filete
        }).Max();
        int Moves(JobBuild b) => b.Items[Finish].Result!.Operation!.Moves.Count;
        output.WriteLine($"F1: entrava {Deepest(before):0.000}, entra {Deepest(after):0.000}; {Moves(before)} -> {Moves(after)} movimentos; {seconds:0.00} s");
        Assert.InRange(Deepest(after), 0, Tolerance);
        Assert.True(Deepest(before) > Tolerance); // era o problema
        foreach (JobOpResult r in before.Items.Where(r => r.Index != Finish && !r.Skipped))
        {
            Assert.Equal(r.Result!.Operation!.Moves, after.Items[r.Index].Result!.Operation!.Moves);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Superficie_livre_fica_dentro_da_tolerancia(bool levels)
    {
        byte[] step = File("Dados/peca-livre.step");
        TriangleMesh usual = Read(step, CamFinePart.BaseDeflection);
        var exact = new DropCutter(Read(step, 0.001), 3);
        var tool = new CamTool(1, 6, 10000, 2000, 500, "E6");
        double top = usual.Bounds.Max.Z;
        OperationResult Cut(CamFinePart? fine)
        {
            var job = new CamJob { PartMesh = usual, FinePart = fine };
            return CamSurface3D.Build(job, new CamOperationSpec(JobOpKind.Finish3D, tool, new CamLevels(top + 25, top + 2, top, usual.Bounds.Min.Z, 10))
            {
                ContourIndex = -1, Surface3D = new Surface3DParams(1, Tolerance, 0, 0) { ToolType = "esferica", ZLevels = levels, ZLevelStep = 1, ZLevelStepOver = 1 },
            });
        }

        double Deepest(OperationResult r)
        {
            Assert.True(r.Ok, r.Error);
            return Along(r.Operation!.Moves, 0.25).Where((_, i) => i % 3 == 0).Where(p => Math.Abs(p.X) < 46 && Math.Abs(p.Y) < 46)
                .Select(p => exact.TipHeight(p.X, p.Y) is { } z ? z - p.Z : 0).Max();
        }

        double was = Deepest(Cut(null));
        var clock = Stopwatch.StartNew();
        OperationResult now = Cut(Fine(step, Tolerance));
        double seconds = clock.Elapsed.TotalSeconds, deepest = Deepest(now);
        output.WriteLine($"Livre, {(levels ? "nível Z" : "varredura")}: entrava {was:0.000}, entra {deepest:0.000}; {now.Operation!.Moves.Count} movimentos; {seconds:0.00} s");
        Assert.InRange(deepest, 0, Tolerance);
    }

    [Fact]
    public void A_leitura_fina_da_F1_acha_a_calota_escolhida_na_malha_de_sempre()
    {
        byte[] step = File("F1/F1.step");
        TriangleMesh usual = Read(step, CamFinePart.BaseDeflection);
        MeshFeatures features = MeshFeatures.Analyze(usual);
        PartGeometryList list = PartGeometryList.Of(features);
        MeshFace dome = features.Faces.First(f => list.Item(f).Name == "Superfície curva" && Math.Abs(f.Box.Min.Z + 10) < 0.02);
        foreach (double tolerance in new[] { 0.05, 0.02, 0.01 })
        {
            CamJob job = F1(usual, Fine(step, tolerance));
            CamOperationSpec s = job.Operations[Finish];
            OperationResult r = CamSurface3D.Build(job, s with
            {
                ContourIndex = -1, Geometry = new GeoSource([JobGeometry.Of(dome)], LoopFilter.All, []), Surface3D = s.Surface3D! with { Tolerance = tolerance },
            });
            Assert.True(r.Ok, r.Error);
            Assert.DoesNotContain(CamSurface3D.FineWithoutFace, r.Operation!.Warnings);
        }
    }
}
