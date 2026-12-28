using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>CAM-AVISOS-01: a lista única, com a F1 e a F2 como o Igor abre (mínimo de sobra 0,5 mm).</summary>
public class CamAvisos01PartTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string[] Screen = ["Peça em STL lida em mm", "Bruto por operação: simulação é verificação", "Peça achada ao lado do trabalho"];

    private IReadOnlyList<CamWarning> List(string path, TriangleMesh mesh, Action<CamJob>? change = null)
    {
        JobLoadResult read = CamJobJson.FromJson(File.ReadAllText(path));
        CamJob job = read.Job!;
        job.PartMesh = mesh;
        job.LeftoverMin = 0.5;
        change?.Invoke(job);
        ToolBank bank = F1Part.Bank();
        CamStockTimeline timeline = CamStockTimeline.Compute(job, null, bank);
        CamStockCompare compare = CamStockCompare.Create(timeline, job, mesh, out _)!;
        IReadOnlyList<CamStockCompareSummary> summary = compare.Summary();
        CamLeftover leftover = CamLeftover.Create(timeline, job, compare);
        JobBuild build = CamJobBuilder.BuildFrom(job, null, timeline, bank);
        IReadOnlyList<CamWarning> list = CamWarnings.List(new CamWarningInput(job, build)
        {
            Bank = bank, Compare = summary, Holder = timeline.CheckHolder(job, bank), States = timeline.States, Reminders = Screen,
            RapidsInStock = build.Program.Length > 0 ? CamJobValidation.RapidsInStock(build.Program) : null,
            Leftover = new CamLeftoverCheck(leftover.End()),
        });
        foreach (CamWarning w in list)
        {
            output.WriteLine($"{w.Level} | {w.Tag} | {w.Text}{(w.Detail is null ? "" : $" [{w.Detail}]")}");
        }

        return list;
    }

    private IReadOnlyList<CamWarning> F1(Action<CamJob>? change = null) => List(F1Part.PathOf("F1.casillas-job"), F1Part.Mesh, change);

    private static string[] Rows(IReadOnlyList<CamWarning> list, CamWarningLevel level) => [.. list.Where(w => w.Level == level).Select(w => $"{w.Tag} | {w.Text}")];

    [Fact]
    public void F1_tem_4_para_conferir_1_nao_conferido_e_20_lembretes()
    {
        IReadOnlyList<CamWarning> list = F1();
        Assert.Empty(Rows(list, CamWarningLevel.Missing));
        Assert.Empty(Rows(list, CamWarningLevel.Grave));
        Assert.Equal(
            ["Op. 7 | O desbaste não alcançou 1,9 cm³ por falta de espaço, até 4,8 mm de altura", "Op. 10 | Sobram 158 mm³, até 2,2 mm de altura",
             "Op. 12 | A broca passa 3,7 mm abaixo do fundo: confira a mesa e o calço",
             "Máquina | Rotação não conferida: a máquina não tem limite do fuso"],
            Rows(list, CamWarningLevel.Check));
        Assert.Equal(["Armário | Porta não conferido: falta Ø do porta e balanço (F1 a F6)"], Rows(list, CamWarningLevel.NotChecked));
        Assert.Equal(20, CamWarnings.Count(list, CamWarningLevel.Reminder));
        Assert.Equal(4, CamWarnings.Count(list, CamWarningLevel.Reminder, 9));
        Assert.Equal("4 para conferir · 1 não conferido", CamWarnings.Summary(list));
    }

    [Fact]
    public void F1_com_a_op_8_mais_funda_acusa_so_ela()
    {
        IReadOnlyList<CamWarning> list = F1(job =>
        {
            CamOperationSpec s = job.Operations[7];
            job.Operations[7] = s with { Levels = s.Levels with { BottomZ = s.Levels.BottomZ - 4 } };
        });
        CamWarning grave = Assert.Single(list, w => w.Level == CamWarningLevel.Grave);
        Assert.Equal(("Op. 8", "op"), (grave.Tag, grave.Target));
        Assert.Matches(@"^Cortou \d,\d cm³ além da peça$", grave.Text);
        Assert.Equal(grave, list[0]);
    }

    [Fact]
    public void F1_com_a_op_10_sem_ferramenta_tem_uma_falta_e_nao_esconde_as_outras()
    {
        IReadOnlyList<CamWarning> list = F1(job =>
        {
            CamOperationSpec s = ToolBankPick.EmptyTool(job.Operations[9]);
            job.Operations[9] = s with { Tool = s.Tool with { F = null } };
        });
        Assert.Equal(["Op. 10 | Escolha a ferramenta no armário"], Rows(list, CamWarningLevel.Missing));
        Assert.Equal(
            ["Op. 12 | A broca passa 3,7 mm abaixo do fundo: confira a mesa e o calço",
             "Máquina | Rotação não conferida: a máquina não tem limite do fuso",
             "Programa | Complete a op. 10 para conferir sobra, G00 e corte além da peça até o fim"],
            Rows(list, CamWarningLevel.Check));
        Assert.Equal(["Armário | Porta não conferido: falta Ø do porta e balanço (F1 e F2)"], Rows(list, CamWarningLevel.NotChecked));
        Assert.Contains(list, w => w.Level == CamWarningLevel.Reminder && w.Operation == 6);
        Assert.Equal("1 falta para gerar · 3 para conferir · 1 não conferido", CamWarnings.Summary(list));
    }

    [Fact]
    public void F2_acusa_a_sobra_da_calota_e_o_resto_e_lembrete()
    {
        IReadOnlyList<CamWarning> list = List(Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", "F2.casillas-job"),
            StlReader.Read(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(F1Part.Folder)!, "F2", "F2.stl"))).Mesh!);
        Assert.DoesNotContain(list, w => w.Level is CamWarningLevel.Missing or CamWarningLevel.Grave);
        // CAM-DESBASTE-ENTRADAS-01: o desbaste diz o que não alcançou (Igor autorizou mudar este teste em 27/12)
        Assert.StartsWith("Op. 2 | O desbaste não alcançou 2,3 cm³ por falta de espaço", Rows(list, CamWarningLevel.Check)[0], StringComparison.Ordinal);
        Assert.StartsWith("Op. 3 | Sobram 1", Rows(list, CamWarningLevel.Check)[1], StringComparison.Ordinal);
        Assert.All(list.Where(w => w.Level == CamWarningLevel.Check).Skip(2), w => Assert.Null(w.Operation));
    }
}

