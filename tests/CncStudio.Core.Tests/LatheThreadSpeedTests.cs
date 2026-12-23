using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-ROSCA-ROTACAO-01: na rosca vale só a rotação da rosca (G97); a velocidade de corte e a rotação fixa da ferramenta não entram.</summary>
public class LatheThreadSpeedTests
{
    private static LatheOperationSpec Thread(LatheTool tool, double rpm) =>
        LatheJobInfo.NewOperation(LatheOpKind.Threading, false, tool) is var s ? s with { Thread = s.Thread! with { Rpm = rpm } } : null!;

    private static LatheJob Job(LatheOperationSpec s)
    {
        var job = new LatheJob();
        job.Operations.Add(s);
        return job;
    }

    [Fact]
    public void Rotacao_da_ferramenta_nao_muda_o_programa_da_rosca()
    {
        string a = LatheJobBuilder.Build(Job(Thread(new LatheTool(4, "", 200, 3000, 0), 800))).Program;
        string b = LatheJobBuilder.Build(Job(Thread(new LatheTool(4, "", 200, 3000, 750), 800))).Program;
        Assert.Contains("G97 S800", a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Rosca_nova_nao_pede_velocidade_de_corte_e_gera_sem_ela()
    {
        LatheOperationSpec s = LatheJobInfo.NewBlank(LatheOpKind.Threading, false);
        Assert.DoesNotContain(LatheJobInfo.SurfaceSpeedField, s.MissingFields);
        Assert.DoesNotContain(LatheJobInfo.FixedRpmField, s.MissingFields);
        Assert.DoesNotContain(LatheJobInfo.MaxRpmField, s.MissingFields);
        Assert.Contains(LatheJobSequence.ThreadRpmField, s.MissingFields);

        LatheBuild build = LatheJobBuilder.Build(Job(Thread(new LatheTool(4, "", 0, 0, 0), 700)));
        Assert.True(build.Ok, build.Items[0].Error);
        Assert.Contains("G97 S700", build.Program);
    }

    [Fact]
    public void Limite_do_fuso_confere_a_rotacao_da_rosca()
    {
        LatheJob job = Job(Thread(new LatheTool(4, "", 200, 1000, 0), 1500));
        Assert.Equal([0], LatheJobInfo.OverSpindle(job, 1200));
        Assert.Empty(LatheJobInfo.OverSpindle(Job(Thread(new LatheTool(4, "", 200, 3000, 2000), 800)), 1200));
        Assert.Equal("T4 · 1500 rpm", Assert.Single(LatheJobInfo.ToolLines(job)));
        Assert.Equal(1500, Assert.Single(LatheJobBuilder.ProgramTools(job)).Rpm);
    }

    [Fact]
    public void Rosca_salva_antes_com_campo_que_nao_vale_mais_abre_sem_pendencia()
    {
        LatheOperationSpec s = Thread(new LatheTool(4, "", 200, 3000, 0), 800) with { MissingFields = [LatheJobInfo.SurfaceSpeedField, LatheJobInfo.MaxRpmField, LatheJobInfo.FixedRpmField, "Passo"] };
        LatheJob back = LatheJobJson.FromJson(LatheJobJson.ToJson(Job(s))).Job!;
        Assert.Equal(["Passo"], back.Operations[0].MissingFields);
    }

    [Fact]
    public void Operacao_nova_depois_da_rosca_sem_velocidade_pede_a_velocidade_de_corte()
    {
        LatheOperationSpec s = LatheJobInfo.NewBlank(LatheOpKind.Facing, false, new LatheTool(4, "", 0, 0, 0));
        Assert.Contains(LatheJobInfo.MaxRpmField, s.MissingFields);
        Assert.Contains(LatheJobInfo.SurfaceSpeedField, s.MissingFields);
        Assert.DoesNotContain(LatheJobInfo.SurfaceSpeedField, LatheJobInfo.NewBlank(LatheOpKind.Facing, false, new LatheTool(4, "", 200, 3000, 0)).MissingFields);
    }
}
