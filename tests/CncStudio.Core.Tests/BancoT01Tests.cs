using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Setup;
using CncStudio.Core.Execution;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>BANCO-T-01: a ferramenta é o F do armário; o T é só a posição no magazine, definida no trabalho.</summary>
public class BancoT01Tests
{
    private static ToolBank Bank(params BankTool[] tools) => new("armario", "Armário", ToolBankMachine.Mill) { Tools = tools };

    private static readonly BankTool Rough = new(1) { Name = "Topo D16", Type = BankToolType.EndMill, Diameter = 16, CuttingLength = 45, Rpm = 8000, FeedXY = 2400, FeedZ = 600 };
    private static readonly BankTool Small = new(2) { Name = "Topo D6", Type = BankToolType.EndMill, Diameter = 6, CuttingLength = 18, Rpm = 12000, FeedXY = 1500, FeedZ = 400 };

    private static CamJob Job(params (BankTool Tool, int T)[] ops)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top) };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 40));
        foreach ((BankTool tool, int t) in ops)
        {
            CamOperationSpec s = ToolBankPick.Apply(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Outside, 0), tool, t);
            job.Operations.Add(s with { MissingFields = [] });
        }

        return job;
    }

    [Fact]
    public void Escolher_grava_o_F_e_o_T_informado()
    {
        CamTool t = Job((Small, 5)).Operations[0].Tool;
        Assert.Equal((5, 2), (t.Number, t.F!.Value));
    }

    [Fact]
    public void T_sugerido_reaproveita_o_do_mesmo_F_senao_mantem_o_T_so_da_operacao_e_senao_o_menor_livre()
    {
        CamJob job = Job((Rough, 3), (Small, 1));
        Assert.Equal(1, ToolBankPick.SuggestT(job, 0, 2)); // o F2 já está no T1: não ocupa outro lugar do magazine
        Assert.Equal(3, ToolBankPick.SuggestT(job, 0, 9)); // F novo e única no T3: fica

        job.Operations.Add(ToolBankPick.EmptyTool(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Outside, 0)));
        Assert.Equal(1, ToolBankPick.SuggestT(job, 2, 2)); // o F2 já está no T1
        Assert.Equal(2, ToolBankPick.SuggestT(job, 2, 9)); // F novo: menor T livre
    }

    [Fact]
    public void Mesma_ferramenta_em_dois_T_gera_e_duas_no_mesmo_T_nao()
    {
        JobBuild two = CamJobBuilder.Build(Job((Rough, 1), (Rough, 5)), null);
        Assert.True(two.Ok, string.Join("; ", two.Errors));

        JobBuild shared = CamJobBuilder.Build(Job((Rough, 4), (Small, 4)), null);
        Assert.False(shared.Ok);
        Assert.Contains("T4: F1 e F2 na mesma posição do magazine. Troque o T de uma delas.", shared.Errors);
    }

    [Fact]
    public void Trocar_o_T_nao_perde_a_ferramenta_do_banco()
    {
        CamTool t = Job((Rough, 9)).Operations[0].Tool;
        HandoffTool h = CamHandoff.FromBank(t, Bank(Rough, Small));
        Assert.Equal((9, 1, "topo", 45.0), (h.Number, h.F!.Value, h.Type, h.CutLength!.Value));
    }

    [Fact]
    public void Sem_F_acha_pela_unica_de_mesmo_nome_e_diametro_e_nunca_pelo_T()
    {
        var typed = new CamTool(1, 6, 1000, 100, 80, "Topo D6");
        Assert.Equal(2, ToolBankPick.Find(typed, Bank(Rough, Small))!.Number);
        Assert.Null(ToolBankPick.Find(typed, Bank(Rough, Small, Small with { Number = 3 }))); // duas iguais
        Assert.Null(ToolBankPick.Find(typed with { Diameter = 7 }, Bank(Rough, Small)));
    }

    [Fact]
    public void Outro_banco_com_o_mesmo_F_avisa_e_nao_usa()
    {
        CamOperationSpec op = Job((Rough, 1)).Operations[0];
        ToolBank other = Bank(Small with { Number = 1 });
        Assert.Contains("F1 no banco \"Armário\" é diferente", ToolBankPick.Conflict(op, other));
        Assert.Null(CamHandoff.FromBank(op.Tool, other).Type);
    }

    [Fact]
    public void Arquivo_do_trabalho_grava_f_so_quando_ha()
    {
        CamJob job = Job((Small, 5));
        string json = CamJobJson.ToJson(job);
        Assert.Contains("\"f\": 2", json);
        Assert.Equal(2, CamJobJson.FromJson(json).Job!.Operations[0].Tool.F);

        job.Operations[0] = job.Operations[0] with { Tool = job.Operations[0].Tool with { F = null } };
        Assert.DoesNotContain("\"f\":", CamJobJson.ToJson(job));
    }

    [Fact]
    public void Programa_e_pacote_levam_o_F()
    {
        CamJob job = Job((Small, 5));
        string program = CamJobBuilder.Build(job, null, Bank(Small)).Program;
        Assert.Contains("(FERRAMENTA T5 TOPO D6 CORTE18 F2)", program);

        HandoffTool read = Assert.Single(CamHandoffProgram.Read(program)!.Tools);
        Assert.Equal((5, 2, 6.0), (read.Number, read.F!.Value, read.Diameter));

        CamHandoff p = CamHandoff.Create(job, program, null, Bank(Small));
        HandoffReadResult back = CamHandoffJson.Parse(CamHandoffJson.ToJson(p));
        Assert.Equal(2, Assert.Single(back.Package!.Tools).F);
    }

    [Fact]
    public void Linha_sem_tipo_le_o_F_sem_confundir_com_o_tipo()
    {
        HandoffTool t = Assert.Single(CamHandoffProgram.Read("(GERADO PELO CASILLAS CAM)\n(FERRAMENTA T1 F3)\n")!.Tools);
        Assert.Equal((1, 3, (string?)null), (t.Number, t.F!.Value, t.Type));
    }

    [Fact]
    public void Geometria_vale_para_o_mesmo_F_e_nao_para_o_mesmo_T()
    {
        CamJob job = Job((Rough, 1), (Rough, 5), (Small, 2));
        Assert.Equal(2, job.ApplyToolGeometry(job.Operations[0].Tool with { Diameter = 15 }));
        Assert.Equal([15.0, 15.0, 6.0], job.Operations.Select(o => o.Tool.Diameter));
    }

    [Fact]
    public void Titulo_e_lista_mostram_o_F_junto_do_T()
    {
        CamJob job = Job((Small, 5));
        Assert.Contains("— T5 (F2) Ø6 Topo D6", CamJobInfo.OpTitle(0, job.Operations[0]));
        Assert.Equal("T5 · F2 · Ø6 · 12000 rpm", Assert.Single(CamJobInfo.ToolLines(job)));
    }

    [Fact]
    public void Analise_lista_os_T_sem_diametro_informado()
    {
        const string program = "G21 G90\nT1 M6 (FRESA D10)\nG0 X0 Y0\nT2 M6\nG0 X5 Y5\nT3 M6\nG0 X8 Y8\nM30\n";
        var settings = MachineSettings.Default with { Machine = MachineKind.Mill, ToolDiameterOf = t => t == 3 ? 6 : 0 };
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings);
        Assert.Equal([2], a.ToolsWithoutDiameter); // T1 pelo comentário, T3 pela tabela
        Assert.Empty(ProgramAnalyzer.Analyze(program, Dialect.Fanuc, settings with { Machine = MachineKind.Lathe }).ToolsWithoutDiameter);
    }

    [Fact]
    public void Cam_so_gera_com_ferramenta_do_armario()
    {
        ToolBank bank = Bank(Rough);
        CamJob job = Job((Rough, 1), (Rough, 1), (Rough, 1), (Rough, 1));
        CamOperationSpec ok = job.Operations[0];
        job.Operations[0] = ok with { Tool = ok.Tool with { F = null } }; // digitada: mesmo nome e Ø não bastam
        job.Operations[2] = ok with { Tool = ok.Tool with { F = 8 } };
        job.Operations[3] = ok with { Enabled = false, Tool = ok.Tool with { F = null } };
        var errors = ToolBankPick.OutsideCabinet(job, bank);
        Assert.Equal([0, 2], errors.Select(e => e.Index));
        Assert.EndsWith("escolha a ferramenta no armário.", errors[0].Error);
        Assert.EndsWith("F8 não está no armário ativo.", errors[1].Error);
        Assert.Equal(3, ToolBankPick.OutsideCabinet(job, null).Count);
    }

    [Fact]
    public void Armario_sem_dado_que_o_Code_pede_nao_gera()
    {
        ToolBank bank = Bank(Rough with { CuttingLength = null });
        CamJob job = Job((Rough, 1));
        Assert.Contains("F1 não tem comprimento de corte no armário", Assert.Single(ToolBankPick.OutsideCabinet(job, bank)).Error);
        Assert.Equal(["comprimento de corte", "ângulo da ponta"], ToolBankPick.MissingForCode(new BankTool(5) { Type = BankToolType.CenterDrill, Diameter = 6 }));
    }

    [Fact]
    public void Torno_so_gera_com_ferramenta_do_banco_completa()
    {
        var bank = new ToolBank("t", "Torno", ToolBankMachine.Lathe) { Tools = [new BankTool(6) { Type = BankToolType.Drill, Diameter = 12, TipAngle = 118 }] };
        var job = new LatheJob();
        LatheOperationSpec spec = LatheJobInfo.NewOperation(LatheOpKind.Drilling, false);
        job.Operations.Add(spec);
        Assert.Contains("escolha a ferramenta no banco", ToolBankPick.LatheOutsideBank(job, bank)[0].Error);
        job.Operations[0] = ToolBankPick.ApplyLathe(spec, bank.Tools[0], 2);
        Assert.Equal("Operação 1 (T2): F6 sem comprimento de corte (complete no banco e escolha de novo).", ToolBankPick.LatheOutsideBank(job, bank)[0].Error);
        job.Operations[0] = ToolBankPick.ApplyLathe(spec, bank.Tools[0] with { CuttingLength = 120 }, 2);
        Assert.Empty(ToolBankPick.LatheOutsideBank(job, bank));
        LatheTool tool = job.Operations[0].Tool;
        Assert.Equal((2, 6), (tool.Number, tool.F!.Value));
        string line = CamHandoffProgram.LatheToolNote(tool)!;
        Assert.Equal("FERRAMENTA T2 BROCA D12 CORTE120 A118 F6", line);
        HandoffTool read = CamHandoffProgram.Read("(" + ProgramSetupHeader.Marker + ")\n(" + line + ")\nG21 G18 G99\n")!.Tools[0];
        Assert.Equal((12, 120, 118, 6), (read.Diameter, read.CutLength!.Value, read.TipAngle!.Value, read.F!.Value));
        Assert.Equal(ToolKind.Drill, ProgramSetupHeader.FromHeader(read with { Type = "broca-centro" })!.Kind);
    }

    [Fact]
    public void T_sugerido_no_torno_segue_o_F()
    {
        var job = new LatheJob();
        LatheOperationSpec spec = LatheJobInfo.NewOperation(LatheOpKind.Facing, false);
        job.Operations.Add(ToolBankPick.ApplyLathe(spec, new BankTool(7), 3));
        job.Operations.Add(spec with { Tool = spec.Tool with { Number = 3 } });
        Assert.Equal(3, ToolBankPick.LatheSuggestT(job, 1, 7)); // mesmo F: mesmo T
        Assert.Equal(1, ToolBankPick.LatheSuggestT(job, 1, 8)); // T3 ocupado: o menor livre
        job.Operations[1] = spec with { Tool = spec.Tool with { Number = 5 } };
        Assert.Equal(5, ToolBankPick.LatheSuggestT(job, 1, 8)); // T atual livre: fica
    }

    [Fact]
    public void F_do_torno_nao_compara_com_o_armario_da_fresa()
    {
        var tool = new HandoffTool(6, 12, "Broca D12", 0, 0, 0) { F = 6 };
        var bank = new ToolBank("f", "F", ToolBankMachine.Mill) { Tools = [new BankTool(6) { Diameter = 6 }] };
        CamHandoff mill = new("h", CamDialect.Fanuc) { Machine = CamHandoff.Mill, Tools = [tool] };
        Assert.Equal(6, CamHandoffCode.BankDiameterOf(bank, mill)(6));
        Assert.Equal(0, CamHandoffCode.BankDiameterOf(bank, mill with { Machine = CamHandoff.Lathe })(6));
        Assert.Null(CamHandoffCode.BankWithCamDiameters(bank, mill with { Machine = CamHandoff.Lathe }));
    }
}
