using System.Globalization;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>CAM-AVISOS-01: classe de uma mensagem do CAM da fresa, da mais urgente à que só explica.</summary>
public enum CamWarningLevel
{
    /// <summary>Falta para gerar: o programa não sai sem isto.</summary>
    Missing,

    /// <summary>Grave: o CAM calculou que bate, quebra ou corta errado. Trava o Gerar até a pessoa liberar (CONFERIDOR-01).</summary>
    Grave,

    /// <summary>Conferir: pode dar errado, ou o CAM não conseguiu conferir. Mensagem sem classe definida cai aqui.</summary>
    Check,

    /// <summary>CONFERIDOR-01: uma pergunta do conferidor ficou sem resposta, com o motivo. Não trava, mas tira o verde.</summary>
    NotChecked,

    /// <summary>Lembrete: só explica como a operação funciona (recolhido na tela).</summary>
    Reminder,

    /// <summary>Conferido, sem problema.</summary>
    Ok,
}

/// <summary>
/// Uma mensagem da lista única (console, árvore, rodapé e Validar). <see cref="Place"/>: de onde é, quando não é de uma operação
/// ("Máquina", "Armário"). <see cref="Detail"/>: complemento que a tela mostra na dica. <see cref="Target"/>: aonde "Ir ao campo" leva.
/// </summary>
public sealed record CamWarning(CamWarningLevel Level, string Text, string? Target = null)
{
    /// <summary>Operações da mensagem (índices de 0 em diante); vazio = do trabalho. Só lembrete igual junta mais de uma.</summary>
    public IReadOnlyList<int> Operations { get; init; } = [];

    public string Place { get; init; } = "Trabalho";

    public string? Detail { get; init; }

    /// <summary>CONFERIDOR-01: a pergunta do conferidor que esta linha responde; null = não é do percurso.</summary>
    public PathQuestion? Question { get; init; }

    /// <summary>Linha do programa gerado (base 1), quando se sabe.</summary>
    public int? Line { get; init; }

    /// <summary>Onde, em coordenadas do programa, quando se sabe.</summary>
    public Point3? Point { get; init; }

    public int? Operation => Operations.Count > 0 ? Operations[0] : null;

    /// <summary>"Op. 7", "Op. 5, 6 e 8" ou o lugar.</summary>
    public string Tag => Operations.Count switch
    {
        0 => Place,
        1 => $"Op. {Operations[0] + 1}",
        _ => $"Op. {string.Join(", ", Operations.SkipLast(1).Select(i => i + 1))} e {Operations[^1] + 1}",
    };

    /// <summary>A mensagem numa frase só, com a operação ("Op. 2: falta Z fundo"), para a folha de setup.</summary>
    public string Full => (Operations.Count > 0 ? $"{Tag}: {LowerFirst(Text)}" : Text) + (Detail is null ? "" : $" ({Detail})");

    /// <summary>Primeira letra minúscula no meio da frase; código ("G00", "T5", "STL") e "Ø" ficam como estão.</summary>
    public static string LowerFirst(string text) =>
        text.Length > 1 && char.IsUpper(text[0]) && text[0] != 'Ø' && (char.IsLower(text[1]) || text[1] == ' ') ? char.ToLowerInvariant(text[0]) + text[1..] : text;
}

/// <summary>
/// O que a tela já calculou e a lista usa. Nada é recalculado aqui; null = não conferido (e a lista diz isso, menos com
/// <see cref="Calculating"/>, quando o resultado ainda vai chegar).
/// </summary>
public sealed record CamWarningInput(CamJob Job, JobBuild Build)
{
    public MachineProfile? Machine { get; init; }

    public ToolBank? Bank { get; init; }

    /// <summary>Peça × bruto depois de cada operação.</summary>
    public IReadOnlyList<CamStockCompareSummary>? Compare { get; init; }

    /// <summary>Linhas dos G00 no material na simulação do programa inteiro.</summary>
    public IReadOnlyList<int>? RapidsInStock { get; init; }

    public IReadOnlyList<CamHolderResult>? Holder { get; init; }

    /// <summary>
    /// CONFERIDOR-01: o resultado do conferidor (<see cref="PathCheck.Run"/>); as respostas dele valem no lugar de
    /// <see cref="RapidsInStock"/> e <see cref="Holder"/>.
    /// </summary>
    public PathReport? Path { get; init; }

