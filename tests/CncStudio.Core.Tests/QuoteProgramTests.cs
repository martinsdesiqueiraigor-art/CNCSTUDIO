using CncStudio.Core.Assist;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;

namespace CncStudio.Core.Tests;

/// <summary>ASSIST-ORCAR-01: o orçamento tira o tempo do programa gerado no Trabalho fresa.</summary>
public class QuoteProgramTests
{
    private const string Program = "O1\nG90 G21 G94 G54\nT1 M6\nG0 X0 Y0 Z5\nG1 Z0 F500\nX100\nT2 M6\nG1 X0 F500\nM30\n";

    private static QuoteProgram Job(string text = Program, double rapid = 10_000) =>
        QuoteProgram.OfMillJob(text, "PLACA", Dialect.Fanuc, MachineSettings.Default with { RapidRate = rapid });

    [Fact]
    public void Tempo_e_trocas_sao_os_do_analisador_do_Code()
    {
        var code = ProgramAnalyzer.Analyze(Program, Dialect.Fanuc, MachineSettings.Default with { RapidRate = 5000 }).Statistics;
        QuoteProgram job = Job(rapid: 5000);
        Assert.Equal((code.TotalTime, code.ToolChanges), (job.Time, job.ToolChanges));
        Assert.True(job.Time > TimeSpan.FromSeconds(24)); // 200 mm a 500 mm/min
        Assert.True(Job(rapid: 1000).Time > job.Time); // o rápido das configurações conta
    }

    [Fact]
    public void Mudar_o_Trabalho_ou_a_origem_deixa_o_orcamento_desatualizado()
    {
        static DataStamp Stamp(QuoteOrigin origin, QuoteProgram? p) => DataStamp.OfQuote(origin, p, [("Hora-máquina", "120")], "placa", "Oficina");
        DataStamp calc = Stamp(QuoteOrigin.MillJob, Job());
        Assert.Null(DataStamp.StaleMessage(calc, Stamp(QuoteOrigin.MillJob, Job())));
        // mesma duração, outro programa (só o comentário mudou): também conta
        Assert.Equal("Desatualizado: mudou o Trabalho fresa.", DataStamp.StaleMessage(calc, Stamp(QuoteOrigin.MillJob, Job("(X)\n" + Program))));
        Assert.Equal("Desatualizado: mudou o Trabalho fresa.", DataStamp.StaleMessage(calc, Stamp(QuoteOrigin.MillJob, null)));
        Assert.NotNull(DataStamp.StaleMessage(calc, Stamp(QuoteOrigin.CodeProgram, Job())));
    }

    [Fact]
    public void Partes_fora_do_plano_em_nome_curto()
    {
        var plan = new PlanResult([], []) { LeftOut = ["Furo Ø20, sem ferramenta. Cadastre uma broca Ø20 no armário e sugira de novo.", "Bolsão 2 (40 × 40): nenhuma fresa serve. Cadastre uma menor."] };
        var step = new StepPlanDrawing([], 40, new Dictionary<int, double>(), ["2 furo(s) inclinado(s) ficaram de fora: furação em 3 eixos só vertical.", "Lido do STEP: peça 120 × 90 mm, espessura 40 mm, topo em Z0."]);
        Assert.Equal(["Furo Ø20, sem ferramenta", "Bolsão 2 (40 × 40)", "2 furo(s) inclinado(s)", "Contorno da peça, tirado na revisão"],
            QuoteProgram.PartsLeftOut(plan, step, contourOmitted: true));
        Assert.Empty(QuoteProgram.PartsLeftOut(new PlanResult([], []), null, contourOmitted: false));
    }
}
