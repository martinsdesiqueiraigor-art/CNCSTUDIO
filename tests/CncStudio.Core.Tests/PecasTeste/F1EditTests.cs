using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-F1-01 fatia b: edição do trabalho F1 pela mesma rota da tela. Trocar o Ø de uma ferramenta usada em 3 operações e apagar
/// uma operação do meio; o programa e o bruto por operação das seguintes são refeitos.
/// </summary>
public class F1EditTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static CamJob Load()
    {
        JobLoadResult loaded = CamJobJson.FromJson(F1Part.Read(F1Part.MainName + ".casillas-job"));
        Assert.True(loaded.Ok, loaded.Error);
        CamJob job = loaded.Job!;
        job.PartMesh = F1Part.Mesh;
        return job;
    }

    private static IReadOnlyList<ToolMove> MovesOf(JobBuild b, int i) => b.Items[i].Result!.Operation!.Moves;

    private static void NoRapidInMaterialNorGouge(CamJob job, ToolBank bank)
    {
        CamStockTimeline t = CamStockTimeline.Compute(job, null, bank);
        Assert.Null(t.Problem);
        Assert.Empty(t.RapidNotes);
        CamStockCompareResult end = CamStockCompare.Create(t, job, F1Part.Mesh, out string? problem)!.After(job.Operations.Count - 1)!;
        Assert.Null(problem);
        Assert.False(end.HasGouge, $"gouge de {end.GougeVolume:0.###} mm³");
    }

    [Fact]
    public void Trocar_o_diametro_da_T2_refaz_as_4_operacoes_dela_e_so_elas()
    {
        CamJob job = Load();
        ToolBank bank = F1Part.Bank();
        JobBuild before = CamJobBuilder.Build(job, null, bank);
        Assert.True(before.Ok, string.Join("; ", before.Errors));
        int[] t2 = [.. job.Operations.Select((o, i) => (o, i)).Where(x => x.o.Tool.Number == 2).Select(x => x.i)];
        Assert.Equal(4, t2.Length); // CAM-DESBASTE-ENTRADAS-01: o desbaste da calota também é com ela

        // como a tela: o Ø muda numa operação e vale para todo o mesmo T; o banco passa a ter a T2 com Ø5
        BankTool five = bank.Tools.Single(t => t.Number == 2) with { Diameter = 5, Name = "Topo D5" };
        bank = bank.With(five);
        CamOperationSpec first = job.Operations[t2[0]];
        job.Operations[t2[0]] = first with { Tool = first.Tool with { Diameter = 5, Name = "Topo D5" } };
        Assert.Equal(3, job.ApplyToolGeometry(2, 5, "Topo D5"));
        Assert.All(t2, i => Assert.Equal(5, job.Operations[i].Tool.Diameter));

        JobBuild after = CamJobBuilder.Build(job, null, bank);
        Assert.True(after.Ok, string.Join("; ", after.Errors));
        Assert.Contains("(FERRAMENTA T2 TOPO D5 CORTE18 F2)", after.Program, StringComparison.Ordinal);
        for (int i = 0; i < job.Operations.Count; i++)
        {
            bool same = MovesOf(before, i).SequenceEqual(MovesOf(after, i));
            output.WriteLine($"{i + 1} {job.Operations[i].Label}: {(same ? "igual" : "refeita")}");
            Assert.Equal(!t2.Contains(i), same);
        }

        NoRapidInMaterialNorGouge(job, bank);
    }

    [Fact]
    public void Apagar_o_bolsao_do_meio_refaz_o_resto_e_acusa_o_rapido_no_furo_D20()
    {
        CamJob job = Load();
        ToolBank bank = F1Part.Bank();
        int pocket = job.Operations.FindIndex(o => o.Label == "BOLSAO ADAPTATIVO");
        int rest = job.Operations.FindIndex(o => o.Label == "RESTO BOLSAO");
        JobBuild before = CamJobBuilder.Build(job, null, bank);
        CamStockTimeline t0 = CamStockTimeline.Compute(job, null, bank);

        // como a tela (Remover): a operação sai da lista e as seguintes sobem uma posição
        job.Operations.RemoveAt(pocket);
        rest--;
        JobBuild after = CamJobBuilder.Build(job, null, bank);
        Assert.True(after.Ok, string.Join("; ", after.Errors));
        CamStockTimeline t1 = CamStockTimeline.Compute(job, null, bank);
        Assert.Null(t1.Problem);

        // o resto agora tira o que o bolsão tirava (menos o que o desbaste 3D, que varre o bruto inteiro, já levou): percurso mais longo e
        // mais material removido
        double removedBefore = t0.States[rest + 1].RemovedVolume, removedAfter = t1.States[rest].RemovedVolume;
        output.WriteLine($"resto: {MovesOf(before, rest + 1).Count} → {MovesOf(after, rest).Count} movimentos; {removedBefore:0} → {removedAfter:0} mm³");
        Assert.True(MovesOf(after, rest).Count > MovesOf(before, rest + 1).Count);
        Assert.True(removedAfter > removedBefore + 1_000);

        // o bruto das seguintes foi refeito: o furo Ø20 (que vinha depois do bolsão) agora desce em rápido no material
        int hole = job.Operations.FindIndex(o => o.Label == "FURO D20 HELICE");
        string note = Assert.Single(t1.RapidNotes);
        output.WriteLine(note);
        Assert.StartsWith($"Operação {hole + 1}:", note, StringComparison.Ordinal);
        Assert.Empty(t0.RapidNotes);
    }
}