/// <summary>CAM-AVISOS-01: a tabela aprovada, mensagem por mensagem.</summary>
public class CamAvisos01ClassTests
{
    private static readonly BankTool Mill = new(1) { Name = "Topo D10", Type = BankToolType.EndMill, Diameter = 10, CuttingLength = 30, Rpm = 8000, FeedXY = 2000, FeedZ = 500 };
    private static readonly ToolBank Bank = new("armario", "Armário", ToolBankMachine.Mill) { Tools = [Mill, Mill with { Number = 2, Name = "Topo D6", Diameter = 6 }] };

    private static CamJob Job(int operations = 1)
    {
        var job = new CamJob { ProgramNumber = 1, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top), Fixture = new JobFixture("morsa") };
        job.Contours.Add(Contour.Rectangle(0, 0, 60, 40));
        job.SetStock(new JobStock(-10, -10, 80, 60, 20), null);
        for (int i = 0; i < operations; i++)
        {
            CamOperationSpec s = ToolBankPick.Apply(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Outside, 0), Mill, 1);
            job.Operations.Add(s with { MissingFields = [], Levels = new CamLevels(5, 2, 0, -5, 2) });
        }

        return job;
    }

    private static IReadOnlyList<CamWarning> List(CamJob job, Func<CamWarningInput, CamWarningInput>? with = null)
    {
        var input = new CamWarningInput(job, CamJobBuilder.Build(job, null, Bank)) { Bank = Bank };
        return CamWarnings.List(with?.Invoke(input) ?? input);
    }

    private static CamWarning One(IReadOnlyList<CamWarning> list, string text) => Assert.Single(list, w => w.Text.Contains(text, StringComparison.Ordinal));

    [Theory]
    [InlineData("Desbaste adaptativo: simule antes de rodar (x).", CamWarningLevel.Reminder)]
    [InlineData("Bolsão com ilhas: confira na simulação antes de cortar.", CamWarningLevel.Reminder)]
    [InlineData("5 níveis de corte, passo em Z até 2.5 mm.", CamWarningLevel.Reminder)]
    [InlineData("Contorno por dentro: a ferramenta desce na vertical dentro do desenho.", CamWarningLevel.Check)]
    [InlineData("Rampa muito inclinada (bolsão pequeno para o passe em Z): reduza o passe em Z.", CamWarningLevel.Check)]
    [InlineData("O modelo tem malha aberta: confira o percurso na simulação.", CamWarningLevel.Check)]
    [InlineData("Face girada a 90° no eixo A: confira o sentido do giro e rode primeiro no ar.", CamWarningLevel.Check)]
    [InlineData("Mensagem nova que ninguém classificou.", CamWarningLevel.Check)]
    public void Avisos_do_percurso(string text, CamWarningLevel level) => Assert.Equal(level, CamWarnings.Classify(text, simulatedClean: false));

    [Fact]
    public void Material_deixado_so_vira_lembrete_com_a_simulacao_limpa()
    {
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify("Sem volta na parede: x", false));
        Assert.Equal(CamWarningLevel.Reminder, CamWarnings.Classify("Sem volta na parede: x", true));
        Assert.Equal(CamWarningLevel.Check, CamWarnings.Classify("Contorno por dentro: x", true));
    }

    [Fact]
    public void G00_no_programa_e_porta_encostando_sao_graves()
    {
        IReadOnlyList<CamWarning> list = List(Job(), i => i with { RapidsInStock = [12, 30], Holder = [new(0, CamHolderState.Hit)] });
        Assert.Equal(CamWarningLevel.Grave, One(list, "G00 no material: 2 (linhas 12, 30)").Level);
        Assert.Equal((CamWarningLevel.Grave, 0), (One(list, "Porta-ferramenta encosta").Level, One(list, "Porta-ferramenta encosta").Operation));
    }

    [Fact]
    public void Diametro_diferente_e_grave_e_nome_diferente_e_conferir()
    {
        CamJob job = Job(2);
        job.Operations[0] = job.Operations[0] with { Tool = job.Operations[0].Tool with { Diameter = 12 } };
        job.Operations[1] = job.Operations[1] with { Tool = job.Operations[1].Tool with { Name = "Outra" } };
        IReadOnlyList<CamWarning> list = List(job);
        Assert.Equal(CamWarningLevel.Grave, One(list, "Ø: trabalho 12").Level);
        Assert.Equal(CamWarningLevel.Check, One(list, "nome: trabalho").Level);
        Assert.Equal(CamWarningLevel.Grave, One(list, "T1 aparece com diâmetros diferentes").Level); // o texto de verdade do pós
    }

    [Fact]
    public void Dois_F_no_mesmo_T_e_falta_para_gerar()
    {
        CamJob job = Job(2);
        job.Operations[1] = ToolBankPick.Apply(job.Operations[1], Bank.Tools[1], 1);
        Assert.Equal(CamWarningLevel.Missing, One(List(job), "F1 e F2 na mesma posição").Level);
    }

    [Fact]
    public void Passe_maior_que_o_corte_e_grave_e_leva_ao_passe()
    {
        CamJob job = Job();
        job.Operations[0] = job.Operations[0] with { PocketParams = new PocketParams { Strategy = PocketStrategy.Adaptive, OptimalLoad = 2, Entry = PocketEntry.Helix, HelixDiameter = 8, HelixPitch = 1 }, Levels = new CamLevels(5, 2, 0, -5, 31) };
        CamWarning w = One(List(job), "Passe em Z de 31 mm"); // no adaptativo vale o digitado, como a trava de hoje
        Assert.Equal((CamWarningLevel.Grave, CamWarnings.StepTarget), (w.Level, w.Target));
    }

    [Fact]
    public void Eixo_que_nao_volta_a_zero_no_fim_e_grave_e_o_que_volta_e_conferir()
    {
        CamOperation op = CamJobBuilder.Build(Job(), null, Bank).Items[0].Result!.Operation!;
        CamOperation turned = op with { Moves = [.. op.Moves.Select(m => m with { RotaryAngle = 90, RotaryLetter = "A" })] };
        IReadOnlyList<CamWarning> list = List(Job(), i => i with { Build = i.Build with { Operations = [turned] } });
        Assert.Equal(CamWarningLevel.Grave, One(list, "NÃO volta a 0° no fim").Level);
    }

    [Fact]
    public void Corte_alem_da_peca_vai_para_quem_cortou_mesmo_aos_poucos()
    {
        CamStockCompareSummary[] deep = [new(0, CamStockVerdict.Excess, 0, 9), new(1, CamStockVerdict.Gouge, 40, 5), new(2, CamStockVerdict.Gouge, 40.4, 1), new(3, CamStockVerdict.Gouge, 60, 1)];
        Assert.Equal([(1, 40.0), (3, 20.0)], CamWarnings.GougeByOperation(deep).Select(g => (g.Key, Math.Round(g.Value, 3))));

        // abaixo de 1 mm³ por operação, a soma ainda acusa alguém
        CamStockCompareSummary[] slow = [new(0, CamStockVerdict.SmallGouge, 0.7, 0), new(1, CamStockVerdict.Gouge, 1.4, 0), new(2, CamStockVerdict.Gouge, 2.1, 0), new(3, CamStockVerdict.Gouge, 2.8, 0)];
        Assert.Equal([1, 3], CamWarnings.GougeByOperation(slow).Keys);
        Assert.Equal([0], CamWarnings.GougeByOperation(slow, small: true).Keys);
    }

    [Fact]
    public void Calculando_nao_diz_nao_conferido_nem_conferido()
    {
        IReadOnlyList<CamWarning> list = List(Job(), i => i with { Calculating = true, Leftover = new CamLeftoverCheck(null, "calculando") });
        Assert.DoesNotContain(list, w => w.Text.Contains("G00", StringComparison.Ordinal) || w.Text.Contains("Peça × bruto", StringComparison.Ordinal) || w.Text.Contains("Sobra", StringComparison.Ordinal) || w.Text.Contains("Porta", StringComparison.Ordinal));
    }

    [Fact]
    public void Trabalho_vazio_so_tem_o_que_falta_e_a_fixacao()
    {
        IReadOnlyList<CamWarning> list = CamWarnings.List(new CamWarningInput(new CamJob(), CamJobBuilder.Build(new CamJob(), null)));
        Assert.Contains(list, w => w is { Level: CamWarningLevel.Missing, Text: "Nenhuma operação" });
        Assert.Equal([CamJobInfo.FixtureMissing], list.Where(w => w.Level == CamWarningLevel.Check).Select(w => w.Text));
        Assert.Equal(list.Count, list.Select(w => w.Text).Distinct().Count());
    }

    [Fact]
    public void Lembrete_igual_vira_uma_linha_com_as_operacoes()
    {
        CamWarning w = One(List(Job(3)), "Bolsão sem ilhas");
        Assert.Equal(("Op. 1, 2 e 3", CamWarningLevel.Reminder), (w.Tag, w.Level));
        Assert.Equal("Op. 1, 2 e 3: bolsão sem ilhas: se houver ilhas, use a simulação para conferir.", w.Full);
    }
}
