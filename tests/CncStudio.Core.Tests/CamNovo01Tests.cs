using CncStudio.Core.Cam;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-NOVO-01: o trabalho só conta como alterado quando o texto difere do último abrir, salvar ou novo.</summary>
public sealed class CamNovo01Tests
{
    [Fact]
    public void Sem_marca_nao_ha_alteracao()
    {
        var saved = new JobSavedText();
        Assert.False(saved.IsChanged("{}"));
    }

    [Fact]
    public void Mesmo_texto_nao_e_alteracao_e_texto_diferente_e()
    {
        var job = new CamJob { Name = "TRABALHO" };
        var saved = new JobSavedText();
        saved.Mark(CamJobJson.ToJson(job));
        Assert.False(saved.IsChanged(CamJobJson.ToJson(job)));

        job.Name = "OUTRO";
        Assert.True(saved.IsChanged(CamJobJson.ToJson(job)));

        // salvou: volta a "sem alteração"
        saved.Mark(CamJobJson.ToJson(job));
        Assert.False(saved.IsChanged(CamJobJson.ToJson(job)));
    }

    [Fact]
    public void Trabalho_novo_de_torno_comparado_com_ele_mesmo_nao_muda()
    {
        var saved = new JobSavedText();
        saved.Mark(LatheJobJson.ToJson(LatheJob.Blank("TORNO")));
        Assert.False(saved.IsChanged(LatheJobJson.ToJson(LatheJob.Blank("TORNO"))));
    }

    [Theory]
    [InlineData("F1")]
    [InlineData("T1")]
    public void Peca_teste_aberta_e_regravada_da_o_mesmo_texto(string part)
    {
        // abrir e salvar sem mexer não pode virar "alterado": o texto regravado é igual ao do arquivo lido
        string file = part == "F1" ? F1Part.Read("F1.casillas-job") : T1Part.Read("T1.casillas-job");
        string again = part == "F1" ? CamJobJson.ToJson(CamJobJson.FromJson(file).Job!) : LatheJobJson.ToJson(LatheJobJson.FromJson(file).Job!);
        string twice = part == "F1" ? CamJobJson.ToJson(CamJobJson.FromJson(again).Job!) : LatheJobJson.ToJson(LatheJobJson.FromJson(again).Job!);
        var saved = new JobSavedText();
        saved.Mark(again);
        Assert.False(saved.IsChanged(twice));
    }

    [Fact]
    public void Pergunta_diz_o_nome_e_a_acao()
    {
        Assert.Contains("\"CASILLAS F1\"", JobSavedText.Question("CASILLAS F1", opening: false), StringComparison.Ordinal);
        Assert.EndsWith("começar um trabalho novo?", JobSavedText.Question("X", opening: false), StringComparison.Ordinal);
        Assert.EndsWith("abrir outro trabalho?", JobSavedText.Question("X", opening: true), StringComparison.Ordinal);
        Assert.Equal("trabalho do CAM \"T1\"", JobSavedText.ExitName("T1"));
    }
}
