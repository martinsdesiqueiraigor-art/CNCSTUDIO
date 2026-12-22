using CncStudio.Core.Assist;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-TORNO-01 S1: dados de corte de torno no material do Assist, vazios até o usuário preencher.</summary>
public class AssistTurningDataTests
{
    [Fact]
    public void Itens_iniciais_nao_trazem_dado_de_torno()
    {
        Assert.All(AssistLibrary.Defaults().Materials, m => Assert.True(m.Turning.IsEmpty));
    }

    [Fact]
    public void Biblioteca_sem_dado_de_torno_grava_o_arquivo_de_antes()
    {
        string json = AssistLibraryJson.ToJson(AssistLibrary.Defaults());
        Assert.DoesNotContain("turning", json);
    }

    [Fact]
    public void Dado_de_torno_vai_e_volta_no_arquivo_e_campo_vazio_continua_vazio()
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        var data = new TurningData { RoughSpeed = 250, FinishSpeed = 300, GrooveSpeed = 120, RoughFeed = 0.25, FinishFeed = 0.1, GrooveFeed = 0.05, DepthOfCut = 2, AllowanceR = 0.2 };
        lib.Materials[3] = lib.Materials[3] with { Turning = data };

        string json = AssistLibraryJson.ToJson(lib);
        AssistLoadResult back = AssistLibraryJson.FromJson(json);

        Assert.True(back.Ok, back.Error);
        Assert.Equal(data, back.Library!.Materials[3].Turning);
        Assert.Null(back.Library.Materials[3].Turning.AllowanceZ);
        Assert.True(back.Library.Materials[0].Turning.IsEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void Numero_de_torno_precisa_ser_positivo(double bad)
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        lib.Materials[0] = lib.Materials[0] with { Turning = new TurningData { RoughSpeed = bad } };
        Assert.Contains(lib.Validate(), e => e.Contains("Aço 1020") && e.Contains("torno"));
    }

    [Fact]
    public void Sobremetal_zero_vale()
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        lib.Materials[0] = lib.Materials[0] with { Turning = new TurningData { AllowanceR = 0, AllowanceZ = 0 } };
        Assert.Empty(lib.Validate());
    }

    [Fact]
    public void Numero_de_torno_com_texto_no_arquivo_e_recusado()
    {
        AssistLibrary lib = AssistLibrary.Defaults();
        lib.Materials[0] = lib.Materials[0] with { Turning = new TurningData { RoughSpeed = 250 } };
        string json = AssistLibraryJson.ToJson(lib).Replace("\"roughSpeed\": 250", "\"roughSpeed\": \"abc\"");
        Assert.False(AssistLibraryJson.FromJson(json).Ok);
    }
}
