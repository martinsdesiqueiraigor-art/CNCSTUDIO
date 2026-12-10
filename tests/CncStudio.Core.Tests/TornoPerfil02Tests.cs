using System.Text.Json.Nodes;
using CncStudio.Core.Cam;
using CncStudio.Core.Setup;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-PERFIL-02 F1: bruto maciço ou tubo e a fixação com frente da castanha e folga mínima.</summary>
public class TornoPerfil02Tests
{
    private static LatheJob T1() => LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;

    private static LatheJobStock Tube(double? inner) => new(50, 90, 1) { Tube = true, InnerDiameter = inner };

    [Fact]
    public void Tubo_sem_O_interno_fica_incompleto_e_nao_gera()
    {
        LatheJob job = T1();
        job.Stock = Tube(null);
        Assert.Equal("Bruto incompleto: falta Ø interno", LatheJobInfo.StockProblem(job.Stock));
        Assert.Null(CamHandoff.LatheStockInProgram(job));
    }

    [Theory]
    [InlineData(50.0, "menor que o Ø externo")]
    [InlineData(60.0, "menor que o Ø externo")]
    [InlineData(0.0, "maior que zero")]
    public void O_interno_invalido_tem_motivo(double inner, string reason)
    {
        Assert.Contains(reason, Tube(inner).Validate(), StringComparison.Ordinal);
        Assert.StartsWith("Bruto inválido", LatheJobInfo.StockProblem(Tube(inner)), StringComparison.Ordinal);
    }

    [Fact]
    public void Macico_com_O_interno_guardado_nao_grava_nem_trava()
    {
        var solid = new LatheJobStock(50, 90, 1) { Tube = false, InnerDiameter = 60 };
        Assert.Null(solid.Validate());
        Assert.Null(LatheJobInfo.StockProblem(solid));
        LatheJob job = T1();
        job.Stock = solid;
        JsonObject stock = JsonNode.Parse(LatheJobJson.ToJson(job))!["stock"]!.AsObject();
        Assert.Null(stock["tube"]);
        Assert.Null(stock["innerDiameter"]);
    }

    [Fact]
    public void Tubo_e_fixacao_vao_e_voltam_do_arquivo()
    {
        LatheJob job = T1();
        job.Stock = Tube(20);
        job.Fixation = new LatheFixation(LatheFixationKind.HardJaws, 50, 13) { ChuckFrontZ = -76, MinClearance = 2 };
        string text = LatheJobJson.ToJson(job);
        JsonObject root = JsonNode.Parse(text)!.AsObject();
        Assert.True((bool)root["stock"]!["tube"]!);
        Assert.Equal(20, (double)root["stock"]!["innerDiameter"]!);
        Assert.Equal(-76, (double)root["fixation"]!["chuckFrontZ"]!);
        Assert.Equal(2, (double)root["fixation"]!["minClearance"]!);
        LatheJob back = LatheJobJson.FromJson(text).Job!;
        Assert.Equal(job.Stock, back.Stock);
        Assert.Equal(job.Fixation, back.Fixation);
        Assert.Equal(text, LatheJobJson.ToJson(back));
    }

    [Fact]
    public void Fixacao_sem_frente_e_folga_nao_grava_as_chaves()
    {
        LatheJob job = T1();
        job.Fixation = new LatheFixation(LatheFixationKind.Jaws, 50);
        JsonObject fx = JsonNode.Parse(LatheJobJson.ToJson(job))!["fixation"]!.AsObject();
        Assert.Null(fx["chuckFrontZ"]);
        Assert.Null(fx["minClearance"]);
    }

    [Fact]
    public void Folga_negativa_e_invalida_e_titulo_mostra_frente_e_folga()
    {
        Assert.Contains("folga mínima", new LatheFixation(LatheFixationKind.Jaws) { MinClearance = -1 }.Validate(), StringComparison.Ordinal);
        Assert.Null(new LatheFixation(LatheFixationKind.Jaws) { MinClearance = 0, ChuckFrontZ = -76 }.Validate());
        Assert.Equal("Fixação: castanhas · frente Z-76 · folga 2 mm",
            LatheFixation.Title(new LatheFixation(LatheFixationKind.Jaws) { ChuckFrontZ = -76, MinClearance = 2 }));
    }

    [Fact]
    public void Faceamento_e_interno_novos_nascem_do_tubo()
    {
        LatheOperationSpec face = LatheJobInfo.NewBlank(LatheOpKind.Facing, false, null, Tube(20));
        Assert.Equal(20, face.Facing!.InnerDiameter);
        Assert.DoesNotContain(LatheJobInfo.FacingInnerField, face.MissingFields);
        LatheOperationSpec bore = LatheJobInfo.NewBlank(LatheOpKind.Turning, true, null, Tube(20));
        Assert.Equal(20, bore.Turning!.StockDiameter);
        Assert.DoesNotContain(LatheJobInfo.PreDrillField, bore.MissingFields);

        // maciço: nada muda (o Ø interno e o pré-furo continuam por digitar)
        LatheOperationSpec solid = LatheJobInfo.NewBlank(LatheOpKind.Facing, false, null, new LatheJobStock(50, 90, 1));
        Assert.Contains(LatheJobInfo.FacingInnerField, solid.MissingFields);
    }

    [Fact]
    public void Programa_do_tubo_leva_o_comentario_e_o_Code_le_o_tubo()
    {
        LatheJob job = T1();
        job.Stock = Tube(20);
        LatheBuild build = LatheJobBuilder.Build(job, null, T1Part.Bank());
        Assert.Empty(build.Errors);
        Assert.Contains("(BRUTO D50 X D20 X 90 EM Z1)", build.Program, StringComparison.Ordinal);

        HandoffStock read = CamHandoffProgram.LatheStockAt("(BRUTO D50 X D20 X 90 EM Z1)")!;
        Assert.Equal(HandoffStockKind.Tube, read.Kind);
        Assert.Equal((50.0, 20.0, 90.0, -89.0), (read.Diameter, read.InnerDiameter, read.Height, read.Z));
        Assert.Equal(CamHandoff.LatheStockInProgram(job), read);

        var setup = new MachiningSetup();
        Assert.True(CamHandoffCode.FillStock(setup, CamHandoffProgram.Read(build.Program)!, build.Program));
        Assert.Equal(SetupStockKind.Tube, setup.Stock!.Kind);
        Assert.Equal(20, setup.Stock.InnerDiameter);
    }

    [Fact]
    public void Barra_macica_continua_com_o_comentario_de_antes()
    {
        LatheBuild build = LatheJobBuilder.Build(T1(), null, T1Part.Bank());
        Assert.Contains("(BRUTO D50 X 90 EM Z1)", build.Program, StringComparison.Ordinal);
        Assert.Equal(HandoffStockKind.Round, CamHandoffProgram.LatheStockAt("(BRUTO D50 X 90 EM Z1)")!.Kind);
    }
}
