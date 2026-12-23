using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests;

/// <summary>CAM-VISTA3D-01: região de onde a operação tirou material, pintada no 3D.</summary>
public class CamRemovedSurfaceTests
{
    private static CamJob Load(string name)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", name + ".casillas-job");
        JobLoadResult loaded = CamJobJson.FromJson(File.ReadAllText(file));
        Assert.True(loaded.Ok, loaded.Error);
        return loaded.Job!;
    }

    /// <summary>Volume tirado pela área do fundo (faces para cima) vezes a altura que havia antes.</summary>
    private static double FloorArea(SolidMesh mesh)
    {
        double area = 0;
        for (int t = 0; t < mesh.IndexCount; t += 3)
        {
            Point3 P(int k)
            {
                int v = mesh.Indices[t + k] * 3;
                return new Point3(mesh.Positions[v], mesh.Positions[v + 1], mesh.Positions[v + 2]);
            }

            Point3 a = P(0), b = P(1), c = P(2);
            area += (((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X))) / 2;
        }

        return area;
    }

    [Fact]
    public void Cada_operacao_pinta_as_celulas_que_rebaixou()
    {
        CamStockTimeline t = CamStockTimeline.Compute(Load("fresa-bloco-siemens"), null);
        for (int i = 0; i < t.States.Count; i++)
        {
            Assert.True(t.ShowAfter(i - 1));
            float[] was = t.Map!.Heights.ToArray();
            Assert.True(t.ShowAfter(i));
            float[] now = t.Map!.Heights.ToArray();
            int cells = Enumerable.Range(0, now.Length).Count(k => was[k] - now[k] > 1e-3f && now[k] > t.Map.BottomZ + 1e-3f);

            SolidMesh? mesh = t.RemovedSurface(i, 0xFF0000);
            Assert.Equal(cells * t.Map.CellSize * t.Map.CellSize, mesh is null ? 0 : FloorArea(mesh), 1);
            // só pinta: o material mostrado continua o mesmo
            Assert.Equal(now, t.Map.Heights.ToArray());
        }
    }

    [Fact]
    public void A_regiao_fica_entre_o_fundo_do_corte_e_a_altura_de_antes()
    {
        CamStockTimeline t = CamStockTimeline.Compute(Load("fresa-bloco-siemens"), null);
        int i = t.States.ToList().FindLastIndex(s => s.RemovedVolume > 0);
        SolidMesh mesh = t.RemovedSurface(i, 0xFF0000)!;
        HeightMap map = t.Map!;
        Assert.True(mesh.Bounds.Max.Z <= map.TopZ + map.CellSize);
        Assert.True(mesh.Bounds.Min.Z >= map.BottomZ);
        Assert.True(mesh.Edges.IsEmpty);
    }

    [Fact]
    public void O_volume_pintado_e_o_volume_que_a_operacao_tirou()
    {
        CamStockTimeline t = CamStockTimeline.Compute(Load("fresa-bloco-siemens"), null);
        Assert.All(t.States, s =>
        {
            double volume = t.RemovedVolumeMesh(s.Index, 0xFF0000)?.EnclosedVolume() ?? 0;
            Assert.InRange(volume, s.RemovedVolume * 0.999 - 0.5, s.RemovedVolume * 1.001 + 0.5);
        });
    }

    [Fact]
    public void Todas_juntas_cobrem_uma_vez_o_que_foi_cortado()
    {
        CamStockTimeline t = CamStockTimeline.Compute(Load("fresa-bloco-siemens"), null);
        t.ShowAfter(-1);
        float[] was = t.Map!.Heights.ToArray();
        t.ShowAfter(t.States.Count - 1);
        float[] end = t.Map!.Heights.ToArray();
        int cells = Enumerable.Range(0, end.Length).Count(k => was[k] - end[k] > 1e-3f && end[k] > t.Map.BottomZ + 1e-3f);
        uint[] colors = [.. t.States.Select(s => (uint)s.Index + 1)];
        // cada célula do fundo aparece uma vez só, com a cor da última que cortou ali
        Assert.Equal(cells * t.Map.CellSize * t.Map.CellSize, FloorArea(t.AllRemoved(colors, volume: false)!), 1);
        Assert.Equal(t.States.Sum(s => s.RemovedVolume), t.AllRemoved(colors, volume: true)!.EnclosedVolume(), t.States.Sum(s => s.RemovedVolume) * 0.002);
        Assert.Null(t.AllRemoved([], volume: false));
        Assert.False(CamViewOptions.Default.PaintAll);
        Assert.True(CamViewOptions.Parse((CamViewOptions.Default with { PaintAll = true }).ToText()).PaintAll);
    }

    [Fact]
    public void A_escolha_de_pintar_o_volume_fica_guardada()
    {
        Assert.False(CamViewOptions.Default.RemovedVolume);
        Assert.True(CamViewOptions.Parse((CamViewOptions.Default with { RemovedVolume = true }).ToText()).RemovedVolume);
        Assert.False(CamViewOptions.Parse("pintar=outra").RemovedVolume);
    }

    [Fact]
    public void Sem_estado_ou_desligada_nao_pinta()
    {
        CamJob job = Load("fresa-bloco-siemens");
        job.Operations[0] = job.Operations[0] with { Enabled = false };
        CamStockTimeline t = CamStockTimeline.Compute(job, null);
        Assert.Null(t.RemovedSurface(0, 0));
        Assert.Null(t.RemovedVolumeMesh(0, 0));
        Assert.Null(t.RemovedSurface(-1, 0));
        Assert.Null(t.RemovedSurface(t.States.Count, 0));
    }
}
