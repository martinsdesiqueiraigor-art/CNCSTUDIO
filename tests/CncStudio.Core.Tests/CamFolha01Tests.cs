using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-FOLHA-01 S1: folha de setup da fresa.</summary>
public class CamFolha01MillTests
{
    private static CamJob F1() => CamJobJson.FromJson(F1Part.Read("F1.casillas-job")).Job!;

    private static ToolBank Bank() => ToolBankJson.Parse(F1Part.Read("F1.casillas-ferramentas")).Bank!;

    private static string Sheet(CamJob job, ToolBank? bank, Dictionary<int, TimeSpan?>? times = null) =>
        CamSetupSheet.Mill(job, bank, null, times ?? [], [new LatheCheckItem(LatheCheckState.Warning, "Aviso de teste")], new DateTime(2026, 12, 22, 9, 0, 0));

    [Fact]
    public void F1_leva_ferramentas_com_T_e_F_as_13_operacoes_e_os_avisos()
    {
        string html = Sheet(F1(), Bank());
        Assert.Contains("<td>T1</td><td>F1</td><td>Topo D16</td><td>16</td><td>45</td><td class=\"na\">não informado</td>", html);
        Assert.Contains("<td>13</td><td>FUROS D6.8 M8</td><td>T4</td>", html);
        Assert.Contains("<td>Morsa · Morsa, peça 2 mm acima do mordente</td>", html);
        Assert.Contains("<td>124 × 94 × 42 mm · em X-62 Y-47 Z-40</td>", html);
        Assert.Contains("! Aviso de teste", html);
        Assert.Contains("<svg", html);
    }

    [Fact]
    public void Operacao_desligada_nao_entra_e_texto_sai_escapado()
    {
        CamJob job = F1();
        job.Name = "<peça>";
        job.Operations[12] = job.Operations[12] with { Enabled = false };
        string html = Sheet(job, Bank());
        Assert.DoesNotContain("FUROS D6.8 M8", html);
        Assert.Contains("&lt;peça&gt;", html);
        Assert.DoesNotContain("<peça>", html);
    }

    [Fact]
    public void Tempo_parcial_e_dito_e_sem_tempo_nao_vira_zero()
    {
        string html = Sheet(F1(), null, new() { [0] = TimeSpan.FromSeconds(70) });
        Assert.Contains("≈ 1 min 10 s (parcial", html);
        Assert.Contains("<td>sem tempo</td>", html);
    }
}

/// <summary>CAM-FOLHA-01 S2: folha de setup do torno.</summary>
public class CamFolha01LatheTests
{
    [Fact]
    public void T1_leva_ferramentas_operacoes_fixacao_e_desenho()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        string html = CamSetupSheet.Lathe(job, "Torno de teste", new Dictionary<int, TimeSpan?>(), [], new DateTime(2026, 12, 22));
        Assert.Contains("<td>Torno de teste</td>", html);
        Assert.Contains("<th>Pastilha</th>", html);
        Assert.Contains("<td>Ø50 × 90 mm · face em Z1</td>", html);
        Assert.Contains("<td>10</td>", html);
        Assert.Contains("castanha", html);
        Assert.Contains("<svg", html);
        Assert.Contains("sem tempo", html);
    }

    [Fact]
    public void Operacao_desligada_nao_entra()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        job.Operations[0] = job.Operations[0] with { Label = "SOME DAQUI", Enabled = false };
        Assert.DoesNotContain("SOME DAQUI", CamSetupSheet.Lathe(job, null, new Dictionary<int, TimeSpan?>(), [], new DateTime(2026, 12, 22)));
    }
}
