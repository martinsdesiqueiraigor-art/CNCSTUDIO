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

/// <summary>TORNO-PERFIL-02 F2: Validar trabalho (com G00 no material), Sequência e cotas.</summary>
public class TornoPerfil02ValidarTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static LatheJob T1(double? clearance = 2, double? stickOut = null)
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        job.Fixation = new LatheFixation(LatheFixationKind.Jaws, 50, 13, stickOut) { ChuckFrontZ = -76, MinClearance = clearance };
        return job;
    }

    private IReadOnlyList<LatheCheckItem> Check(LatheJob job, IReadOnlyList<int>? rapids = null)
    {
        IReadOnlyList<LatheCheckItem> items = LatheJobValidation.Check(job, null, T1Part.Bank(), rapids ?? []);
        foreach (LatheCheckItem i in items)
        {
            output.WriteLine($"{i.State}: {i.Text}");
        }

        return items;
    }

    [Fact]
    public void T1_com_castanha_mostra_o_corte_a_3_mm()
    {
        IReadOnlyList<LatheCheckItem> items = Check(T1());
        LatheCheckItem gap = Assert.Single(items, i => i.Text.StartsWith("Corte vai até", StringComparison.Ordinal));
        Assert.Equal(LatheCheckState.Ok, gap.State);
        Assert.StartsWith("Corte vai até Z-73: 3 mm da castanha (op. 10", gap.Text, StringComparison.Ordinal);
        Assert.Equal(9, gap.Operation);
        Assert.DoesNotContain(items, i => i.State == LatheCheckState.Error);
    }

    [Fact]
    public void Folga_maior_que_a_distancia_vira_aviso_e_nao_trava()
    {
        LatheJob job = T1(clearance: 5);
        LatheCheckItem gap = Assert.Single(Check(job), i => i.Text.StartsWith("Corte vai até", StringComparison.Ordinal));
        Assert.Equal(LatheCheckState.Warning, gap.State);
        Assert.Contains("folga mínima 5 mm", gap.Text, StringComparison.Ordinal);
        Assert.Empty(LatheJobBuilder.Build(job, null, T1Part.Bank()).Errors);
    }

    [Fact]
    public void Folga_vazia_avisa_e_sem_frente_a_linha_some()
    {
        Assert.Contains(Check(T1(clearance: null)), i => i.State == LatheCheckState.Warning && i.Text.StartsWith("Folga não verificada", StringComparison.Ordinal));
        LatheJob noFront = T1();
        noFront.Fixation = noFront.Fixation! with { ChuckFrontZ = null };
        Assert.DoesNotContain(Check(noFront), i => i.Text.Contains("castanha", StringComparison.Ordinal) || i.Text.StartsWith("Folga", StringComparison.Ordinal));
    }

    [Fact]
    public void Balanco_confere_com_a_frente_da_castanha()
    {
        Assert.Contains(Check(T1(stickOut: 77)), i => i.State == LatheCheckState.Ok && i.Text.StartsWith("Balanço confere", StringComparison.Ordinal));
        Assert.Contains(Check(T1(stickOut: 95)), i => i.State == LatheCheckState.Warning && i.Text.Contains("daria 77 mm", StringComparison.Ordinal));
    }

    [Fact]
    public void Fixacao_vazia_e_aviso_nunca_erro()
    {
        LatheJob job = T1();
        job.Fixation = null;
        Assert.Contains(Check(job), i => i.State == LatheCheckState.Warning && i.Text == "Fixação não informada" && i.Target == "fixation");
    }

    [Fact]
    public void Operacao_incompleta_leva_ao_campo()
    {
        LatheJob job = T1();
        job.Operations[2] = LatheJobSequence.WithFeed(job.Operations[2], null, finish: true);
        LatheCheckItem item = Assert.Single(Check(job), i => i.Operation == 2 && i.Target == "op" && i.Text.Contains("Falta", StringComparison.Ordinal));
        Assert.Equal("Op. 3: Falta Avanço do acabamento", item.Text);
    }

    [Fact]
    public void G00_no_material_vem_da_simulacao_do_programa()
    {
        LatheJob job = T1();
        LatheBuild build = LatheJobBuilder.Build(job, null, T1Part.Bank());
        IReadOnlyList<int>? rapids = LatheJobValidation.RapidsInStock(build.Program);
        Assert.NotNull(rapids);
        Assert.Empty(rapids);
        Assert.Contains(Check(job, rapids), i => i.State == LatheCheckState.Ok && i.Text == "G00 no material: nenhum (simulação)");
        Assert.Contains(LatheJobValidation.Check(job, null, null, null), i => i.Text.StartsWith("G00 no material: não simulado", StringComparison.Ordinal));
        Assert.Contains(Check(job, [162, 170]), i => i.State == LatheCheckState.Warning && i.Text == "G00 no material: 2 (linhas 162, 170)");

        // o mesmo resultado do teste da T1 pelo arquivo (Avisos01Tests): o programa gravado também não tem G00 no material
        Assert.Empty(LatheJobValidation.RapidsInStock(T1Part.Read("T1.nc"))!);
        Assert.Null(LatheJobValidation.RapidsInStock("O1\nG00 X50. Z2.\nM30\n"));
    }

    [Fact]
    public void G00_no_material_acha_o_rapido_que_entra_na_barra()
    {
        LatheJob job = T1();
        string program = LatheJobBuilder.Build(job, null, T1Part.Bank()).Program;
        // um G00 que atravessa a barra de Ø50 na face (Z−10) logo depois do faceamento
        int at = program.IndexOf("(DESBASTE EXTERNO)", StringComparison.Ordinal);
        string bad = program[..at] + "G00 X20. Z-10.\n" + program[at..];
        IReadOnlyList<int> rapids = LatheJobValidation.RapidsInStock(bad)!;
        output.WriteLine(string.Join(", ", rapids));
        Assert.NotEmpty(rapids);
    }

    [Fact]
    public void Validar_T1_e_tudo_certo()
    {
        LatheJob job = T1();
        IReadOnlyList<int>? rapids = LatheJobValidation.RapidsInStock(LatheJobBuilder.Build(job, null, T1Part.Bank()).Program);
        IReadOnlyList<LatheCheckItem> items = LatheJobValidation.Check(job, 4000, T1Part.Bank(), rapids);
        foreach (LatheCheckItem i in items)
        {
            output.WriteLine($"{i.State}: {i.Text}");
        }

        Assert.All(items, i => Assert.Equal(LatheCheckState.Ok, i.State));
        Assert.StartsWith("Tudo certo", LatheJobValidation.Summary(items), StringComparison.Ordinal);
    }

    [Fact]
    public void T1_salva_traz_castanha_frente_Z76_e_folga_2()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!; // o arquivo, sem a fixação do auxiliar T1()
        Assert.Equal(new LatheFixation(LatheFixationKind.Jaws, 50, 13, 77) { ChuckFrontZ = -76, MinClearance = 2 }, job.Fixation);
        IReadOnlyList<LatheCheckItem> items = LatheJobValidation.Check(job, 4000, T1Part.Bank(), []);
        Assert.Contains(items, i => i is { State: LatheCheckState.Ok, Text: "Balanço confere com a frente da castanha" });
        Assert.Contains(items, i => i.State == LatheCheckState.Ok && i.Text.StartsWith("Corte vai até Z-73: 3 mm da castanha", StringComparison.Ordinal));
    }

    [Fact]
    public void Sequencia_da_T1_tem_10_linhas_e_edita_e_esvazia()
    {
        LatheJob job = T1();
        IReadOnlyList<LatheSequenceRow> rows = LatheJobSequence.Rows(job);
        foreach (LatheSequenceRow r in rows)
        {
            output.WriteLine($"{r.Index + 1} {r.Operation} {r.Tool} v={r.Speed} rpm={r.SpeedIsRpm} f={r.Feed}/{r.FinishFeed} p={r.Pitch} {r.StateText}");
        }

        Assert.Equal(10, rows.Count);
        Assert.Equal("10 operações · 10 prontas", LatheJobSequence.Summary(rows));
        Assert.True(rows[^1].IsParting);
        Assert.Equal("Pronta · sempre a última", rows[^1].StateText);

        // Vc nova, depois esvaziar o avanço do acabamento
        LatheOperationSpec op = LatheJobSequence.WithSpeed(job.Operations[2], 250);
        Assert.Equal(250, LatheJobSequence.Rows(Replace(job, 2, op))[2].Speed);
        op = LatheJobSequence.WithFeed(op, null, finish: true);
        LatheSequenceRow row = LatheJobSequence.Rows(Replace(job, 2, op))[2];
        Assert.Null(row.FinishFeed);
        Assert.Equal(LatheSequenceState.Incomplete, row.State);
        Assert.Equal("Incompleta: Falta Avanço do acabamento", row.StateText);
        Assert.Equal("10 operações · 9 prontas · 1 incompleta", LatheJobSequence.Summary(LatheJobSequence.Rows(job)));

        // digitar de novo volta a Pronta
        op = LatheJobSequence.WithFeed(op, 0.12, finish: true);
        Assert.Equal(LatheSequenceState.Ready, LatheJobSequence.Rows(Replace(job, 2, op))[2].State);
        Assert.Throws<ArgumentOutOfRangeException>(() => LatheJobSequence.WithFeed(op, 0));
    }

    [Fact]
    public void Rosca_mostra_o_passo_e_o_avanco_nao_muda()
    {
        LatheJob job = T1();
        int i = job.Operations.FindIndex(o => o.Kind == LatheOpKind.Threading);
        LatheSequenceRow row = LatheJobSequence.Rows(job)[i];
        Assert.NotNull(row.Pitch);
        Assert.True(row.SpeedIsRpm);
        Assert.Equal(job.Operations[i], LatheJobSequence.WithFeed(job.Operations[i], 0.5));
    }

    [Fact]
    public void Arrastar_respeita_o_sangramento_por_ultimo()
    {
        LatheJob job = T1();
        Assert.False(job.TryMoveOperation(9, 3, out string? error));
        Assert.Equal(LatheParting.LastOperation, error);
        Assert.False(job.TryMoveOperation(2, 9, out error));
        Assert.Equal(LatheOpKind.Parting, job.Operations[9].Kind);
        LatheOperationSpec third = job.Operations[2];
        Assert.True(job.TryMoveOperation(2, 5, out error));
        Assert.Null(error);
        Assert.Same(third, job.Operations[5]);
    }

    [Fact]
    public void Cotas_da_T1()
    {
        LatheSetupDims d = LatheSetupDims.Of(T1());
        Assert.Equal((70.0, 90.0, 1.0, 46.0, 50.0), (d.PartLength!.Value, d.StockLength!.Value, d.FaceExtra!.Value, d.MaxDiameter!.Value, d.StockDiameter!.Value));
        LatheJob empty = new();
        Assert.Equal(new LatheSetupDims(null, null, null, null, null), LatheSetupDims.Of(empty));
    }

    private static LatheJob Replace(LatheJob job, int i, LatheOperationSpec spec)
    {
        job.Operations[i] = spec;
        return job;
    }
}
