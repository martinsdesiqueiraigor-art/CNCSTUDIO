using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-VINCULOS-01 S1: ordem do rápido na aproximação e na saída.</summary>
public class TornoVinculos01OrderTests
{
    private static LatheJob T1() => LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;

    private static string Program(LatheJob job)
    {
        LatheBuild build = LatheJobBuilder.Build(job);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        return build.Program;
    }

    private static LatheJob With(LatheJob job, Func<LatheOperationSpec, LatheOperationSpec> change)
    {
        for (int i = 0; i < job.Operations.Count; i++)
        {
            job.Operations[i] = change(job.Operations[i]);
        }

        return job;
    }

    [Fact]
    public void Ordem_escolhida_grava_e_volta_no_arquivo()
    {
        Assert.DoesNotContain("Order", LatheJobJson.ToJson(T1()));
        LatheJob job = With(T1(), s => s with { ApproachOrder = LatheRapidOrder.XThenZ, ExitOrder = LatheRapidOrder.ZThenX });
        LatheOperationSpec read = LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job!.Operations[0];
        Assert.Equal((LatheRapidOrder.XThenZ, LatheRapidOrder.ZThenX), (read.ApproachOrder, read.ExitOrder));
    }

    [Fact]
    public void Saida_separa_os_eixos_na_volta_ao_ponto_seguro()
    {
        string[] lines = Program(With(T1(), s => s with { ExitOrder = LatheRapidOrder.ZThenX })).Split('\n');
        int z = Array.FindIndex(lines, l => l == "G00 Z50.");
        Assert.True(z >= 0);
        Assert.Equal("G00 X80.", lines[z + 1]);
    }

    [Fact]
    public void Aproximacao_separa_so_o_primeiro_rapido_da_operacao()
    {
        string before = Program(T1());
        string after = Program(With(T1(), s => s with { ApproachOrder = LatheRapidOrder.XThenZ }));
        int added = after.Split('\n').Length - before.Split('\n').Length;
        Assert.InRange(added, 1, T1().Operations.Count(o => o.AllowsRapidOrder));
    }

    [Fact]
    public void Canal_e_sangramento_nao_mudam_de_ordem()
    {
        LatheJob job = With(T1(), s => s.AllowsRapidOrder ? s : s with { ApproachOrder = LatheRapidOrder.XThenZ, ExitOrder = LatheRapidOrder.XThenZ });
        Assert.Equal(Program(T1()), Program(job));
    }
}