    /// <summary>Sobra no fim do programa (null = quem chama não confere sobra: nenhuma linha).</summary>
    public CamLeftoverCheck? Leftover { get; init; }

    /// <summary>Bruto por operação: G00 no material e "começar no material" de cada uma.</summary>
    public IReadOnlyList<CamStockState>? States { get; init; }

    /// <summary>Lembretes que só a tela sabe (peça achada ao lado do trabalho, limite da simulação).</summary>
    public IReadOnlyList<string> Reminders { get; init; } = [];

    /// <summary>O cálculo do material ainda roda: o que falta dele não é "não conferido".</summary>
    public bool Calculating { get; init; }

    /// <summary>O bruto por operação ainda não voltou: o desbaste de resto sem trajetória espera por ele, não é falta.</summary>
    public bool StockPending { get; init; }

    /// <summary>STEP-PRECISAO-01: dizer que o acabamento 3D de peça em STL tem a precisão do arquivo.</summary>
    public bool StlPrecision { get; init; }
}

/// <summary>
/// CAM-AVISOS-01: a lista única de mensagens da fresa, já classificada e em ordem (falta, grave, conferir, não conferido, lembrete, conferido).
/// A regra e a tabela aprovadas estão em <c>docs/tarefas/CAM-AVISOS-01.md</c>. Só informa: nada aqui muda o G-code.
/// </summary>
public static partial class CamWarnings
{
    /// <summary><see cref="CamWarning.Target"/> que leva à escolha da ferramenta no armário.</summary>
    public const string ToolTarget = "tool";

    /// <summary><see cref="CamWarning.Target"/> que leva ao passe em Z.</summary>
    public const string StepTarget = "step";

    /// <summary><see cref="CamWarning.Target"/> que leva à rotação.</summary>
    public const string SpindleTarget = "spindle";

    /// <summary><see cref="CamWarning.Target"/> que abre o armário (falta um dado da ferramenta).</summary>
    public const string CabinetTarget = "cabinet";

    public const string ChooseTool = "Escolha a ferramenta no armário";

    private const string PlaceMachine = "Máquina";
    private const string PlaceCabinet = "Armário";
    private const string PlaceProgram = "Programa";

    // trechos dos textos do pós e do "começar no material" que dizem a classe (os testes conferem com o texto de verdade)
    private const string SameToolTwoDiameters = " aparece com diâmetros diferentes ";
    private const string DoesNotReturn = " NÃO volta a 0° no fim";
    private const string NotApplied = "começar no material não aplicado";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.###", Br);

    private static CamWarning Op(CamWarningLevel level, int operation, string text, string target = "op", string? detail = null) =>
        new(level, text, target) { Operations = [operation], Detail = detail };

    public static IReadOnlyList<CamWarning> List(CamWarningInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var list = new List<CamWarning>();
        bool any = input.Job.Operations.Any(o => o.Enabled);
        list.AddRange(JobData(input.Job));
        list.AddRange(Incomplete(input));
        list.AddRange(BuildErrors(input, list));
        if (any)
        {
            list.AddRange(Cabinet(input));
            list.AddRange(StepDown(input));
            list.AddRange(Spindle(input));
        }

        int[] incomplete = [.. NotGenerated(input)];
        list.AddRange(Simulated(input, incomplete));
        list.AddRange(Program(input));
        list.AddRange(OfFixture(input.Job, input.Machine));
        list.AddRange(OperationNotes(input, incomplete.Length > 0 ? incomplete[0] : int.MaxValue));
        list.AddRange(input.Reminders.Select(r => new CamWarning(CamWarningLevel.Reminder, r)));
        return Sort(list);
    }

    /// <summary>CAM-FIXACOES-01: o que conferir na fixação aberta por causa das outras.</summary>
    public static IEnumerable<CamWarning> OfFixture(CamJob job, MachineProfile? machine) =>
        CamFixtures.Warnings(job, machine).Select(f => f.Operation is { } at ? Op(CamWarningLevel.Check, at, f.Text) : new CamWarning(CamWarningLevel.Check, f.Text, "fixation"));

    /// <summary>Lembrete igual em várias operações vira uma linha; depois ordena por classe e operação (o resto fica na ordem em que entrou).</summary>
    private static List<CamWarning> Sort(List<CamWarning> list) =>
    [
        .. list.Where(w => w.Level != CamWarningLevel.Reminder)
            .Concat(list.Where(w => w.Level == CamWarningLevel.Reminder).GroupBy(w => (w.Text, w.Detail))
                .Select(g => g.First() with { Operations = [.. g.SelectMany(w => w.Operations).Distinct().Order()] }))
            .OrderBy(w => w.Level).ThenBy(w => w.Operation ?? int.MaxValue),
    ];

