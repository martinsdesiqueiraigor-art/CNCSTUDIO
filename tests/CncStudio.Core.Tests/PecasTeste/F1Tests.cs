using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-F1-01 fatia a: a peça-teste CASILLAS-F1 programada de ponta a ponta. O trabalho salvo gera o mesmo programa Fanuc da
/// referência, sem rápido no material, sem rápido em diagonal e sem gouge na peça × bruto.
/// </summary>
public class F1Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Theory]
    [InlineData(F1Part.MainName)]
    [InlineData(F1Part.SideName)]
    [InlineData(F1Part.UnicoName)]
    public void Trabalho_F1_gera_igual_a_referencia_sem_rapido_no_material_nem_gouge(string name)
    {
        // CAM-VOXEL-01: o F1-unico junta o F1 e o lateral (face girada: bruto em voxel, resto pela vista de cima)
        bool side = name != F1Part.MainName;
        CamJob built = name == F1Part.SideName ? F1Part.SideJob() : name == F1Part.UnicoName ? F1Part.UnicoJob() : F1Part.MainJob();
        ToolBank bank = F1Part.Bank();
        MachineProfile? machine = side ? F1Part.SideMachine() : null;
        if (F1Part.Rewrite)
        {
            File.WriteAllText(F1Part.PathOf("F1.casillas-ferramentas"), ToolBankJson.ToJson(bank));
            File.WriteAllText(F1Part.PathOf(name + ".casillas-job"), CamJobJson.ToJson(built));
            if (machine is not null)
            {
                File.WriteAllText(F1Part.PathOf(name + ".maquina.json"), MachineProfileJson.Serialize(machine));
            }
        }

        // o arquivo salvo é o que a rota da tela monta (reconhecimento, face do 3D, banco)
        string json = F1Part.Read(name + ".casillas-job");
        Assert.Equal(json, CamJobJson.ToJson(built).Replace("\r\n", "\n"));
        ToolBankReadResult read = ToolBankJson.Parse(F1Part.Read("F1.casillas-ferramentas"));
        Assert.True(read.Bank is not null, read.Error);
        bank = read.Bank!;
        if (side)
        {
            (machine, string? error) = MachineProfileJson.Parse(F1Part.Read(name + ".maquina.json"));
            Assert.Null(error);
        }

        JobLoadResult loaded = CamJobJson.FromJson(json);
        Assert.True(loaded.Ok, loaded.Error);
        CamJob job = loaded.Job!;
        job.PartMesh = F1Part.Mesh;

        JobBuild build = CamJobBuilder.Build(job, machine, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        foreach (string w in build.Warnings.Distinct())
        {
            output.WriteLine("aviso: " + w);
        }

        if (F1Part.Rewrite)
        {
            File.WriteAllText(F1Part.PathOf(name + ".nc"), build.Program);
        }

        AssertSameLines(F1Part.Read(name + ".nc"), build.Program);

        // rápidos: sobem reto, andam e descem reto; nenhum anda abaixo do topo da operação (antes de girar para a face)
        foreach (JobOpResult r in build.Items)
        {
            CamOperationSpec s = job.Operations[r.Index];
            if (r.Result?.Operation is { } op && s.Face is null)
            {
                Assert.True(CamRapidos02Tests.Diagonals(op.Moves, s.Levels.TopZ) is { Count: 0 } bad, $"{op.Name}: {string.Join("; ", CamRapidos02Tests.Diagonals(op.Moves, s.Levels.TopZ).Take(3))}");
            }
        }

        // rápido no material, operação por operação, no bruto que as anteriores deixaram
        CamStockTimeline timeline = CamStockTimeline.Compute(job, machine, bank);
        Assert.Null(timeline.Problem);
        Assert.All(timeline.States, st => Assert.Equal(CamStockStatus.Ready, st.Status));
        foreach (string n in timeline.RapidNotes)
        {
            output.WriteLine(n);
        }

        Assert.Empty(timeline.RapidNotes);
        output.WriteLine($"bruto {timeline.InitialVolume:0} mm³ → {timeline.States[^1].Volume:0} mm³ (peça {F1Part.Mesh.Volume:0} mm³)");

        // TESTE-F1-02: o lateral (e o único) fura a face X+ (furo Ø6 de X60 a X48 em Y ±20, Z−25) e não a X−
        if (side)
        {
            VoxelStock v = timeline.Voxels!;
            timeline.ShowAfter(job.Operations.Count - 1);
            bool Solid(double x, double y, double z) => v.IsSolid(
                (int)Math.Floor((x - v.OriginX) / v.VoxelSize), (int)Math.Floor((y - v.OriginY) / v.VoxelSize), (int)Math.Floor((z - v.OriginZ) / v.VoxelSize));
            Assert.All(new[] { 20.0, -20.0 }, y =>
            {
                Assert.False(Solid(55, y, -25), $"sem furo na face X+ em Y{y}");
                Assert.True(Solid(-55, y, -25), $"furo na face X− em Y{y}");
            });
        }

        // peça × bruto no fim do programa (com voxel, vista de cima: CAM-VOXEL-01)
        {
            CamStockCompare compare = CamStockCompare.Create(timeline, job, F1Part.Mesh, out string? problem)!;
            Assert.Null(problem);
            CamStockCompareResult end = compare.After(job.Operations.Count - 1)!;
            output.WriteLine($"gouge {end.GougeVolume:0.###} mm³; excesso {end.ExcessVolume:0} mm³");
            Assert.False(end.HasGouge, $"gouge de {end.GougeVolume:0.###} mm³");
        }
    }

    private static void AssertSameLines(string expected, string actual)
    {
        string[] e = expected.Replace("\r\n", "\n").Split('\n');
        string[] a = actual.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < Math.Min(e.Length, a.Length); i++)
        {
            Assert.True(e[i] == a[i], $"Linha {i + 1} diferente.\nEsperado: {e[i]}\nGerado:   {a[i]}");
        }

        Assert.Equal(e.Length, a.Length);
    }
}
