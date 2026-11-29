using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>TESTE-T1-01 fatia b: editar o trabalho T1 muda só o que depende da edição.</summary>
public class T1EditTests
{
    // blocos do programa por operação (rótulo entre parênteses até o próximo rótulo)
    private static Dictionary<string, string> Blocks(string program)
    {
        var blocks = new Dictionary<string, string>();
        string? label = null;
        var current = new List<string>();
        string[] labels = [.. T1Part.Job().Operations.Select(o => $"({o.Label})")];
        foreach (string line in program.Replace("\r\n", "\n").Split('\n'))
        {
            if (labels.Contains(line))
            {
                if (label is not null)
                {
                    blocks[label] = string.Join("\n", current);
                }

                label = line;
                current = [];
            }
            else if (label is not null)
            {
                current.Add(line);
            }
        }

        if (label is not null)
        {
            blocks[label] = string.Join("\n", current);
        }

        return blocks;
    }

    /// <summary>
    /// Achado 2 da TESTE-T1-01, resolvido na TORNO-TNR-01 (Skip tirado, autorizado na ficha): com a compensação no computador, trocar
    /// R0,4 por R0,8 na T2 do banco e escolher a T2 de novo no acabamento (a operação guarda uma cópia da ferramenta desde a
    /// TORNO-FERR-01) muda só o acabamento.
    /// </summary>
    [Fact]
    public void Trocar_o_raio_da_ponta_da_T2_muda_so_o_acabamento()
    {
        LatheJob job = T1Part.Job();
        ToolBank bank = T1Part.Bank();
        string before = LatheJobBuilder.Build(job, null, bank).Program;
        bank = bank with { Tools = [.. bank.Tools.Select(t => t.Number == 2 ? t with { NoseRadius = 0.8 } : t)] };
        int finish = job.Operations.FindIndex(o => o.Label == "ACABAMENTO EXTERNO");
        job.Operations[finish] = ToolBankPick.ApplyLathe(job.Operations[finish], bank.Tools.Single(t => t.Number == 2));
        string after = LatheJobBuilder.Build(job, null, bank).Program;
        Dictionary<string, string> b = Blocks(before), a = Blocks(after);
        Assert.NotEqual(b["(ACABAMENTO EXTERNO)"], a["(ACABAMENTO EXTERNO)"]);
        Assert.All(b.Keys.Where(k => k != "(ACABAMENTO EXTERNO)"), k => Assert.Equal(b[k], a[k]));
    }

    [Fact]
    public void Apagar_o_canal_de_alivio_tira_so_o_canal()
    {
        LatheJob job = T1Part.Job();
        ToolBank bank = T1Part.Bank();
        Dictionary<string, string> before = Blocks(LatheJobBuilder.Build(job, null, bank).Program);
        job.Operations.RemoveAt(job.Operations.FindIndex(o => o.Label == "CANAL ALIVIO"));
        LatheBuild build = LatheJobBuilder.Build(job, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        Dictionary<string, string> after = Blocks(build.Program);
        Assert.False(after.ContainsKey("(CANAL ALIVIO)"));
        Assert.All(after.Keys, k => Assert.Equal(before[k], after[k]));
    }

    /// <summary>
    /// Achado 5 da TESTE-T1-01: sem o canal de alívio, a rosca continua indo até Z−21,5 (passa o fim da rosca, Z−20) e nada avisa que a
    /// saída da rosca ficou sem alívio. O Fusion e o Mastercam também não conferem; fica como sugestão.
    /// </summary>
    [Fact(Skip = "Achado 5 da TESTE-T1-01 (sugestão): a rosca sem canal de alívio não avisa.")]
    public void Rosca_sem_canal_de_alivio_avisa()
    {
        LatheJob job = T1Part.Job();
        job.Operations.RemoveAt(job.Operations.FindIndex(o => o.Label == "CANAL ALIVIO"));
        LatheBuild build = LatheJobBuilder.Build(job, null, T1Part.Bank());
        Assert.Contains(build.Warnings, w => w.Contains("alívio", StringComparison.OrdinalIgnoreCase));
    }
}