    /// <summary>Quantas de cada classe a operação tem.</summary>
    public static int Count(IEnumerable<CamWarning> list, CamWarningLevel level, int? operation = null) =>
        list.Count(w => w.Level == level && (operation is not { } i || w.Operations.Contains(i)));

    /// <summary>"1 grave · 1 falta para gerar · 4 para conferir · 2 não conferidos"; vazio quando não há nada disso (lembrete não conta).</summary>
    public static string Summary(IEnumerable<CamWarning> list)
    {
        var all = list.ToList();
        int grave = Count(all, CamWarningLevel.Grave), missing = Count(all, CamWarningLevel.Missing), check = Count(all, CamWarningLevel.Check);
        int blind = Count(all, CamWarningLevel.NotChecked);
        return string.Join(" · ", new[]
        {
            grave == 0 ? null : grave == 1 ? "1 grave" : $"{grave} graves",
            missing == 0 ? null : missing == 1 ? "1 falta para gerar" : $"{missing} faltas para gerar",
            check == 0 ? null : $"{check} para conferir",
            blind == 0 ? null : blind == 1 ? "1 não conferido" : $"{blind} não conferidos",
        }.OfType<string>());
    }

    public static string ReminderCount(int n) => n == 1 ? "1 lembrete" : $"{n} lembretes";

    // ---------------------------------------------------------------- falta para gerar

    /// <summary>Peça, bruto, zero, fixação e programa.</summary>
    private static IEnumerable<CamWarning> JobData(CamJob job)
    {
        if (!CamJobInfo.HasPart(job))
        {
            yield return new CamWarning(CamWarningLevel.Missing, "Falta a peça (abra um DXF, um STEP ou desenhe uma forma)", "part");
        }

        StockCheck stock = CamJobStock.Check(job);
        string? problem = stock.NotDefined ? CamFixtures.Index(job) > 0 ? CamFixtures.StockPending : CamJobInfo.StockMissing
            : CamJobStock.IncompleteReason(stock) is { } why ? CamJobStock.IncompletePrefix + ": " + why
            : CamJobStock.PartFit(job, stock);
        if (problem is not null)
        {
            yield return new CamWarning(CamWarningLevel.Missing, problem, "stock");
        }
        else if (CamJobInfo.HasPart(job))
        {
            yield return new CamWarning(CamWarningLevel.Ok, "Peça e bruto informados");
        }

        foreach (string f in CamFixtures.OwnProblems(job))
        {
            yield return new CamWarning(CamWarningLevel.Missing, f, "fixation");
        }

        IReadOnlyList<string> zero = CamJobZero.Problems(job);
        foreach (string z in zero)
        {
            yield return new CamWarning(CamWarningLevel.Missing, z, "zero");
        }

        if (CamRotaryCenter.Unchecked(job))
        {
            yield return new CamWarning(CamWarningLevel.NotChecked, CamRotaryCenter.NotChecked, "zero");
        }

        if (CamJobSides.Reminder(job) is { } sides)
        {
            yield return new CamWarning(CamWarningLevel.Reminder, sides, "zero");
        }

        if (job.Fixture is null)
        {
            yield return new CamWarning(CamWarningLevel.Check, CamJobInfo.FixtureMissing, "fixation");
        }
        else if (zero.Count == 0)
        {
            yield return new CamWarning(CamWarningLevel.Ok, "Zero e fixação informados");
        }

        IReadOnlyList<string> program = CamJobProgram.Problems(job);
        foreach (string p in program)
        {
            yield return new CamWarning(CamWarningLevel.Missing, p, "program") { Place = PlaceProgram };
        }

        IReadOnlyList<string> odd = CamJobProgram.Warnings(job);
        foreach (string w in odd)
        {
            yield return new CamWarning(CamWarningLevel.Check, w, "program") { Place = PlaceProgram };
        }

        if (program.Count == 0 && odd.Count == 0)
        {
            string number = CamJobProgram.NeedsProgramNumber(job.Dialect) ? $", nº {job.ProgramNumber}" : "";
            yield return new CamWarning(CamWarningLevel.Ok, $"Programa ({job.Dialect}{number}, G{job.WorkOffset})");
        }

        int on = job.Operations.Count(o => o.Enabled);
        if (on == 0)
        {
            yield return new CamWarning(CamWarningLevel.Missing, job.Operations.Count == 0 ? "Nenhuma operação" : "Nenhuma operação ligada", "newOp");
        }
    }

