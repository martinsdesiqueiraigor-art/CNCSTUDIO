using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;
using Xunit.Abstractions;

namespace CncStudio.Core.Tests;

/// <summary>CAM-VOXEL-01: resto, "começar no material" e peça × bruto com o bruto em voxel (trabalho com face girada).</summary>
public class CamVoxel01Tests(ITestOutputHelper output)
{
    [Fact]
    public void Vista_de_cima_do_voxel_ve_o_bolsao_e_ignora_o_furo_lateral()
    {
        // bloco 20 × 20 × 10 (topo Z0); bolsão Ø6 de 5 mm no centro; furo lateral Ø4 em Y16, Z−7, entrando pelo X+ até X10
        var v = new VoxelStock(Bounds3.Empty.Include(new Point3(0, 0, -10)).Include(new Point3(20, 20, 0)), 0.5);
        Assert.True(v.Carve(new Point3(10, 10, -5), new Point3(0, 0, 1), ToolProfile.Flat(6), 20));
        Assert.True(v.Carve(new Point3(10, 16, -7), new Point3(1, 0, 0), ToolProfile.Flat(4), 20));

        HeightMap top = v.TopMap();
        Assert.Equal(0, top.TopZ, 6);
        Assert.Equal(-5, top.GetHeightAt(10, 10), 3); // fundo do bolsão
        Assert.Equal(0, top.GetHeightAt(16, 16), 3); // em cima do furo lateral: a superfície continua inteira
        Assert.Equal(0, top.GetHeightAt(2, 2), 3);
        Assert.False(top.HasEmptyCells);

        // coluna vazada de cima a baixo fica vazia (sem material)
        Assert.True(v.Carve(new Point3(4, 4, -11), new Point3(0, 0, 1), ToolProfile.Flat(2), 20));
        HeightMap through = v.TopMap();
        Assert.True(through.HasEmptyCells);
        Assert.True(through.IsEmptyCell((int)(4 / 0.5), (int)(4 / 0.5)));
    }

    [Fact]
    public void Topo_da_vista_e_o_do_bruto_mesmo_com_a_grade_arredondada()
    {
        // 42 mm com voxel de 0,388: a grade passa do topo; a vista de cima não pode dizer que há material acima dele
        var v = new VoxelStock(Bounds3.Empty.Include(new Point3(-62, -47, -40)).Include(new Point3(62, 47, 2)), 0.388);
        Assert.True(v.OriginZ + (v.Nz * v.VoxelSize) > 2.001);
        HeightMap top = v.TopMap();
        Assert.Equal(2, top.TopZ, 6);
        Assert.Equal(2, top.GetHeightAt(0, 0), 4);
    }

    [Fact]
    public void F1_num_trabalho_so_faz_o_resto_e_compara_a_peca()
    {
        CamJob unico = F1Part.UnicoJob();
        MachineProfile machine = F1Part.SideMachine();
        ToolBank bank = F1Part.Bank();
        CamStockTimeline t = CamStockTimeline.Compute(unico, machine, bank);
        Assert.Null(t.Problem);
        Assert.True(t.UsesVoxels);
        Assert.All(t.States, s => Assert.Equal(CamStockStatus.Ready, s.Status));
        Assert.Empty(t.RapidNotes);

        // o resto tira o mesmo que no F1 de 3 eixos (grade de alturas), dentro de 5%
        int rest = unico.Operations.FindIndex(o => o.Label == "RESTO BOLSAO");
        CamStockTimeline grid = CamStockTimeline.Compute(F1Part.MainJob(), null, bank);
        double withFace = t.States[rest].RemovedVolume, without = grid.States[rest].RemovedVolume;
        output.WriteLine($"resto: voxel {withFace:0} mm³ (célula {t.Voxels!.VoxelSize:0.###}), grade {without:0} mm³");
        Assert.InRange(withFace, without * 0.95, without * 1.05);

        // "começar no material" do faceamento: aplicado (sem a nota de "fica pelo digitado")
        Assert.NotNull(t.States[0].Start);
        Assert.Null(t.States[0].StartNote);

        // peça × bruto: disponível com voxel (vista de cima) e sem gouge no fim
        CamStockCompare c = CamStockCompare.Create(t, unico, F1Part.Mesh, out string? problem)!;
        Assert.Null(problem);
        Assert.False(c.Final()!.HasGouge);
    }

    [Fact]
    public void Resto_em_face_girada_ainda_nao_vale_e_diz_o_motivo()
    {
        CamJob job = F1Part.UnicoJob();
        int rest = job.Operations.FindIndex(o => o.Label == "RESTO BOLSAO");
        job.Operations[rest] = job.Operations[rest] with { Face = new RotaryFaceSpec("B", -90, 60) };
        JobBuild b = CamJobBuilder.Build(job, F1Part.SideMachine(), F1Part.Bank());
        Assert.Contains(b.Errors, e => e.Contains("em face girada", StringComparison.Ordinal));
    }
}
