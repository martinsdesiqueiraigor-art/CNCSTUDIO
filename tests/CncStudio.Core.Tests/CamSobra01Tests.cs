using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-SOBRA-01: sobra por operação na F1, na F2 e em peças simples.</summary>
public class CamSobra01Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static string F2Path(string file) => Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", file);

    private static (CamJob Job, CamLeftover Leftover) Part(string path, TriangleMesh mesh, Action<CamJob>? change = null)
    {
        JobLoadResult read = CamJobJson.FromJson(File.ReadAllText(path));
        Assert.True(read.Ok, read.Error);
        CamJob job = read.Job!;
        job.PartMesh = mesh;
        change?.Invoke(job);
        return (job, Leftover(job, mesh));
    }

    private static CamLeftover Leftover(CamJob job, TriangleMesh mesh)
    {
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, F1Part.Bank());
        Assert.All(timeline.States, st => Assert.True(st.Status == CamStockStatus.Ready, st.Reason));
        CamStockCompare? compare = CamStockCompare.Create(timeline, job, mesh, out string? problem);
        Assert.True(compare is not null, problem);
        return CamLeftover.Create(timeline, job, compare!);
    }

    private void Print(CamLeftoverResult r)
    {
        foreach (LeftoverRegion o in r.Operations)
        {
            output.WriteLine($"op {o.Operation + 1}: {o.Volume:0.0} mm³, altura {o.Height:0.00}, X {o.MinX:0.0}..{o.MaxX:0.0} Y {o.MinY:0.0}..{o.MaxY:0.0}");
        }

        output.WriteLine($"fora {r.OutsideVolume:0.0} mm³; gouge {r.GougeVolume:0.0}; célula {r.CellSize:0.000}");
    }

    [Fact]
    public void F2_so_acusa_o_pe_da_parede_da_calota()
    {
        TriangleMesh mesh = StlReader.Read(File.ReadAllBytes(F2Path("F2.stl"))).Mesh!;
        (_, CamLeftover leftover) = Part(F2Path("F2.casillas-job"), mesh);
        CamLeftoverResult end = leftover.End()!;
        Print(end);
        LeftoverRegion dome = Assert.Single(end.Operations);
        Assert.Equal(2, dome.Operation); // o acabamento 3D vai até Z−10; o contorno da parede para em Z−7
        Assert.InRange(dome.Volume, 100, 320);
        Assert.InRange(dome.Height, 2.5, 3.1);
        Assert.InRange(end.OutsideVolume, 90_000, 97_000); // furos, canal e o outro bolsão: só informação

        // depois do desbaste a calota inteira ainda tem sobra, e o sobremetal digitado aparece separado
        CamLeftoverResult rough = leftover.After(1)!;
        Print(rough);
        Assert.Equal(1, Assert.Single(rough.Operations).Operation);
        Assert.InRange(rough.Volume, 3500, 4500);
        Assert.Contains(LeftoverCell.Programmed, rough.Cells);
        Assert.DoesNotContain(LeftoverCell.Programmed, end.Cells);
    }

    [Fact]
    public void F1_acusa_a_calota_e_nao_conta_o_cone_da_broca()
    {
        (CamJob job, CamLeftover leftover) = Part(F1Part.PathOf("F1.casillas-job"), F1Part.Mesh);
        CamLeftoverResult end = leftover.End()!;
        Print(end);
        LeftoverRegion dome = end.Operations.MaxBy(o => o.Volume)!;
        Assert.Equal(JobOpKind.Finish3D, job.Operations[dome.Operation].Kind);
        Assert.InRange(dome.Volume, 450, 650);
        Assert.All(end.Operations, o => Assert.NotEqual(JobOpKind.Drilling, job.Operations[o.Operation].Kind));
        Assert.InRange(end.OutsideVolume, 0, 5);
    }

    // bloco 60×40×20 com um bolsão 40×20 até Z−5 (canto vivo) e um rebaixo 6×6 até Z−5 que ninguém usina
    private static TriangleMesh Block()
    {
        var t = new List<(Point3, Point3, Point3)>();
        void Quad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            t.Add((a, b, c));
            t.Add((a, c, d));
        }

        void Top(double x0, double y0, double x1, double y1, double z) => Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z));
        Top(0, 0, 60, 10, 0);
        Top(0, 30, 60, 40, 0);
        Top(0, 10, 10, 30, 0);
        Top(10, 10, 50, 30, -5);
        Top(50, 10, 52, 30, 0);
        Top(52, 10, 58, 16, -5);
        Top(52, 16, 58, 30, 0);
        Top(58, 10, 60, 30, 0);
        return new TriangleMesh(t);
    }

    private static CamJob BlockJob(double bottom, PocketParams pocket)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top) };
        job.Contours.Add(Contour.Rectangle(10, 10, 40, 20));
        job.SetStock(new JobStock(0, 0, 60, 40, 20), null);
        job.Operations.Add(new CamOperationSpec(JobOpKind.Pocket, new CamTool(1, 10, 8000, 1000, 300, "Topo D10"), new CamLevels(25, 2, 0, bottom, 2.5))
        {
            ContourIndex = 0,
            PocketParams = pocket,
        });
        return job;
    }

    [Fact]
    public void Canto_vivo_conta_e_o_que_ninguem_usina_fica_fora()
    {
        CamLeftoverResult r = Leftover(BlockJob(-5, new PocketParams(50, 0, 1)), Block()).End()!;
        Print(r);
        LeftoverRegion corners = Assert.Single(r.Operations);
        // quatro cantos de raio 5: (4 − π)·25·5 = 107 mm³, menos a faixa de uma célula junto da parede
        Assert.InRange(corners.Volume, 50, 107);
        Assert.Equal(5, corners.Height, 1);
        Assert.InRange(r.OutsideVolume, 130, 180); // rebaixo de 6×6×5
    }

    [Fact]
    public void Fundo_digitado_mais_raso_nao_e_sobra_da_operacao()
    {
        CamLeftoverResult r = Leftover(BlockJob(-3, new PocketParams(50, 0, 1)), Block()).End()!;
        Print(r);
        Assert.InRange(Assert.Single(r.Operations).Height, 2.9, 3.1); // só os cantos, contados até Z−3
        Assert.InRange(r.OutsideVolume, 1500, 1850); // 2 mm no fundo do bolsão mais o rebaixo
    }

    [Fact]
    public void Sobremetal_digitado_aparece_como_programado()
    {
        PocketParams pocket = new PocketParams(50, 1, 1) { Strategy = PocketStrategy.Adaptive, OptimalLoad = 2, FloorAllowance = 1, Entry = PocketEntry.Helix, HelixDiameter = 12, HelixPitch = 1 };
        CamLeftoverResult r = Leftover(BlockJob(-5, pocket), Block()).End()!;
        Print(r);
        // meio do bolsão: 1 mm no fundo, de propósito
        int column = (int)((30 - r.OriginX) / r.CellSize), row = (int)((20 - r.OriginY) / r.CellSize);
        Assert.Equal(LeftoverCell.Programmed, r.Cells[(row * r.Columns) + column]);
        // meio da parede de baixo: 1 mm na parede, de propósito
        row = (int)((10.7 - r.OriginY) / r.CellSize);
        Assert.Equal(LeftoverCell.Programmed, r.Cells[(row * r.Columns) + column]);
    }
}