    /// <summary>Campos que a escolha da ferramenta preenche: sem ela, não são outra falta.</summary>
    private static bool FromTool(CamOperationSpec s, string field) =>
        field is CamJobInfo.ToolNumberField or CamJobInfo.DiameterField or CamJobInfo.SpindleField or CamJobInfo.TipAngleField or ToolBankPick.FeedZField
        || field == ToolBankPick.FeedXYField(s);

    /// <summary>Desbaste de resto esperando o material das operações anteriores, ou acabamento 3D esperando a leitura fina da peça: não é falta, a trajetória ainda vai sair.</summary>
    private static bool WaitsStock(CamWarningInput input, JobOpResult r) =>
        CamJobBuilder.WaitsFine(r) || (input.StockPending && CamJobBuilder.WaitsRest(r));

    /// <summary>Operações ligadas sem trajetória: a simulação para na primeira delas.</summary>
    private static IEnumerable<int> NotGenerated(CamWarningInput input) =>
        input.Build.Items.Where(r => !r.Ok && !WaitsStock(input, r)).Select(r => r.Index).Order();

    /// <summary>O que falta em cada operação ligada: uma linha por falta de verdade (sem ferramenta = uma só).</summary>
    private static IEnumerable<CamWarning> Incomplete(CamWarningInput input)
    {
        CamJob job = input.Job;
        var outside = ToolBankPick.OutsideCabinet(job, input.Bank).ToDictionary(e => e.Index, e => e.Error);
        bool ok = true;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            if (s.Tool.F is null)
            {
                ok = false;
                string[] others = [.. CamJobInfo.MissingFields(s).Concat(CamJobInfo.InvalidFields(s)).Where(f => !FromTool(s, f))];
                yield return Op(CamWarningLevel.Missing, i, ChooseTool + (others.Length == 0 ? "" : $". Depois, falta {string.Join(", ", others)}"), ToolTarget);
                continue;
            }

            if (outside.TryGetValue(i, out string? error))
            {
                ok = false;
                yield return Op(CamWarningLevel.Missing, i, UpperFirst(error[(error.LastIndexOf(": ", StringComparison.Ordinal) + 2)..]).TrimEnd('.'), ToolTarget);
            }

            if (CamJobInfo.MissingError(s) is { } missing)
            {
                ok = false;
                yield return Op(CamWarningLevel.Missing, i, missing);
            }
            else if (i < input.Build.Items.Count && !input.Build.Items[i].Ok)
            {
                ok = false;
                // o centro do giro é falta do trabalho e já saiu uma vez
                if (!WaitsStock(input, input.Build.Items[i]) && (input.Build.Items[i].Error is not { } e || !CamRotaryCenter.IsProblem(e)))
                {
                    yield return Op(CamWarningLevel.Missing, i, input.Build.Items[i].Error ?? "Não foi possível gerar");
                }
            }

            if (CamJobInfo.SpindleWarning(s.Tool.SpindleRpm, input.Machine?.MaxSpindleRpm) is { } fast && !CamJobInfo.Unknown(s, CamJobInfo.SpindleField))
            {
                ok = false;
                yield return Op(CamWarningLevel.Missing, i, $"Rotação acima do fuso ({N(s.Tool.SpindleRpm)} rpm)", SpindleTarget, fast.TrimEnd('.'));
            }
        }

