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
    public void T1_com_a_ordem_escolhida_continua_sem_rapido_no_material()
    {
        string program = Program(With(T1(), s => s with { ApproachOrder = LatheRapidOrder.XThenZ, ExitOrder = LatheRapidOrder.ZThenX }));
        Assert.Equal(LatheJobValidation.RapidsInStock(Program(T1())), LatheJobValidation.RapidsInStock(program));
    }

    [Fact]
    public void Canal_e_sangramento_nao_mudam_de_ordem()
    {
        LatheJob job = With(T1(), s => s.AllowsRapidOrder ? s : s with { ApproachOrder = LatheRapidOrder.XThenZ, ExitOrder = LatheRapidOrder.XThenZ });
        Assert.Equal(Program(T1()), Program(job));
    }
}

/// <summary>TORNO-VINCULOS-01 S2: prolongamento da entrada e da saída do perfil.</summary>
public class TornoVinculos01LeadTests
{
    private static LatheTool Tool => new(1, "T", 200, 3000, 0);

    private static LatheProfile Profile() => LatheProfile.From(
        [Segment2.Line(new(0, 10), new(-20, 10)), Segment2.Line(new(-20, 10), new(-20, 15))], out _)!;

    private static LatheCycle Cycle(TurningParams p)
    {
        LatheResult result = LatheOperations.Turning(Profile(), Tool, 50, 40, p);
        Assert.True(result.Ok, result.Error);
        return result.Operation!.Cycle!;
    }

    [Fact]
    public void Prolonga_em_linha_com_o_primeiro_e_o_ultimo_trecho()
    {
        LatheCycle cycle = Cycle(new TurningParams(30) { LeadIn = 1, LeadOut = 2 });
        Assert.Equal((1, 10), (cycle.Profile.Start.X, cycle.Profile.Start.Y));
        Assert.Equal((-20, 17), (cycle.Profile.End.X, cycle.Profile.End.Y));
        Assert.Equal(3, cycle.StartZ);
        Assert.Equal(19, cycle.StartR); // a saída passa do bruto (R15): a partida se afasta junto
    }

    [Fact]
    public void Sem_prolongamento_fica_como_antes()
    {
        LatheCycle cycle = Cycle(new TurningParams(30));
        Assert.Equal(2, cycle.Profile.Segments.Count);
        Assert.Equal((2, 17), (cycle.StartZ, cycle.StartR));
    }

    [Fact]
    public void Arco_sai_pela_tangente()
    {
        LatheProfile arc = LatheProfile.From([Segment2.Arc(new(0, 10), new(-5, 15), new(-5, 10), true)], out _)!;
        LatheProfile longer = arc.Extended(0, 3);
        Assert.Equal(-8, longer.End.X, 6);
        Assert.Equal(15, longer.End.Y, 6);
    }

    [Fact]
    public void Prolongamento_invalido_nao_gera()
    {
        Assert.False(LatheOperations.Turning(Profile(), Tool, 50, 40, new TurningParams(30) { LeadIn = -1 }).Ok);
    }

    [Fact]
    public void Grava_so_quando_informado_e_volta_igual()
    {
        LatheJob job = LatheJobJson.FromJson(PecasTeste.T1Part.Read("T1.casillas-job")).Job!;
        Assert.DoesNotContain("leadOut", LatheJobJson.ToJson(job));
        int i = job.Operations.FindIndex(o => o.Turning is not null);
        job.Operations[i] = job.Operations[i] with { Turning = job.Operations[i].Turning! with { LeadOut = 2 } };
        Assert.Equal(2, LatheJobJson.FromJson(LatheJobJson.ToJson(job)).Job!.Operations[i].Turning!.LeadOut);
    }
}
