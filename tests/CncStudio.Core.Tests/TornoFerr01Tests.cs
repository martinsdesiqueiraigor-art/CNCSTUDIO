using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>
/// TORNO-FERR-01: a ferramenta de torno leva tipo, código ISO, raio, largura, Ø, lado, referência, suporte, ângulo de posição e
/// corretor do banco até o trabalho (cópia), o cabeçalho do programa e o pacote do Code.
/// </summary>
public class TornoFerr01Tests
{
    private static BankTool T2() => new(2)
    {
        Name = "Acabamento", Type = BankToolType.TurnExternal, IsoCode = "VNMG 160404", NoseRadius = 0.4,
        Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "MVJNR 2525M16", LeadAngle = 93,
    };

    private static ToolBank Bank(params BankTool[] tools) => new("torno", "Torno", ToolBankMachine.Lathe) { Tools = tools };

    private static LatheJob Job(LatheTool tool)
    {
        var job = new LatheJob { Name = "PECA" };
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Facing, false, tool));
        return job;
    }

    // ── banco ──

    [Fact]
    public void Banco_grava_e_le_os_campos_novos()
    {
        ToolBank bank = Bank(T2() with { Offset = 12 }, new BankTool(3) { Type = BankToolType.PartExternal, InsertWidth = 3, Reference = LatheToolReference.FrontEdge });
        string json = ToolBankJson.ToJson(bank);
        Assert.Contains("\"hand\": \"direita\"", json);
        Assert.Contains("\"reference\": \"ponta-teorica\"", json);
        ToolBank back = ToolBankJson.Parse(json).Bank!;
        Assert.Equal(bank.Tools, back.Tools);
        Assert.Equal(json, ToolBankJson.ToJson(back));
    }

    [Fact]
    public void Ferramenta_nova_e_banco_antigo_ficam_sem_os_campos_novos()
    {
        var fresh = new BankTool(5);
        Assert.Null(fresh.Hand);
        Assert.Null(fresh.Reference);
        Assert.Null(fresh.HolderCode);
        Assert.Null(fresh.LeadAngle);
        Assert.Null(fresh.Offset);

        ToolBank old = Bank(new BankTool(1) { Name = "Desbaste", Type = BankToolType.TurnExternal, NoseRadius = 0.8 });
        string json = ToolBankJson.ToJson(old);
        Assert.DoesNotContain("hand", json);
        Assert.DoesNotContain("offset", json);
        Assert.Equal(json, ToolBankJson.ToJson(ToolBankJson.Parse(json).Bank!));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(100, null)]
    [InlineData(null, 180.0)]
    [InlineData(null, 0.0)]
    public void Corretor_e_angulo_de_posicao_fora_da_faixa_sao_recusados(int? offset, double? lead)
    {
        Assert.NotNull(ToolBank.ToolError(ToolBankMachine.Lathe, new BankTool(1) { Offset = offset, LeadAngle = lead }));
    }

    [Fact]
    public void Referencia_vale_para_o_tipo_e_os_campos_sao_so_do_torno()
    {
        Assert.Null(ToolBank.ToolError(ToolBankMachine.Lathe, T2() with { Offset = 99 }));
        Assert.NotNull(ToolBank.ToolError(ToolBankMachine.Lathe, T2() with { Reference = LatheToolReference.FrontEdge }));
        Assert.NotNull(ToolBank.ToolError(ToolBankMachine.Lathe, new BankTool(3) { Type = BankToolType.PartExternal, Reference = LatheToolReference.NoseCenter }));
        Assert.Null(ToolBank.ToolError(ToolBankMachine.Lathe, new BankTool(3) { Reference = LatheToolReference.BackEdge }));
        Assert.NotNull(ToolBank.ToolError(ToolBankMachine.Mill, new BankTool(1) { Type = BankToolType.EndMill, Diameter = 10, Hand = LatheToolHand.Left }));
        Assert.NotNull(ToolBank.ToolError(ToolBankMachine.Mill, new BankTool(1) { Offset = 3 }));
    }

    // ── trabalho ──

    [Fact]
    public void Escolher_do_banco_copia_tudo_e_vazio_continua_vazio()
    {
        LatheOperationSpec s = LatheJobInfo.NewOperation(LatheOpKind.Facing, false);
        s = ToolBankPick.ApplyLathe(s, T2() with { Offset = 12 });
        LatheTool t = s.Tool;
        Assert.Equal((2, BankToolType.TurnExternal, "VNMG 160404", 0.4), (t.Number, t.Type!.Value, t.IsoCode, t.NoseRadius!.Value));
        Assert.Equal((LatheToolHand.Right, LatheToolReference.TheoreticalTip, "MVJNR 2525M16", 93.0, 12), (t.Hand!.Value, t.Reference!.Value, t.HolderCode, t.LeadAngle!.Value, t.Offset!.Value));

        // escolher outra sem os dados: o que vinha da anterior não fica (nada suposto)
        s = ToolBankPick.ApplyLathe(s, new BankTool(3) { Type = BankToolType.PartExternal, InsertWidth = 3 });
        Assert.Equal((3, 3.0), (s.Tool.Number, s.Tool.InsertWidth!.Value));
        Assert.Null(s.Tool.NoseRadius);
        Assert.Null(s.Tool.Hand);
        Assert.Null(s.Tool.Offset);
    }

    [Fact]
    public void Trabalho_grava_e_le_a_copia_e_o_antigo_grava_igual()
    {
        LatheJob job = Job(ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), T2() with { Offset = 12 }).Tool);
        string json = LatheJobJson.ToJson(job);
        Assert.Contains("\"holderCode\": \"MVJNR 2525M16\"", json);
        LatheJob back = LatheJobJson.FromJson(json).Job!;
        Assert.Equal(job.Operations[0].Tool, back.Operations[0].Tool);
        Assert.Equal(json, LatheJobJson.ToJson(back));

        string old = LatheJobJson.ToJson(Job(new LatheTool(2, "Ferr")));
        Assert.DoesNotContain("noseRadius", old);
        Assert.Equal(old, LatheJobJson.ToJson(LatheJobJson.FromJson(old).Job!));
        Assert.False(LatheJobJson.FromJson(json.Replace("\"offset\": 12", "\"offset\": 0")).Ok);
    }

    [Fact]
    public void Mudar_o_banco_depois_nao_muda_o_trabalho_e_escolher_de_novo_atualiza()
    {
        ToolBank bank = Bank(T2());
        LatheJob job = Job(ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), bank.Tools[0]).Tool);
        string before = LatheJobBuilder.Build(job).Program;
        Assert.Contains(" R0.4 ", before);

        ToolBank changed = bank.With(T2() with { NoseRadius = 0.8 });
        Assert.Equal(before, LatheJobBuilder.Build(job, null, changed).Program);
        Assert.Equal(0.4, CamHandoff.CreateLathe(job, before, null, changed).Tools[0].NoseRadius);

        job.Operations[0] = ToolBankPick.ApplyLathe(job.Operations[0], changed.Tools[0]);
        Assert.Contains(" R0.8 ", LatheJobBuilder.Build(job).Program);
    }

    // ── corretor ──

    [Theory]
    [InlineData(CamDialect.Fanuc, 12, "T0212 (Acabamento)")]
    [InlineData(CamDialect.Fanuc, null, "T0202 (Acabamento)")]
    [InlineData(CamDialect.Siemens, 12, "T2 D12 ; Acabamento")]
    [InlineData(CamDialect.Siemens, null, "T2 D1 ; Acabamento")]
    public void Corretor_entra_no_T(CamDialect dialect, int? offset, string line)
    {
        LatheJob job = Job(ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), T2() with { Offset = offset }).Tool);
        job.Dialect = dialect;
        Assert.Contains(line, LatheJobBuilder.Build(job).Program.Split('\n'));
        Assert.Equal("T0212", ToolBankPick.LatheTCode(2, 12));
        Assert.Equal("T0202", ToolBankPick.LatheTCode(2, null));
    }

    [Fact]
    public void Corretor_vazio_gera_o_mesmo_programa_de_hoje()
    {
        string today = LatheJobBuilder.Build(Job(new LatheTool(2, "Acabamento"))).Program;
        string copied = LatheJobBuilder.Build(Job(ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), T2()).Tool)).Program;
        Assert.NotEqual(today, copied); // o cabeçalho ganha a linha da ferramenta
        Assert.Equal(StockLine.Without(today), StockLine.Without(copied));
    }

    // ── cabeçalho e pacote ──

    [Fact]
    public void Cabecalho_escreve_pastilha_broca_e_bedame()
    {
        LatheTool pastilha = ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), T2() with { HolderCode = "MVJNR2525M16", Reference = null }).Tool;
        Assert.Equal("FERRAMENTA T2 DESBASTE-EXTERNO VNMG160404 R0.4 DIR SUP MVJNR2525M16 F2", CamHandoffProgram.LatheToolNote(pastilha));
        var broca = new LatheTool(6) { Type = BankToolType.Drill, Diameter = 12, TipAngle = 118 };
        Assert.Equal("FERRAMENTA T6 BROCA D12 A118", CamHandoffProgram.LatheToolNote(broca));
        var bedame = new LatheTool(3) { Type = BankToolType.PartExternal, InsertWidth = 3, Reference = LatheToolReference.FrontEdge };
        Assert.Equal("FERRAMENTA T3 BEDAME-EXTERNO L3 REF FRENTE", CamHandoffProgram.LatheToolNote(bedame));
        Assert.Null(CamHandoffProgram.LatheToolNote(new LatheTool(4, "sem dados")));
    }

    [Fact]
    public void Bruto_do_torno_sai_com_a_posicao_da_face_e_o_Code_le_sem_pacote()
    {
        LatheJob job = Job(new LatheTool(6) { Type = BankToolType.Drill, Diameter = 12, TipAngle = 118 });
        job.Stock = new LatheJobStock(50, 90, 1);
        string program = LatheJobBuilder.Build(job).Program;
        Assert.Contains("(BRUTO D50 X 90 EM Z1)", program.Split('\n'));

        CamHandoff p = CamHandoffProgram.Read(program)!;
        Assert.Equal(CamHandoff.Lathe, p.Machine);
        Assert.Equal(CamHandoff.LatheStockInProgram(job), p.Stock);
        Assert.Equal(("broca", 12.0, 118.0), (p.Tools[0].Type, p.Tools[0].Diameter, p.Tools[0].TipAngle!.Value));
    }

    [Fact]
    public void Code_le_as_palavras_do_torno_no_cabecalho()
    {
        string program = "%\nO1\n(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)\nG21 G18 G40 G97 G99\nG54\n" +
            "(FERRAMENTA T2 DESBASTE-EXTERNO VNMG160404 R0.4 DIR REF CENTRO SUP MVJNR2525M16)\n(FERRAMENTA T3 BEDAME-EXTERNO L3 REF FRENTE)\nM30\n%\n";
        CamHandoff p = CamHandoffProgram.Read(program)!;
        HandoffTool t2 = p.Tools[0], t3 = p.Tools[1];
        Assert.Equal(("desbaste-externo", "VNMG160404", 0.4, "direita", "centro-raio", "MVJNR2525M16"), (t2.Type, t2.IsoCode, t2.NoseRadius!.Value, t2.Hand, t2.Reference, t2.Holder));
        Assert.Equal(("bedame-externo", 3.0, "aresta-frente"), (t3.Type, t3.InsertWidth!.Value, t3.Reference));
        Assert.Null(t3.Hand);
    }

    [Fact]
    public void Pacote_do_torno_leva_raio_da_ponta_largura_e_O_da_broca_e_volta_do_arquivo()
    {
        var job = new LatheJob { Name = "PECA" };
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Facing, false, ToolBankPick.ApplyLathe(LatheJobInfo.NewOperation(LatheOpKind.Facing, false), T2() with { Offset = 12 }).Tool));
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Facing, false, new LatheTool(3) { Type = BankToolType.PartExternal, InsertWidth = 3 }));
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Facing, false, new LatheTool(6) { Type = BankToolType.Drill, Diameter = 12, TipAngle = 118 }));
        string program = LatheJobBuilder.Build(job).Program;
        CamHandoff p = CamHandoff.CreateLathe(job, program, null);
        Assert.Equal((0.4, (double?)null, 0.0, 12), (p.Tools[0].NoseRadius!.Value, p.Tools[0].CornerRadius, p.Tools[0].Diameter, p.Tools[0].Offset!.Value));
        Assert.Equal(("MVJNR 2525M16", "direita", "ponta-teorica"), (p.Tools[0].Holder, p.Tools[0].Hand, p.Tools[0].Reference));
        Assert.Equal(3.0, p.Tools[1].InsertWidth);
        Assert.Equal(12.0, p.Tools[2].Diameter);

        CamHandoff back = CamHandoffJson.Parse(CamHandoffJson.ToJson(p)).Package!;
        Assert.Equal(p.Tools, back.Tools);
    }

    // ── F2: limpeza do pós (achado 7, decisão 3) ──

    private static string Post(params LatheMove[] moves) =>
        LathePost.Generate([new LatheOperation("OP", new LatheTool(1), 50, 40, moves, null, [])], new LathePostOptions(CamDialect.Fanuc, Coolant: false));

    [Fact]
    public void Rapido_repetido_e_G1_parado_nao_saem()
    {
        string program = Post(
            new(MoveKind.Rapid, 3, 27), new(MoveKind.Rapid, 3, 27), new(MoveKind.Rapid, 0, 27),
            new(MoveKind.Feed, 0, 0, 0.15), new(MoveKind.Feed, 0, 0, 0.15), new(MoveKind.Feed, 0.5, 0.5, 0.2), new(MoveKind.Rapid, 50, 40));
        string[] lines = program.Split('\n');
        Assert.Single(lines, l => l == "G00 X54. Z3.");
        Assert.Single(lines, l => l.StartsWith("G1 X0. Z0.", StringComparison.Ordinal));
        Assert.Contains("G1 X1. Z0.5 F0.2", lines);
        // o último rápido do programa ia para onde a ferramenta já estava (Z50, Ø80): não sai
        Assert.Equal("M5", lines[Array.IndexOf(lines, "M30") - 1]);
    }

    [Fact]
    public void G1_parado_nao_leva_o_avanco_embora()
    {
        string[] lines = Post(new(MoveKind.Rapid, 0, 27), new(MoveKind.Feed, 0, 27, 0.3), new(MoveKind.Feed, 0, 0, 0.15)).Split('\n');
        Assert.Contains("G1 X0. Z0. F0.15", lines);
        Assert.DoesNotContain(lines, l => l.Contains("F0.3", StringComparison.Ordinal));
    }

    [Fact]
    public void Depois_da_troca_de_ferramenta_o_rapido_fica()
    {
        var a = new LatheOperation("A", new LatheTool(1), 50, 40, [new(MoveKind.Rapid, 50, 40)], null, []);
        var b = new LatheOperation("B", new LatheTool(2), 50, 40, [new(MoveKind.Rapid, 50, 40)], null, []);
        string[] lines = LathePost.Generate([a, b], new LathePostOptions(CamDialect.Fanuc, Coolant: false)).Split('\n');
        int t2 = Array.IndexOf(lines, "T0202 (FERRAMENTA 2)");
        Assert.Equal("G00 X80. Z50.", lines[t2 + 3]); // depois do T e do G50/G96: o corretor mudou a referência
    }

    [Fact]
    public void Resumo_da_aba_Ferramenta()
    {
        var t = new LatheTool(1) { IsoCode = "CNMG 120408", NoseRadius = 0.8, Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip };
        Assert.Equal("CNMG 120408 · R0,8 · direita · ponta teórica · T0101", ToolBankPick.LatheCopySummary(t));
        Assert.Equal("T0412", ToolBankPick.LatheCopySummary(new LatheTool(4) { Offset = 12 }));
    }
}