        int on = job.Operations.Count(o => o.Enabled);
        if (ok && on > 0)
        {
            yield return new CamWarning(CamWarningLevel.Ok, on == 1 ? "1 operação completa" : $"{on} operações completas") { Operations = [] };
        }
    }

    /// <summary>"Operação 3: falta…" sem o começo, que a etiqueta já diz.</summary>
    private static string Bare(string error)
    {
        int at = error.StartsWith("Operação ", StringComparison.Ordinal) ? error.IndexOf(": ", StringComparison.Ordinal) : -1;
        return UpperFirst(at < 0 ? error : error[(at + 2)..]).TrimEnd('.');
    }

    private static string UpperFirst(string text) => text.Length == 0 ? text : char.ToUpper(text[0], Br) + text[1..];

    /// <summary>Erro do programa que não é de uma operação só (dois F no mesmo T, eixo que não volta a 0°).</summary>
    private static IEnumerable<CamWarning> BuildErrors(CamWarningInput input, List<CamWarning> before)
    {
        if (before.Any(w => w.Level == CamWarningLevel.Missing && w.Operation is null))
        {
            return []; // peça, zero, programa ou operação: o erro do gerador só repetiria
        }

        return [.. input.Build.Errors.Where(e => !IsOperationError(e)).Select(e => new CamWarning(CamWarningLevel.Missing, e.TrimEnd('.')) { Place = PlaceProgram }),
            // trabalho com dado faltando na operação (sem percurso nenhum)
            .. input.Build.Items.Count > 0 ? [] : input.Build.Errors.Where(IsOperationError).Where(e => !before.Any(w => w.Level == CamWarningLevel.Missing && w.Operation == NumberOf(e)))
                .Select(e => Op(CamWarningLevel.Missing, NumberOf(e)!.Value, Bare(e)))];
    }

    private static bool IsOperationError(string e) => NumberOf(e) is not null;

    /// <summary>"Operação 3: …" → 2 (índice).</summary>
    private static int? NumberOf(string e)
    {
        const string start = "Operação ";
        if (!e.StartsWith(start, StringComparison.Ordinal))
        {
            return null;
        }

        int end = start.Length;
        while (end < e.Length && char.IsAsciiDigit(e[end]))
        {
            end++;
        }

        return int.TryParse(e.AsSpan(start.Length, end - start.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 ? n - 1 : null;
    }

    // ---------------------------------------------------------------- ferramenta, passe e rotação

    private static IReadOnlyList<CamWarning> Cabinet(CamWarningInput input)
    {
        CamJob job = input.Job;
        var outside = ToolBankPick.OutsideCabinet(job, input.Bank).Select(e => e.Index).ToHashSet();
        var bad = new List<CamWarning>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled || outside.Contains(i) || ToolBankPick.Conflict(s, input.Bank) is not { } conflict)
            {
                continue;
            }

            bool diameter = ToolBankPick.Find(s.Tool, input.Bank) is { Diameter: { } d } && !CamJobInfo.Unknown(s, CamJobInfo.DiameterField) && Math.Abs(d - s.Tool.Diameter) > 1e-6;
            bad.Add(Op(diameter ? CamWarningLevel.Grave : CamWarningLevel.Check, i, conflict.TrimEnd('.'), ToolTarget));
        }

        if (bad.Count == 0 && outside.Count == 0)
        {
            bad.Add(new CamWarning(CamWarningLevel.Ok, "Ferramentas conferem com o armário (F, nome e Ø)"));
        }

        // o mesmo T com dois Ø: o corretor e o raio do controle seriam os mesmos
        foreach (string t in CamPost.Check(input.Build.Operations).Where(w => w.Contains(SameToolTwoDiameters, StringComparison.Ordinal)))
        {
            bad.Add(new CamWarning(CamWarningLevel.Grave, t.TrimEnd('.')) { Place = PlaceCabinet });
        }

        return bad;
    }

    /// <summary>Operações em que o passe em Z corta com o comprimento da fresa (furação usa bicada; chanfro e acabamento 3D não usam).</summary>
    private static bool UsesStepDown(JobOpKind k) => k is JobOpKind.Contour or JobOpKind.Pocket or JobOpKind.Facing or JobOpKind.Rough3D or JobOpKind.WrapText;

    /// <summary>Passe em Z e parede contra o comprimento de corte da ferramenta.</summary>
    private static IReadOnlyList<CamWarning> StepDown(CamWarningInput input)
    {
        CamJob job = input.Job;
        var bad = new List<CamWarning>();
        var unknown = new List<int>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled || CamJobInfo.MissingError(s) is not null)
            {
                continue;
            }

            if (Wall(input, i, s) is { } wall)
            {
                bad.Add(wall);
            }

            if (!UsesStepDown(s.Kind) || s.Levels.StepDown <= 0 || s.Tool.F is null)
            {
                continue;
            }

            if (ToolBankPick.Find(s.Tool, input.Bank)?.CuttingLength is not { } length || length <= 0)
            {
                unknown.Add(i);
                continue;
            }

            // o passe de verdade nunca é maior que a profundidade toda; no adaptativo o digitado já trava o programa (CAM-ADAPT-01c)
            double depth = s.Levels.TopZ - s.Levels.BottomZ;
            double pass = depth > 0 && s.PocketParams?.Strategy != PocketStrategy.Adaptive ? Math.Min(s.Levels.StepDown, depth) : s.Levels.StepDown;
            if (pass > length + 1e-9)
            {
                bad.Add(Op(CamWarningLevel.Grave, i, $"Passe em Z de {N(pass)} mm é maior que o comprimento de corte ({N(length)} mm)", StepTarget));
            }
        }

        if (unknown.Count > 0)
        {
            bad.Add(new CamWarning(CamWarningLevel.Check, $"Passe em Z não conferido (sem comprimento de corte no armário): op. {string.Join(", ", unknown.Select(i => i + 1))}") { Place = PlaceCabinet });
        }

        return bad.Count > 0 ? bad : [new CamWarning(CamWarningLevel.Ok, "Passe em Z dentro do comprimento de corte")];
    }

    /// <summary>
    /// FLANGE-AVISOS-01: parede mais alta que o corte da ferramenta. Pelo material simulado antes da operação é grave; sem ele (voxels,
    /// bruto não calculado) só dá para olhar a profundidade digitada, do topo ao fundo da operação: conferir.
    /// </summary>
    private static CamWarning? Wall(CamWarningInput input, int index, CamOperationSpec s)
    {
        if (CamStockTimeline.CuttingLengthOf(s, input.Bank) is not { } length)
        {
            return null;
        }

        if (input.Holder?.FirstOrDefault(r => r.Index == index) is { State: not CamHolderState.NoState } done)
        {
            return done.Wall is { } wall ? Op(CamWarningLevel.Grave, index, UpperFirst(CamJobValidation.WallText(s, wall, length))) : null;
        }

        double depth = s.Levels.TopZ - s.Levels.BottomZ;
        return !input.Calculating && depth > length + 0.01
            ? Op(CamWarningLevel.Check, index, $"Profundidade de {N(depth)} mm passa do comprimento de corte ({N(length)} mm)") : null;
    }

    private static IEnumerable<CamWarning> Spindle(CamWarningInput input)
    {
        if (input.Machine?.MaxSpindleRpm is null)
        {
            yield return new CamWarning(CamWarningLevel.Check, "Rotação não conferida: a máquina não tem limite do fuso") { Place = PlaceMachine };
        }
        else if (CamJobInfo.OverSpindle(input.Job, input.Machine.MaxSpindleRpm).Count == 0)
        {
            yield return new CamWarning(CamWarningLevel.Ok, "Rotação dentro do fuso");
        }

        if (CamJobInfo.MachineControlWarning(input.Machine, input.Job.Dialect) is { } control)
        {
            yield return new CamWarning(CamWarningLevel.Check, control) { Place = PlaceMachine };
        }
    }

    // ---------------------------------------------------------------- avisos que saem do percurso

    /// <summary>Avisos do programa inteiro (eixo rotativo), só com ele completo: pela metade, o fim não é o fim.</summary>
    private static IEnumerable<CamWarning> Program(CamWarningInput input) => !input.Build.Ok ? []
        : CamPost.Check(input.Build.Operations, input.Machine).Where(w => !w.Contains(SameToolTwoDiameters, StringComparison.Ordinal))
            .Select(w => new CamWarning(w.Contains(DoesNotReturn, StringComparison.Ordinal) ? CamWarningLevel.Grave : CamWarningLevel.Check, w) { Place = PlaceMachine });

    /// <param name="stop">Primeira operação sem trajetória: daí em diante não há material simulado.</param>
    private static IEnumerable<CamWarning> OperationNotes(CamWarningInput input, int stop)
    {
        if (input.Job.PartStep is { } file && CamJobPart.IsStl(file.Path) && input.StlPrecision)
        {
            foreach (int i in Enumerable.Range(0, input.Job.Operations.Count).Where(i => input.Job.Operations[i].Enabled && CamFinePart.Applies(input.Job.Operations[i])))
            {
                yield return Op(CamWarningLevel.Check, i, CamSurface3D.StlPrecision);
            }
        }

        CamLeftoverResult? end = input.Leftover is { TopOnly: false, End: { } done } ? done : null;
        foreach (JobOpResult r in input.Build.Items.Where(r => !r.Skipped && r.Result?.Operation is not null))
        {
            CamOperationSpec s = input.Job.Operations[r.Index];
            bool? left = r.Index < stop ? end?.Operations.Any(o => o.Operation == r.Index) : null;
            foreach (string w in r.Result!.Operation!.Warnings)
            {
                if (left == true && w.StartsWith(PocketLeftover.Prefix, StringComparison.Ordinal))
                {
                    continue; // a simulação já acusa a operação: a conta do bolsão em anéis não repete
                }

                yield return s is { Kind: JobOpKind.Drilling, Drill: { TipThrough: true } d } && w == CamJobInfo.DrillThroughNote(d, s.Tool.Diameter)
                    ? Op(CamWarningLevel.Check, r.Index, $"A broca passa {d.BelowBottom(s.Tool.Diameter).ToString("0.##", Br)} mm abaixo do fundo: confira a mesa e o calço")
                    : Op(WithinPlungeLimit(input, r.Index, s, w) ? CamWarningLevel.Reminder : Classify(w, left == false), r.Index, w);
            }
        }

        foreach (CamStockState st in input.States ?? [])
        {
            if (st.StartNote is { } note && st.Index < input.Job.Operations.Count && input.Job.Operations[st.Index].Enabled)
            {
                yield return Op(st.Start is { Adjusted: true } ? CamWarningLevel.Reminder : CamWarningLevel.Check, st.Index, note);
            }
        }

        if (input.States is null && !input.Calculating)
        {
            // sem bruto por operação, o gerador diz que ficou o topo digitado
            foreach (string note in input.Build.Warnings.Where(w => w.Contains(NotApplied, StringComparison.Ordinal) && NumberOf(w) is not null))
            {
                yield return Op(CamWarningLevel.Check, NumberOf(note)!.Value, UpperFirst(note[(note.IndexOf(": ", StringComparison.Ordinal) + 2)..]));
            }
        }
    }

    /// <summary>
    /// CAM-DESBASTE-ENTRADAS-01: o aviso de entrada a prumo vira lembrete quando a operação tem limite e a simulação não achou descida acima dele.
    /// </summary>
    private static bool WithinPlungeLimit(CamWarningInput input, int index, CamOperationSpec s, string text) =>
        s.Surface3D is { PlungeLimit: > 0, Rest: null }
        && (text.StartsWith("Entrada a prumo em ", StringComparison.Ordinal) || text.StartsWith("Passada na superfície depois dos níveis", StringComparison.Ordinal))
        && input.Path?[PathQuestion.Plunge] is { Unchecked: null } plunge && plunge.Findings.All(f => f.Operation != index);

    /// <summary>Começo dos textos que só explicam a operação (L1 a L9 e L14 da ficha).</summary>
    private static readonly string[] ReminderStarts =
    [
        "Desbaste adaptativo: simule antes de rodar", "Bolsão sem ilhas:", "Bolsão com ilhas:", "Bolsão em zigue-zague:",
        "Desbaste por níveis com fresa", "Área em XY = ", "Bruto = prisma do tamanho do modelo", "A descida de cada trecho é vertical sobre material já retirado",
        "Fresa esférica D", "Limite: contorno ", CamSurface3D.FacesWarning, "Entrada em rampa de ", "Entrada em hélice ", "Chanfro: considera ponta afiada", "Desbaste de resto: ", Cam3D.SurfaceRest.Prefix, Cam3D.SurfaceZLevels.Note,
        "A ferramenta é mais larga que a peça",
    ];

    /// <summary>Material que o percurso deixa (C5): vira lembrete quando a simulação do fim do programa não acha sobra na operação.</summary>
    private static readonly string[] MaterialStarts = [PocketLeftover.Prefix, "Sem volta na parede:", "Sem volta na ilha:", "Volta na parede:"];

    /// <summary>Classe de um aviso do percurso. Texto fora das listas é Conferir: nunca nasce como lembrete.</summary>
    internal static CamWarningLevel Classify(string text, bool simulatedClean)
    {
        bool Starts(string[] list) => list.Any(k => text.StartsWith(k, StringComparison.Ordinal));
        return Starts(ReminderStarts) || text.Contains(" níveis de corte, passo em Z até ", StringComparison.Ordinal) || (simulatedClean && Starts(MaterialStarts))
            ? CamWarningLevel.Reminder : CamWarningLevel.Check;
    }
}
