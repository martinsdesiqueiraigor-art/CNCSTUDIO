using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>FRESA-VALIDAR-01 S1: as linhas do Validar da fresa.</summary>
public class CamJobValidationTests
{
    private static readonly BankTool Rough = new(1) { Name = "Topo D16", Type = BankToolType.EndMill, Diameter = 16, CuttingLength = 45, Rpm = 8000, FeedXY = 2400, FeedZ = 600 };
    private static readonly ToolBank Bank = new("armario", "Armário", ToolBankMachine.Mill) { Tools = [Rough] };

    private static CamJob Job()
    {
        var job = new CamJob
        {
            ProgramNumber = 1,
            WorkOffset = 54,
            Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top),
            Fixture = new JobFixture("morsa"),
        };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 40));
        job.SetStock(new JobStock(-10, -10, 80, 60, 20), null);
        CamOperationSpec s = ToolBankPick.Apply(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Outside, 0), Rough, 3);
        job.Operations.Add(s with { MissingFields = [], Levels = new CamLevels(5, 2, 0, -5, 2) });
        return job;
    }

    private static IReadOnlyList<LatheCheckItem> Check(CamJob job, ToolBank? bank = null, IReadOnlyList<CamStockCompareSummary>? compare = null,
        IReadOnlyList<int>? rapids = null, MachineProfile? machine = null) =>
        CamJobValidation.Check(job, machine, bank ?? Bank, CamJobBuilder.Build(job, machine, bank ?? Bank), compare, rapids);

    private static string[] NotOk(IReadOnlyList<LatheCheckItem> items) =>
        [.. items.Where(i => i.State != LatheCheckState.Ok).Select(i => i.Text)];

    [Fact]
    public void Trabalho_completo_so_avisa_o_que_nao_da_para_conferir()
    {
        IReadOnlyList<LatheCheckItem> items = Check(Job(), compare: [new(0, CamStockVerdict.Excess, 0, 1)], rapids: []);
        Assert.Equal(["Rotação não conferida (máquina sem limite do fuso)", "Porta-ferramenta não conferido"], NotOk(items));
        Assert.Contains(items, i => i.Text == "Programa (Fanuc, nº 1, G54)");
    }

    [Fact]
    public void Sem_simulacao_e_sem_comparativo_nao_da_ok()
    {
        string[] bad = NotOk(Check(Job()));
        Assert.Contains("G00 no material: não conferido", bad);
        Assert.Contains("Peça × bruto: não conferido", bad);
    }

    [Fact]
    public void Peca_bruto_zero_e_programa_que_faltam_levam_ao_campo()
    {
        var job = new CamJob { Zero = null };
        IReadOnlyList<LatheCheckItem> items = Check(job);
        Assert.Contains(items, i => i.Target == "part" && i.State == LatheCheckState.Error);
        Assert.Contains(items, i => i.Target == "zero" && i.State == LatheCheckState.Error);
        Assert.Contains(items, i => i.Target == "program" && i.State == LatheCheckState.Error);
        Assert.Contains(items, i => i.Text == "Nenhuma operação ligada");
    }

    [Fact]
    public void Ferramenta_fora_do_armario_e_passe_maior_que_o_corte()
    {
        IReadOnlyList<LatheCheckItem> outside = Check(Job(), bank: Bank with { Tools = [] });
        Assert.Contains(outside, i => i.State == LatheCheckState.Error && i.Operation == 0 && i.Text.Contains("F1"));
        Assert.Contains(outside, i => i.Text.StartsWith("Passe em Z não conferido", StringComparison.Ordinal));

        IReadOnlyList<LatheCheckItem> deep = Check(Job(), bank: Bank with { Tools = [Rough with { CuttingLength = 1.5 }] });
        Assert.Contains(deep, i => i.Operation == 0 && i.Text == "Op. 1: passe em Z de 2 mm é maior que o comprimento de corte (1,5 mm)");
    }

    [Fact]
    public void Gouge_G00_e_campo_vazio_viram_aviso()
    {
        IReadOnlyList<LatheCheckItem> items = Check(Job(), compare: [new(0, CamStockVerdict.Gouge, 9, 0)], rapids: [12, 30]);
        Assert.Contains(items, i => i.Text == "Op. 1: corte além da peça (indicativo)" && i.Target == "op");
        Assert.Contains(items, i => i.Text == "G00 no material: 2 (linhas 12, 30)");

        CamJob job = Job();
        job.Operations[0] = job.Operations[0] with { MissingFields = [CamJobInfo.SpindleField] };
        Assert.Contains(Check(job), i => i.Target == "op" && i.Text.StartsWith("Op. 1: Falta", StringComparison.Ordinal));
    }
}
