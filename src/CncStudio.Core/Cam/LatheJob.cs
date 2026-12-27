using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>Tipo da operação de torno guardada no Trabalho.</summary>
public enum LatheOpKind { Turning, Facing, Drilling, Threading, Grooving, FaceGrooving, Parting }

/// <summary>Faceamento: Ø do bruto, Ø interno (0 = até o centro), Z da face do bruto e da face pronta, passe em Z e avanço (mm/rot).</summary>
public sealed record FacingSpec(double StockDiameter, double InnerDiameter, double StockFaceZ, double FinalFaceZ, double DepthOfCut, double Feed);

/// <summary>Furação axial: Z da face, Z do fundo, bicada e avanço (mm/rot).</summary>
public sealed record LatheDrillSpec(double TopZ, double BottomZ, double Peck, double Feed);

/// <summary>
/// Operação do Trabalho de torno: só os <b>parâmetros</b>. O percurso e o programa são gerados de novo por <see cref="LatheJobBuilder"/>.
/// Só o campo do <see cref="Kind"/> escolhido é usado. <see cref="SafeDiameter"/>: Ø seguro para a troca de ferramenta.
/// </summary>
public sealed record LatheOperationSpec(LatheOpKind Kind, LatheTool Tool) : ICamTreeOperation<LatheOperationSpec>
{
    public bool Enabled { get; init; } = true;

    /// <summary>CAM-TORNO-PADRAO-01: grupo da árvore (<see cref="CamOperationGroup.Id"/>); null = solta. Só organiza.</summary>
    public int? Group { get; init; }

    /// <summary>CAM-TORNO-PADRAO-01: cor da operação na árvore, no Perfil e no 3D; null = ainda sem cor.</summary>
    public int? Color { get; init; }

    /// <summary>
    /// Cor de cada tipo, na mesma lista da fresa: faceamento, externo (contorno), interno (mandrilamento), furação, rosca, canais (ranhura)
    /// e sangramento (gravação, que o torno não tem).
    /// </summary>
    int ICamTreeOperation<LatheOperationSpec>.KindColor => Kind switch
    {
        LatheOpKind.Facing => 0,
        LatheOpKind.Turning => IsInternal ? 8 : 2,
        LatheOpKind.Drilling => 3,
        LatheOpKind.Threading => 4,
        LatheOpKind.Grooving or LatheOpKind.FaceGrooving => 7,
        _ => 9,
    };

    LatheOperationSpec ICamTreeOperation<LatheOperationSpec>.WithTree(bool enabled, int? group, int? color) => this with { Enabled = enabled, Group = group, Color = color };

    public string Label { get; init; } = "";

    public double SafeZ { get; init; } = 50;

    public double SafeDiameter { get; init; } = 80;

    /// <summary>Folga de aproximação (mm).</summary>
    public double Clearance { get; init; } = 2;

    /// <summary>TORNO-VINCULOS-01: ordem do rápido na chegada e na saída.</summary>
    public LatheRapidOrder ApproachOrder { get; init; }

    public LatheRapidOrder ExitOrder { get; init; }

    /// <summary>A ordem do rápido vale nesta operação? Canal, canal de face e sangramento têm caminho fixo.</summary>
    public bool AllowsRapidOrder => Kind is LatheOpKind.Turning or LatheOpKind.Facing or LatheOpKind.Drilling or LatheOpKind.Threading;

    public TurningParams? Turning { get; init; }

    public FacingSpec? Facing { get; init; }

    public LatheDrillSpec? Drill { get; init; }

    public ThreadingParams? Thread { get; init; }

    public GroovingParams? Groove { get; init; }

    /// <summary>Canal de face (TORNO-T2).</summary>
    public FaceGroovingParams? FaceGroove { get; init; }

    /// <summary>Sangramento (TORNO-T3).</summary>
    public PartingParams? Parting { get; init; }

    /// <summary>
    /// Campos (nome como na tela) que o usuário deixou vazios ou com texto (UX-04e, a regra do CAM-12 da fresa): a operação fica
    /// Incompleta e não gera (<see cref="LatheJobInfo.MissingError"/>), e o número antigo guardado não vale. Vai para o arquivo
    /// (chave "missing", TORNO-T1); Salvar nunca trava por campo vazio.
    /// </summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    /// <summary>Interno (barra, rosca ou canal interno)?</summary>
    public bool IsInternal => Kind switch
    {
        LatheOpKind.Turning => Turning?.Internal == true,
        LatheOpKind.Threading => Thread?.Internal == true,
        LatheOpKind.Grooving => Groove?.Internal == true,
        _ => false,
    };
}

/// <summary>
/// Bruto do Trabalho de torno (TORNO-T1): barra com Ø, comprimento e o Z da face do bruto (no referencial do perfil), todos
/// digitados e opcionais (null = não informado; nada suposto). Não entra no G-code: serve às operações novas e ao pacote do Code.
/// TORNO-PERFIL-02: <see cref="Tube"/> = tubo, com o <see cref="InnerDiameter"/> obrigatório para gerar. Voltar a maciço guarda o Ø
/// interno na memória, mas ele não vai para o arquivo nem trava nada.
/// </summary>
public sealed record LatheJobStock(double? Diameter = null, double? Length = null, double? FaceZ = null)
{
    /// <summary>TORNO-PERFIL-02: tubo (true) ou barra maciça (false).</summary>
    public bool Tube { get; init; }

    /// <summary>TORNO-PERFIL-02: Ø interno do tubo (null = não informado). Só vale com <see cref="Tube"/>.</summary>
    public double? InnerDiameter { get; init; }

    /// <summary>Nada informado (não vai para o arquivo).</summary>
    public bool IsEmpty => Diameter is null && Length is null && FaceZ is null && !Tube;

    /// <summary>Motivo de um valor inválido (null = vale): Ø e comprimento informados precisam ser maiores que zero.</summary>
    public string? Validate()
    {
        static bool Bad(double? v) => v is { } x && !(double.IsFinite(x) && x > 0);
        if (Bad(Diameter))
        {
            return "O Ø do bruto precisa ser maior que zero (ou deixe em branco).";
        }

        if (Bad(Length))
        {
            return "O comprimento do bruto precisa ser maior que zero (ou deixe em branco).";
        }

        if (Tube && Bad(InnerDiameter))
        {
            return "O Ø interno do tubo precisa ser maior que zero.";
        }

        if (Tube && InnerDiameter is { } inner && Diameter is { } outer && inner >= outer)
        {
            return "O Ø interno do tubo precisa ser menor que o Ø externo.";
        }

        return FaceZ is { } z && !double.IsFinite(z) ? "O Z da face do bruto precisa ser um número (ou deixe em branco)." : null;
    }
}

/// <summary>
/// Trabalho (Job) de torno do CAM: perfil da peça (Z × raio), comando, números do programa e as operações em ordem.
/// É o que se salva e se abre; o programa nasce dele (<see cref="LatheJobBuilder"/>).
/// </summary>
public sealed class LatheJob : ICamTreeJob<LatheOperationSpec>
{
    public const int CurrentVersion = 1;

    public string Name { get; set; } = "TORNO";

    public CamDialect Dialect { get; set; } = CamDialect.Fanuc;

    /// <summary>
    /// Número do programa (null = vazio: trava Gerar e Enviar no Fanuc, <see cref="LatheJobProgram"/>). O valor de fábrica só existe
    /// para o código antigo e os arquivos antigos; a tela cria o trabalho com <see cref="Blank"/> (TORNO-T1: nada suposto).
    /// </summary>
    public int? ProgramNumber { get; set; } = 1002;

    /// <summary>Zero de peça G5x (null = vazio: trava Gerar e Enviar).</summary>
    public int? WorkOffset { get; set; } = 54;

    /// <summary>Refrigeração ligada ou desligada (null = não escolhida: trava Gerar e Enviar).</summary>
    public bool? Coolant { get; set; } = true;

    /// <summary>Bruto do trabalho (TORNO-T1), digitado; null = não informado. As operações novas nascem com o Ø dele.</summary>
    public LatheJobStock? Stock { get; set; }

    /// <summary>Trabalho novo da tela: Programa nº, G5x e refrigeração vazios (nada suposto).</summary>
    public static LatheJob Blank(string name = "TORNO") => new() { Name = name, ProgramNumber = null, WorkOffset = null, Coolant = null };

    /// <summary>Perfil da peça: o contorno de fora (null = ainda não definido).</summary>
    public LatheProfile? Profile { get; set; }

    /// <summary>TORNO-PERFIL-01: furo da peça, da face rumo ao fundo (null = não há).</summary>
    public LatheProfile? Bore { get; set; }

    /// <summary>TORNO-PERFIL-01: face da frente, do contorno de fora para o furo (null = não há). Só desenho: o Faceamento não usa.</summary>
    public LatheProfile? FaceProfile { get; set; }

    /// <summary>Z0 do programa (TORNO-T5): face pronta ou face oposta; null = Z0 do perfil (arquivo antigo, programa igual).</summary>
    public LatheZeroFace? ZeroFace { get; set; }

    /// <summary>TORNO-3D-01: de onde veio o perfil, quando foi de um modelo 3D (null = DXF, pontos ou arquivo antigo).</summary>
    public LatheModelSource? Model { get; set; }

    /// <summary>Fixação da peça (null = não informada). Só informativa: não entra no programa.</summary>
    public LatheFixation? Fixation { get; set; }

    public List<LatheOperationSpec> Operations { get; } = [];

    /// <summary>CAM-TORNO-PADRAO-01: grupos da árvore, como na fresa. Vazio = operações soltas. O CAM nunca cria grupo sozinho.</summary>
    public List<CamOperationGroup> Groups { get; } = [];

    /// <summary>CAM-TORNO-PADRAO-01: cria um grupo no fim; com sangramento por último, antes dele, para o grupo poder receber operações.</summary>
    public int AddGroup()
    {
        int id = CamOperationGroups.Add(this);
        if (Operations.Count > 0 && Operations[^1].Kind == LatheOpKind.Parting)
        {
            // passa também pelos grupos vazios que já estavam depois dele
            int parting = Operations.Count - 1;
            while (CamOperationGroups.Blocks(this).TakeWhile(b => b.Group?.Id != id).Any(b => b.Operations.Contains(parting))
                && CamOperationGroups.StepGroup(this, id, -1) is not null)
            {
            }
        }

        return id;
    }

    /// <summary>
    /// CAM-TORNO-PADRAO-01: faz uma mudança de lugar de <see cref="CamOperationGroups"/>, mas só se o sangramento continuar por último
    /// (TORNO-T3): senão volta tudo e <paramref name="error"/> diz o motivo. Devolve a nova ordem, ou null se nada mudou.
    /// </summary>
    public IReadOnlyList<int>? Reorder(Func<LatheJob, IReadOnlyList<int>?> move, out string? error)
    {
        ArgumentNullException.ThrowIfNull(move);
        error = null;
        LatheOperationSpec[] operations = [.. Operations];
        CamOperationGroup[] groups = [.. Groups];
        IReadOnlyList<int>? order = move(this);
        bool afterParting = LatheParting.FirstAfterParting(Operations) is not null && LatheParting.FirstAfterParting(operations) is null;
        if (order is not null && !afterParting)
        {
            return order;
        }

        Operations.Clear();
        Operations.AddRange(operations);
        Groups.Clear();
        Groups.AddRange(groups);
        error = afterParting ? LatheParting.LastOperation : null;
        return null;
    }

    /// <summary>
    /// CAM-TORNO-PADRAO-01: ▲ ▼ da aba Sequência: troca a operação com a vizinha. Usa os mesmos passos da árvore; o passo que só entra ou
    /// sai de um grupo, sem trocar a ordem, não conta.
    /// </summary>
    public IReadOnlyList<int>? StepInOrder(int index, int delta, out string? error) => Reorder(job =>
    {
        IReadOnlyList<int>? order;
        do
        {
            order = CamOperationGroups.Step(job, index, delta);
        }
        while (order is not null && order[index] == index);

        return order;
    }, out error);

    /// <summary>
    /// TORNO-PERFIL-01: contorno que a operação de torneamento usa: externo = <see cref="Profile"/>; interno = <see cref="Bore"/>.
    /// Interno sem furo e sem região (arquivo antigo) usa o <see cref="Profile"/> como antes; interno sem furo com região = null (erro).
    /// </summary>
    public LatheProfile? ContourFor(LatheOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (!s.IsInternal)
        {
            return Profile;
        }

        return Bore ?? (s.Turning?.Region is { IsFull: false } ? null : Profile);
    }

    public bool MoveOperation(int from, int to)
    {
        if (from < 0 || from >= Operations.Count || to < 0 || to >= Operations.Count)
        {
            return false;
        }

        LatheOperationSpec spec = Operations[from];
        Operations.RemoveAt(from);
        Operations.Insert(to, spec);
        return true;
    }

    /// <summary>
    /// TORNO-PERFIL-02: move a operação de <paramref name="from"/> para <paramref name="to"/> se o sangramento continuar por último
    /// (TORNO-T3). Recusa com <see cref="LatheParting.LastOperation"/> e não mexe em nada.
    /// </summary>
    public bool TryMoveOperation(int from, int to, out string? error)
    {
        error = null;
        if (from < 0 || from >= Operations.Count || to < 0 || to >= Operations.Count || from == to)
        {
            return false;
        }

        List<LatheOperationSpec> after = [.. Operations];
        LatheOperationSpec spec = after[from];
        after.RemoveAt(from);
        after.Insert(to, spec);
        if (LatheParting.FirstAfterParting(after) is not null && LatheParting.FirstAfterParting(Operations) is null)
        {
            error = LatheParting.LastOperation;
            return false;
        }

        return MoveOperation(from, to);
    }

    /// <summary>Propaga o nome da ferramenta para todas as operações com o mesmo T (condições de corte ficam em cada uma). Devolve quantas mudaram.</summary>
    public int ApplyToolGeometry(int number, string name)
    {
        int changed = 0;
        for (int i = 0; i < Operations.Count; i++)
        {
            LatheTool t = Operations[i].Tool;
            if (t.Number == number && t.Name != name)
            {
                Operations[i] = Operations[i] with { Tool = t with { Name = name } };
                changed++;
            }
        }

        return changed;
    }

    public int DuplicateOperation(int index)
    {
        if (index < 0 || index >= Operations.Count)
        {
            return -1;
        }

        return CamOperationGroups.Duplicate(this, index); // a cópia fica no mesmo grupo e ganha cor própria
    }

    /// <summary>Confere o que não depende dos números do corte. Lista vazia = estrutura boa.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        for (int i = 0; i < Operations.Count; i++)
        {
            LatheOperationSpec s = Operations[i];
            string at = $"Operação {i + 1}: ";
            bool missing = s.Kind switch
            {
                LatheOpKind.Turning => s.Turning is null,
                LatheOpKind.Facing => s.Facing is null,
                LatheOpKind.Drilling => s.Drill is null,
                LatheOpKind.Threading => s.Thread is null,
                LatheOpKind.FaceGrooving => s.FaceGroove is null,
                LatheOpKind.Parting => s.Parting is null,
                _ => s.Groove is null,
            };
            if (missing)
            {
                errors.Add(at + "faltam os dados da operação.");
            }
            else if (s.Kind == LatheOpKind.Turning && Profile is null)
            {
                errors.Add(at + "informe o perfil da peça primeiro.");
            }
        }

        return errors;
    }
}

/// <summary>Programa gerado do Trabalho de torno.</summary>
public sealed record LatheBuild(string Program, IReadOnlyList<LatheOperation> Operations, IReadOnlyList<LatheOpResult> Items, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>Resultado de uma operação do Trabalho de torno. <see cref="Skipped"/>: desligada.</summary>
public sealed record LatheOpResult(int Index, bool Skipped, LatheResult? Result)
{
    public bool Ok => Skipped || Result is { Ok: true };

    public string? Error => Result?.Error;
}

/// <summary>Gera percurso e programa de um <see cref="LatheJob"/> com o mesmo código que a tela do torno já usava.</summary>
public static class LatheJobBuilder
{
    public static IReadOnlyList<LatheOpResult> BuildOperations(LatheJob job, double? maxSpindleRpm = null)
    {
        var items = new List<LatheOpResult>();
        // TORNO-T3: operação ligada depois de um sangramento ligado não gera (a peça já foi cortada)
        int parting = job.Operations.FindIndex(o => o.Enabled && o.Kind == LatheOpKind.Parting);
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                items.Add(new LatheOpResult(i, true, null));
            }
            else if (parting >= 0 && i > parting)
            {
                items.Add(new LatheOpResult(i, false, new LatheResult(null, LatheParting.LastOperation)));
            }
            else if (s.Kind == LatheOpKind.Parting && s.MissingFields.Count == 0 && LatheJobInfo.SpindleWarning(s.Tool, maxSpindleRpm) is { } over)
            {
                items.Add(new LatheOpResult(i, false, new LatheResult(null, over)));
            }
            else
            {
                items.Add(new LatheOpResult(i, false, BuildOne(job, i)));
            }
        }

        return items;
    }

    /// <summary>
    /// Gera o programa. <paramref name="maxSpindleRpm"/>: limite do fuso do perfil da máquina; com ele, o sangramento com limite de
    /// rotação acima do fuso não gera (TORNO-T3). Nas outras operações a rotação acima do fuso continua só aviso.
    /// </summary>
    public static LatheBuild Build(LatheJob job, double? maxSpindleRpm = null, ToolBank? bank = null)
    {
        _ = bank; // TORNO-FERR-01: o cabeçalho não lê mais o banco vivo (fica o parâmetro para quem chama)
        IReadOnlyList<string> structure = job.Validate();
        if (structure.Count > 0)
        {
            return new LatheBuild("", [], [], structure, []);
        }

        IReadOnlyList<LatheOpResult> items = BuildOperations(job, maxSpindleRpm);
        // Programa nº, G5x e refrigeração vazios travam o programa (TORNO-T1); as operações seguem calculadas para a árvore
        List<string> errors = [.. LatheJobProgram.Problems(job), .. LatheZero.Problems(job)];
        if (LatheJobInfo.StockTooSmall(job) is { } small)
        {
            errors.Add(small);
        }

        errors.AddRange(items.Where(x => !x.Ok).Select(x => $"Operação {x.Index + 1}: {x.Error}"));
        errors.AddRange(SharedPosition(job));
        List<LatheOperation> ops = items.Where(x => !x.Skipped && x.Ok).Select(x => x.Result!.Operation!).ToList();
        if (errors.Count == 0 && ops.Count == 0)
        {
            errors.Add("Não há operação ligada para gerar.");
        }

        if (errors.Count > 0)
        {
            return new LatheBuild("", ops, items, errors, []);
        }

        List<string> warnings = ops.SelectMany(o => o.Warnings).Distinct().ToList();
        // TORNO-T5: Z0 na face escolhida desloca só o programa (o que foi digitado fica no desenho do perfil)
        double dz = LatheZero.Shift(job);
        ops = ops.Select(o => LatheZero.Apply(o, dz)).ToList();
        string program = LathePost.Generate(ops, new LathePostOptions(job.Dialect, job.Name, job.ProgramNumber ?? 0, job.WorkOffset!.Value, job.Coolant!.Value) {
            // TORNO-FERR-01: a barra com a posição da face (achado 3) e as ferramentas pela cópia do trabalho, não pelo banco vivo
            ZeroNote = LatheZero.ProgramNote(job), StockNote = CamHandoffProgram.LatheStockNote(CamHandoff.LatheStockInProgram(job)),
            ToolNotes = [.. ProgramTools(job).Select(CamHandoffProgram.LatheToolNote).OfType<string>(), .. ControllerNotes(job)],
        });
        return new LatheBuild(program, ops, items, errors, warnings);
    }

    /// <summary>
    /// TORNO-TNR-01: uma linha por ferramenta com compensação no comando no acabamento, para o operador pôr o raio e a direção da
    /// ponta no corretor: "T2 COMPENSACAO NO COMANDO: R0.4 NO CORRETOR, PONTA 3" (sem raio na cópia: "RAIO NO CORRETOR").
    /// </summary>
    public static IEnumerable<string> ControllerNotes(LatheJob job) =>
        job.Operations
            .Where(o => o.Enabled && o.Kind == LatheOpKind.Turning && o.Turning is { Compensation: NoseCompensation.Controller, Finish: true })
            .GroupBy(o => o.Tool.Number).Select(g => g.First()).OrderBy(o => o.Tool.Number)
            .Select(o => $"T{o.Tool.Number} COMPENSACAO NO COMANDO: "
                + (o.Tool.NoseRadius is { } r ? "R" + r.ToString("0.###", CultureInfo.InvariantCulture) : "RAIO")
                + $" NO CORRETOR, PONTA {NoseCompensations.TipDirection(o.Turning!.Internal)}");

    /// <summary>TORNO-BANCO-01: duas ferramentas do banco (F diferentes) na mesma posição da torre.</summary>
    private static IEnumerable<string> SharedPosition(LatheJob job) =>
        job.Operations.Where(o => o.Enabled && o.Tool.F is not null).GroupBy(o => o.Tool.Number)
            .Where(g => g.Select(o => o.Tool.F).Distinct().Count() > 1).OrderBy(g => g.Key)
            .Select(g => $"T{g.Key}: {string.Join(" e ", g.Select(o => "F" + o.Tool.F).Distinct())} na mesma posição da torre. Troque o T de uma delas.");

    /// <summary>Ferramentas das operações ligadas, a primeira de cada T, em ordem de T (as mesmas do pacote do Code).</summary>
    public static IEnumerable<LatheTool> ProgramTools(LatheJob job) =>
        job.Operations.Where(o => o.Enabled).Select(LatheJobInfo.ProgramTool).GroupBy(t => t.Number).Select(g => g.First()).OrderBy(t => t.Number);

    private static LatheResult BuildOne(LatheJob job, int index)
    {
        LatheOperationSpec s = job.Operations[index];
        if (LatheJobInfo.MissingError(s) is { } missing)
        {
            return new LatheResult(null, missing);
        }

        if (LatheJobInfo.ProgramTool(s).Validate() is { } toolError)
        {
            return new LatheResult(null, toolError);
        }

        // TORNO-RAPIDO-01: o rápido anda no Ø seguro (canal externo e sangramento, até o Z do corte) e no Z seguro (canal de face e
        // operações internas, até o eixo): o ponto seguro precisa ficar fora da barra
        if (LatheSafePoint.Problem(job, s) is { } unsafePoint)
        {
            return new LatheResult(null, unsafePoint);
        }

        LatheResult result;
        double safeR = s.SafeDiameter / 2;
        switch (s.Kind)
        {
            case LatheOpKind.Turning:
                if (job.ContourFor(s) is not { } contour)
                {
                    result = new LatheResult(null, LatheRegions.NoBore);
                }
                else if (s.Turning!.RestOnly)
                {
                    // TORNO-RESTO-01: só a faixa do resto das anteriores, entrando pelo ponto mais alto dela
                    LatheRestPlan rest = LatheRest.Of(job, index, contour);
                    result = rest.Error is { } restError
                        ? new LatheResult(null, restError)
                        : LatheOperations.Turning(contour, s.Tool, s.SafeZ, safeR, s.Turning with { Clearance = s.Clearance, Region = rest.Region, StockDiameter = rest.StockDiameter });
                }
                else
                {
                    result = LatheOperations.Turning(contour, s.Tool, s.SafeZ, safeR, s.Turning with { Clearance = s.Clearance });
                }

                break;
            case LatheOpKind.Facing:
                FacingSpec f = s.Facing!;
                result = LatheOperations.Facing(s.Tool, s.SafeZ, safeR, f.StockDiameter, f.StockFaceZ, f.FinalFaceZ, f.DepthOfCut, f.Feed, f.InnerDiameter, s.Clearance);
                break;
            case LatheOpKind.Drilling:
                LatheDrillSpec d = s.Drill!;
                result = LatheOperations.Drilling(s.Tool, s.SafeZ, safeR, d.TopZ, d.BottomZ, d.Peck, d.Feed, s.Clearance);
                break;
            case LatheOpKind.Threading:
                result = LatheOperations.Threading(LatheJobInfo.ProgramTool(s), s.SafeZ, safeR, s.Thread! with { Clearance = s.Clearance });
                break;
            case LatheOpKind.FaceGrooving:
                result = LatheFaceGrooving.Build(s.Tool, s.SafeZ, safeR, s.FaceGroove! with { Clearance = s.Clearance });
                break;
            case LatheOpKind.Parting:
                result = LatheParting.Build(s.Tool, s.SafeZ, safeR, s.Parting! with { Clearance = s.Clearance });
                break;
            default:
                result = LatheOperations.Grooving(s.Tool, s.SafeZ, safeR, s.Groove! with { Clearance = s.Clearance });
                break;
        }

        if (result.Ok && s.AllowsRapidOrder)
        {
            result = new LatheResult(result.Operation! with { ApproachOrder = s.ApproachOrder, ExitOrder = s.ExitOrder }, null);
        }

        if (!result.Ok || s.Label.Length == 0)
        {
            return result;
        }

        return new LatheResult(result.Operation! with { Name = s.Label }, null);
    }
}

/// <summary>
/// TORNO-RAPIDO-01: o ponto seguro (Ø e Z da troca) de cada operação fica fora da barra. Os rápidos do torno saem e voltam por ele:
/// o canal externo e o sangramento andam em Z no Ø seguro até o Z do corte; o canal de face anda no raio no Z seguro. Ø seguro
/// dentro da barra = a ferramenta atravessa o material em rápido (referência: Fusion, retract/clearance do torneamento).
/// </summary>
public static class LatheSafePoint
{
    /// <summary>Motivo para não gerar a operação; null = o ponto seguro está fora da barra (ou não há como saber).</summary>
    public static string? Problem(LatheJob job, LatheOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(s);
        double safeD = s.SafeDiameter;
        string N(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        bool travelsAtSafeDiameter = s.Kind is LatheOpKind.Parting || (s.Kind == LatheOpKind.Grooving && s.Groove is { Internal: false });

        // o próprio corte: o Ø seguro precisa passar por fora da superfície do canal ou do sangramento, com a folga
        double? own = s.Kind switch
        {
            LatheOpKind.Grooving when s.Groove is { Internal: false } g => g.SurfaceDiameter + (2 * s.Clearance),
            LatheOpKind.Parting when s.Parting is { } pt => pt.StartDiameter + (2 * s.Clearance),
            _ => null,
        };
        if (own is { } need && safeD < need - 1e-6)
        {
            return $"o Ø seguro (troca) Ø{N(safeD)} fica dentro do material: a ferramenta andaria em rápido até o Z do corte dentro da barra. Use Ø seguro de pelo menos Ø{N(need)} (superfície + 2 × folga).";
        }

        if (travelsAtSafeDiameter && BarDiameter(job) is { } bar && safeD <= bar + 1e-6)
        {
            return $"o Ø seguro (troca) Ø{N(safeD)} não passa por fora do bruto Ø{N(bar)}: a ferramenta andaria em rápido dentro da barra. Use um Ø seguro maior que o do bruto.";
        }

        if (s.Kind == LatheOpKind.FaceGrooving && s.FaceGroove is { } fg && s.SafeZ < fg.FaceZ + s.Clearance - 1e-6)
        {
            return $"o Z seguro Z{N(s.SafeZ)} fica dentro do material: o canal de face anda no raio no Z seguro. Use Z seguro de pelo menos Z{N(fg.FaceZ + s.Clearance)} (face + folga).";
        }

        if (FaceZ(job) is { } face && s.SafeZ <= face + 1e-6)
        {
            return $"o Z seguro Z{N(s.SafeZ)} não fica à frente da face do bruto (Z{N(face)}): a troca e a aproximação passariam pela barra. Use um Z seguro maior que o da face.";
        }

        return null;
    }

    /// <summary>Maior Ø de barra conhecido: o do bruto do trabalho e os digitados no torneamento externo e no faceamento; null = nenhum.</summary>
    public static double? BarDiameter(LatheJob job)
    {
        IEnumerable<double> all = job.Operations.Where(o => o.Enabled).Select(o => o.Kind switch
        {
            LatheOpKind.Turning when !o.IsInternal && !o.MissingFields.Contains(LatheJobInfo.StockField) => o.Turning?.StockDiameter ?? 0,
            LatheOpKind.Facing when !o.MissingFields.Contains(LatheJobInfo.StockField) => o.Facing?.StockDiameter ?? 0,
            _ => 0,
        }).Append(job.Stock?.Diameter ?? 0).Where(d => d > 0);
        return all.Any() ? all.Max() : null;
    }

    /// <summary>Z da face do bruto conhecido: o do bruto do trabalho; senão o maior digitado no faceamento; null = nenhum.</summary>
    public static double? FaceZ(LatheJob job)
    {
        if (job.Stock?.FaceZ is { } z)
        {
            return z;
        }

        double[] facings = [.. job.Operations.Where(o => o.Enabled && o.Kind == LatheOpKind.Facing && o.Facing is not null
            && !o.MissingFields.Contains(LatheJobInfo.StockFaceZField)).Select(o => o.Facing!.StockFaceZ)];
        return facings.Length > 0 ? facings.Max() : null;
    }
}

/// <summary>Textos da árvore do Trabalho de torno e operações novas com valores padrão (os mesmos da tela do torno).</summary>
public static class LatheJobInfo
{
    /// <summary>
    /// O que impede de gerar o G-code do torno (vazio = pronto). Não inclui fixação nem colisão, que o app não verifica.
    /// <paramref name="maxRpm"/>: limite do fuso do perfil da máquina; sem ele, a rotação não vira pendência (como na fresa).
    /// </summary>
    public static IReadOnlyList<string> Pending(LatheJob job, LatheBuild build, double? maxRpm = null)
    {
        var list = new List<string>();
        if (job.Profile is null)
        {
            list.Add("Falta o perfil da peça (DXF ou pontos)");
        }

        if (job.Operations.Count == 0)
        {
            list.Add("Nenhuma operação");
        }

        // DESK-01: bruto do torno incompleto trava Gerar e Enviar (antes o Code simulava um bruto automático sem avisar no CAM)
        if (StockProblem(job) is { } stockProblem)
        {
            list.Add(stockProblem);
        }

        list.AddRange(LatheJobProgram.Problems(job));
        list.AddRange(LatheZero.Problems(job));
        for (int i = 0; i < build.Items.Count; i++)
        {
            LatheOpResult r = build.Items[i];
            if (!r.Ok)
            {
                list.Add($"Operação {i + 1}: " + (r.Error ?? "não foi possível gerar"));
            }
        }

        foreach (int i in OverSpindle(job, maxRpm))
        {
            list.Add($"rotação acima do fuso na operação {i + 1}");
        }

        return list;
    }

    /// <summary>TORNO-STEP-01: pendência do bruto do trabalho: incompleto, inválido ou menor que a peça; null = serve.</summary>
    public static string? StockProblem(LatheJob job) => StockProblem(job.Stock) ?? StockTooSmall(job);

    /// <summary>TORNO-STEP-01: bruto com Ø menor que o maior Ø da peça trava Gerar e Enviar (null = serve ou falta um dos dois).</summary>
    public static string? StockTooSmall(LatheJob job)
    {
        if (job.Profile is not { Segments.Count: > 0 } profile || job.Stock?.Diameter is not { } stock)
        {
            return null;
        }

        double part = 2 * profile.Segments.Max(s => Math.Max(s.Start.Y, s.End.Y));
        CultureInfo br = CultureInfo.GetCultureInfo("pt-BR");
        return part > stock + 1e-3 ? $"Bruto Ø{stock.ToString("0.###", br)} menor que a peça (Ø{part.ToString("0.###", br)})" : null;
    }

    /// <summary>DESK-01: pendência do bruto da barra (Ø, comprimento e Z da face são obrigatórios para gerar); null = completo e válido.</summary>
    public static string? StockProblem(LatheJobStock? stock)
    {
        if (stock?.Validate() is { } bad)
        {
            return "Bruto inválido: " + bad;
        }

        var missing = new List<string>();
        if (stock?.Diameter is null)
        {
            missing.Add("Ø do bruto");
        }

        if (stock?.Length is null)
        {
            missing.Add("comprimento");
        }

        if (stock?.FaceZ is null)
        {
            missing.Add("Z da face");
        }

        if (stock is { Tube: true, InnerDiameter: null })
        {
            missing.Add("Ø interno");
        }

        return missing.Count == 0 ? null : "Bruto incompleto: falta " + string.Join(", ", missing);
    }

    /// <summary>
    /// Linha "Origem" da árvore do torno: o deslocamento de trabalho, X0 no centro da peça e o Z0 escolhido (TORNO-T5).
    /// O estado é o mesmo da fresa (<see cref="CamJobInfo.OriginState"/>): nunca conferido pelo app.
    /// </summary>
    public static string OriginTitle(LatheJob job) => $"Origem {WorkOffsetName(job.WorkOffset)}: X0 no centro da peça, {LatheZero.Title(job)}";

    /// <summary>"G54", ou "G5x (falta)" quando vazio (como na fresa).</summary>
    public static string WorkOffsetName(int? workOffset) => workOffset is { } g ? "G" + g.ToString(CultureInfo.InvariantCulture) : "G5x (falta)";

    /// <summary>Maior rotação que a operação pode pedir: a fixa ou, em G96, o limite G50 (<see cref="LatheTool.MaxRpm"/>).</summary>
    public static double SpindleRpm(LatheTool t) => t.Rpm > 0 ? t.Rpm : t.MaxRpm;

    /// <summary>
    /// CAM-ROSCA-ROTACAO-01: ferramenta com a rotação que vai para o programa. Na rosca vale só a rotação da rosca (G97): velocidade de
    /// corte, rotação máxima e rotação fixa da ferramenta não entram.
    /// </summary>
    public static LatheTool ProgramTool(LatheOperationSpec s) =>
        s.Kind == LatheOpKind.Threading && s.Thread is { } th ? s.Tool with { Rpm = th.Rpm, MaxRpm = th.Rpm } : s.Tool;

    /// <summary>Campos da ferramenta que não mudam o programa nesta operação: não aparecem na tela nem contam como vazios.</summary>
    public static bool IsUnusedField(LatheOpKind kind, string field) =>
        kind == LatheOpKind.Threading && field is (SurfaceSpeedField or MaxRpmField or FixedRpmField);

    /// <summary>
    /// Aviso de rotação acima do limite do fuso do perfil da máquina (null = dentro do limite ou limite não informado), mesma conferência
    /// de <see cref="CamJobInfo.SpindleWarning"/>. O avanço do torno é por rotação, então não muda. Só confere: não altera o programa.
    /// </summary>
    public static string? SpindleWarning(LatheTool t, double? maxRpm)
    {
        if (CamJobInfo.SpindleWarning(SpindleRpm(t), maxRpm) is null)
        {
            return null;
        }

        string what = t.Rpm > 0 ? "Rotação fixa" : "Rotação máxima (G50)";
        return $"{what} acima do limite do fuso ({N(maxRpm!.Value)} rpm). Digite até {N(maxRpm.Value)}.";
    }

    /// <summary>Operações ligadas com rotação acima do limite do fuso (índices).</summary>
    public static IReadOnlyList<int> OverSpindle(LatheJob job, double? maxRpm) =>
        job.Operations.Select((o, i) => (o, i)).Where(x => x.o.Enabled && SpindleWarning(ProgramTool(x.o), maxRpm) is not null).Select(x => x.i).ToList();

    /// <summary>Estado de uma operação na árvore (o mesmo texto da fresa): "OK", "desligada", "erro: motivo" ou "aviso: acima do fuso".</summary>
    public static (string Kind, string Text) OpState(LatheOpResult? r, LatheOperationSpec? spec = null, double? maxRpm = null)
    {
        if (r is null)
        {
            return ("pending", "a calcular");
        }

        if (r.Skipped)
        {
            return ("off", "desligada");
        }

        if (!r.Ok)
        {
            return ("bad", "erro: " + (r.Error ?? "não foi possível gerar"));
        }

        return spec is not null && SpindleWarning(ProgramTool(spec), maxRpm) is not null ? ("pending", "aviso: acima do fuso") : ("ok", "OK");
    }

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.##", Br);

    // ---------------------------------------------------------------- campos vazios (UX-04e, regra do CAM-12)

    /// <summary>Motivo da operação Incompleta por campo vazio ("Falta Passo", "Falta Passo e Z do fim"); null = nenhum.</summary>
    public static string? MissingError(LatheOperationSpec s)
    {
        IReadOnlyList<string> m = s.MissingFields;
        if (m.Count == 0)
        {
            return null;
        }

        return m.Count == 1 ? "Falta " + m[0] : "Falta " + string.Join(", ", m.Take(m.Count - 1)) + " e " + m[^1];
    }

    /// <summary>Marca (ou desmarca) um campo como vazio na operação. Não mexe no valor guardado.</summary>
    public static LatheOperationSpec SetMissing(LatheOperationSpec s, string field, bool missing)
    {
        bool has = s.MissingFields.Contains(field);
        if (has == missing)
        {
            return s;
        }

        return s with { MissingFields = missing ? [.. s.MissingFields, field] : s.MissingFields.Where(f => f != field).ToList() };
    }

    /// <summary>
    /// O que impede salvar: uma linha por operação com campo vazio ("Operação 2 (Rosca externa): falta Passo"), inclusive as
    /// desligadas, porque o arquivo guardaria o número antigo que o usuário não vê. Vazio = pode salvar.
    /// </summary>
    public static IReadOnlyList<string> SaveBlockers(LatheJob job)
    {
        var list = new List<string>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (MissingError(s) is { } why)
            {
                list.Add($"Operação {i + 1} ({KindName(s)}): {char.ToLowerInvariant(why[0])}{why[1..]}");
            }
        }

        return list;
    }

    /// <summary>
    /// Linha do item Bruto (barra) da árvore do torno: o torno não tem bruto próprio; o Ø do bruto é o digitado em cada operação de
    /// torneamento externo e faceamento. Só leitura; nada é suposto ("Bruto: Ø 40 (op. 1, 2)", "Bruto: nas operações (nenhuma)").
    /// </summary>
    public static string StockTitle(LatheJob job)
    {
        var groups = StockDiameters(job);
        if (groups.Count == 0)
        {
            return "Bruto (barra): sem operação com Ø do bruto";
        }

        return "Bruto (barra): " + string.Join(" · ", groups.Select(g => $"Ø {g.Text} (op. {string.Join(", ", g.Ops.Select(o => o + 1))})"));
    }

    /// <summary>
    /// Ø do bruto digitados nas operações de torneamento externo e faceamento, agrupados ("?" quando o campo está vazio), na ordem
    /// em que aparecem. Interno não entra (lá o campo é o Ø do pré-furo).
    /// </summary>
    public static IReadOnlyList<(string Text, IReadOnlyList<int> Ops)> StockDiameters(LatheJob job)
    {
        var list = new List<(string Text, List<int> Ops)>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            double? d = s.Kind switch
            {
                LatheOpKind.Turning when !s.IsInternal => s.Turning?.StockDiameter,
                LatheOpKind.Facing => s.Facing?.StockDiameter,
                _ => null,
            };
            if (d is null)
            {
                continue;
            }

            string text = s.MissingFields.Contains(StockField) ? "?" : N(d.Value);
            int at = list.FindIndex(x => x.Text == text);
            if (at < 0)
            {
                list.Add((text, [i]));
            }
            else
            {
                list[at].Ops.Add(i);
            }
        }

        return list.Select(x => (x.Text, (IReadOnlyList<int>)x.Ops)).ToList();
    }

    /// <summary>
    /// Linhas do nó Ferramentas ("T1 · G96 200 m/min · máx. 3000 rpm"); T, velocidade ou rotação vazios aparecem como "?" (nunca o
    /// número antigo). A mesma ferramenta aparece uma vez, em ordem de T.
    /// </summary>
    public static IReadOnlyList<string> ToolLines(LatheJob job)
    {
        string Q(LatheOperationSpec o, string field, string value) => o.MissingFields.Contains(field) ? "?" : value;
        return job.Operations.Select(o =>
            {
                LatheTool t = ProgramTool(o);
                bool noT = o.MissingFields.Contains(ToolNumberField);
                string speed = o.MissingFields.Contains(o.Kind == LatheOpKind.Threading ? LatheJobSequence.ThreadRpmField : FixedRpmField) ? "? rpm"
                    : t.Rpm > 0 ? $"{N(t.Rpm)} rpm" : $"G96 {Q(o, SurfaceSpeedField, N(t.SurfaceSpeed))} m/min";
                return (Order: noT ? int.MaxValue : t.Number, Key: noT ? "?" : t.Number.ToString(CultureInfo.InvariantCulture),
                    Text: $"T{(noT ? "?" : t.Number.ToString(CultureInfo.InvariantCulture))} · {speed}{(IsUnusedField(o.Kind, MaxRpmField) ? "" : $" · máx. {Q(o, MaxRpmField, N(t.MaxRpm))} rpm")}");
            })
            .GroupBy(x => x.Key).Select(g => g.First()).OrderBy(x => x.Order).Select(x => x.Text).ToList();
    }

    /// <summary>Nomes dos campos da ferramenta na tela (os mesmos rótulos do painel).</summary>
    public const string ToolNumberField = "Ferramenta (T)";
    public const string SurfaceSpeedField = "Velocidade de corte (G96)";
    public const string MaxRpmField = "Rotação máxima";
    public const string FixedRpmField = "Rotação fixa (0 = G96)";

    /// <summary>Nome do campo do Ø do bruto na tela (torneamento externo e faceamento).</summary>
    public const string StockField = "Ø do bruto";

    /// <summary>TORNO-PERFIL-02: campo do Ø do pré-furo do torneamento interno.</summary>
    public const string PreDrillField = "Ø do pré-furo";

    /// <summary>TORNO-PERFIL-02: campo do Ø interno do Faceamento.</summary>
    public const string FacingInnerField = "Ø interno (0 = até o centro)";

    /// <summary>Tipos que o usuário pode criar na árvore: nome mostrado, tipo e se é interno.</summary>
    public static readonly IReadOnlyList<(string Name, LatheOpKind Kind, bool Internal)> NewKinds =
    [
        ("Torneamento externo", LatheOpKind.Turning, false),
        ("Torneamento interno", LatheOpKind.Turning, true),
        ("Faceamento", LatheOpKind.Facing, false),
        ("Furação axial", LatheOpKind.Drilling, false),
        ("Rosca externa", LatheOpKind.Threading, false),
        ("Rosca interna", LatheOpKind.Threading, true),
        ("Canal externo", LatheOpKind.Grooving, false),
        ("Canal interno", LatheOpKind.Grooving, true),
    ];

    /// <summary>
    /// Operações acrescentadas depois das 8 primeiras (TORNO-T2 em diante). Ficam fora de <see cref="NewKinds"/> porque não têm valores
    /// de fábrica: nascem sempre vazias (<see cref="NewBlank"/>).
    /// </summary>
    public static readonly IReadOnlyList<(string Name, LatheOpKind Kind, bool Internal)> AddedKinds =
    [
        ("Canal de face", LatheOpKind.FaceGrooving, false),
        ("Sangramento", LatheOpKind.Parting, false),
    ];

    public static string KindName(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Turning => s.IsInternal ? "Torneamento interno" : "Torneamento externo",
        LatheOpKind.Facing => "Faceamento",
        LatheOpKind.Drilling => "Furação axial",
        LatheOpKind.Threading => s.IsInternal ? "Rosca interna" : "Rosca externa",
        LatheOpKind.FaceGrooving => "Canal de face",
        LatheOpKind.Parting => "Sangramento",
        _ => s.IsInternal ? "Canal interno" : "Canal externo",
    };

    /// <summary>Linha da árvore: "2 · Rosca externa — T3".</summary>
    public static string OpTitle(int index, LatheOperationSpec s)
    {
        string name = s.Label.Length > 0 ? s.Label : KindName(s);
        string tool = s.Tool.Name.Length > 0 ? " " + s.Tool.Name : "";
        return $"{index + 1} · {name} — T{s.Tool.Number}{tool}";
    }

    /// <summary>Resumo do perfil para a árvore.</summary>
    public static string ProfileTitle(LatheProfile? p)
    {
        if (p is null)
        {
            return "Perfil: não definido";
        }

        (double min, double max) = p.RadiusRange();
        return $"Perfil: {p.Segments.Count} trecho(s), Z {N(p.Start.X)} a {N(p.End.X)}, Ø {N(min * 2)} a {N(max * 2)}";
    }

    /// <summary>Ferramentas distintas, em ordem de T.</summary>
    public static IReadOnlyList<LatheTool> ToolsUsed(LatheJob job) =>
        job.Operations.Select(o => o.Tool).GroupBy(t => t.Number).Select(g => g.First()).OrderBy(t => t.Number).ToList();

    /// <summary>Operação nova com valores padrão (os da tela atual do torno). Os números se editam depois.</summary>
    public static LatheOperationSpec NewOperation(LatheOpKind kind, bool isInternal, LatheTool? tool = null)
    {
        if (kind is LatheOpKind.FaceGrooving or LatheOpKind.Parting)
        {
            // operações do TORNO-T2 em diante não têm valores de fábrica: nascem vazias
            return NewBlank(kind, false, tool);
        }

        var t = tool ?? new LatheTool(1, "", 200, 3000, 0);
        var spec = new LatheOperationSpec(kind, t);
        return kind switch
        {
            LatheOpKind.Turning => spec with { Turning = new TurningParams(isInternal ? 14 : 40, isInternal, true, true, 2, 1.5, 0.5, 0.2, 0.1, 0.25, 0.1) },
            LatheOpKind.Facing => spec with { Facing = new FacingSpec(40, 0, 2, 0, 1, 0.15) },
            LatheOpKind.Drilling => spec with { Drill = new LatheDrillSpec(0, -25, 8, 0.12) },
            LatheOpKind.Threading => spec with { Thread = new ThreadingParams(isInternal, isInternal ? 16 : 20, 1.5, 0, -18, 600) },
            _ => spec with { Groove = new GroovingParams(isInternal, isInternal ? 20 : 30, isInternal ? 26 : 22, -20, 8, 3, 2, 0.08, 0.5, 0.1, true, 2) },
        };
    }

    // ---------------------------------------------------------------- operação nova vazia e bruto do trabalho (TORNO-T1)

    public const string SafeZField = "Z seguro";
    public const string SafeDiameterField = "Ø seguro (troca)";
    public const string ClearanceField = "Folga de aproximação";
    public const string StockFaceZField = "Z da face do bruto";

    // canal de face (TORNO-T2) e sangramento (TORNO-T3)
    public const string FaceOuterField = "Ø externo do canal";
    public const string FaceInnerField = "Ø interno do canal";
    public const string ToolWidthField = "Largura da ferramenta";
    public const string ReducedFeedField = "Avanço reduzido";
    public const string ReducedFromField = "Ø onde começa o avanço reduzido";
    public const string FaceToolMinField = "Ø mínimo do bedame de face";
    public const string FaceToolMaxField = "Ø máximo do bedame de face";
    public const string PartingFinalField = "Ø final (0 = até o centro)";

    /// <summary>
    /// Campos numéricos da operação, com o nome da tela (os rótulos do painel), na ordem do painel. A rotação fixa entra (sprint
    /// do torno): 0 = G96 é escolha do usuário, digitada, nunca suposta.
    /// </summary>
    public static IReadOnlyList<string> NumericFields(LatheOperationSpec s)
    {
        var list = new List<string> { ToolNumberField, SurfaceSpeedField, MaxRpmField, FixedRpmField, SafeZField, SafeDiameterField, ClearanceField };
        list.RemoveAll(f => IsUnusedField(s.Kind, f));
        list.AddRange(KindFields(s));
        return list;
    }

    private static string[] KindFields(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Turning =>
        [
            s.IsInternal ? PreDrillField : StockField, "Profundidade de corte (raio)", "Recuo", "Sobremetal radial", "Sobremetal em Z",
            "Avanço do desbaste", "Avanço do acabamento",
        ],
        LatheOpKind.Facing => [StockField, FacingInnerField, StockFaceZField, "Z da face pronta", "Passe em Z", "Avanço"],
        LatheOpKind.Drilling => ["Z da face", "Z do fundo", "Bicada", "Avanço"],
        LatheOpKind.Threading =>
        [
            s.IsInternal ? "Ø nominal (raiz)" : "Ø nominal (crista)", "Passo", "Z do início", "Z do fim", "Rotação (fixa)",
            "Altura do filete (0 = ISO)", "Passes de acabamento", "Sobremetal de acabamento",
        ],
        LatheOpKind.FaceGrooving =>
        [
            FaceOuterField, FaceInnerField, "Z da face", "Z do fundo", ToolWidthField, "Mergulho por passe", "Recuo (quebra-cavaco)",
            "Avanço", ReducedFeedField, ReducedFromField, "Sobremetal de acabamento (0 = sem)", FaceToolMinField, FaceToolMaxField,
        ],
        LatheOpKind.Parting =>
        [
            "Z do corte", "Ø de início", PartingFinalField, ToolWidthField, "Avanço", ReducedFeedField, ReducedFromField,
            "Mergulho por passe", "Recuo (quebra-cavaco)",
        ],
        _ =>
        [
            s.IsInternal ? "Ø do furo" : "Ø da superfície", "Ø do fundo do canal", "Z da parede de cima", "Largura do canal",
            "Largura da ferramenta", "Mergulho por passe", "Sobremetal de acabamento (0 = sem)", "Avanço",
        ],
    };

    /// <summary>
    /// Operação nova da tela (TORNO-T1): nasce vazia, como na fresa. Todo campo numérico fica marcado como vazio (valor guardado 0,
    /// nunca usado) e a operação fica Incompleta até ser digitado. Com <paramref name="tool"/> (a da operação anterior), T, velocidade
    /// e rotação vêm dela. Com bruto no trabalho, o Ø do bruto (torneamento externo e faceamento) e o Z da face do bruto (faceamento)
    /// vêm dele.
    /// </summary>
    public static LatheOperationSpec NewBlank(LatheOpKind kind, bool isInternal, LatheTool? tool = null, LatheJobStock? stock = null)
    {
        var spec = new LatheOperationSpec(kind, tool ?? new LatheTool(0, "", 0, 0, 0)) { SafeZ = 0, SafeDiameter = 0, Clearance = 0 };
        spec = kind switch
        {
            // TORNO-TNR-01: a operação nova da tela nasce com a compensação no computador (padrão aprovado pelo Igor, decisão 5a)
            // TORNO-RESTO-01: e para onde a pastilha não alcança no rebaixo (decisão do Igor, 10/12)
            LatheOpKind.Turning => spec with { Turning = new TurningParams(0, isInternal, true, true, 0, 0, 0, 0, 0, 0, 0) { Compensation = NoseCompensation.Computer, Undercut = LatheUndercut.Reach } },
            LatheOpKind.Facing => spec with { Facing = new FacingSpec(0, 0, 0, 0, 0, 0) },
            LatheOpKind.Drilling => spec with { Drill = new LatheDrillSpec(0, 0, 0, 0) },
            LatheOpKind.Threading => spec with { Thread = new ThreadingParams(isInternal, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) },
            LatheOpKind.FaceGrooving => spec with { FaceGroove = new FaceGroovingParams(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) },
            LatheOpKind.Parting => spec with { Parting = new PartingParams(0, 0, 0, 0, 0, 0, 0, 0, 0, 0) },
            _ => spec with { Groove = new GroovingParams(isInternal, 0, 0, 0, 0, 0, 0, 0, 0.5, 0, false, 0) },
        };
        var missing = NumericFields(spec).ToList();
        if (tool is not null)
        {
            // a rosca não tem velocidade de corte nem rotação máxima: vinda dela, a operação nova não pode sair com G96 S0 ou G50 S0
            bool noSpeed = tool.SurfaceSpeed <= 0 && tool.Rpm <= 0;
            missing.RemoveAll(f => f is ToolNumberField or FixedRpmField || (f is SurfaceSpeedField && !noSpeed) || (f is MaxRpmField && tool.MaxRpm > 0));
        }

        if (stock?.Diameter is { } d && (kind == LatheOpKind.Facing || (kind == LatheOpKind.Turning && !isInternal)))
        {
            missing.Remove(StockField);
            spec = kind == LatheOpKind.Facing ? spec with { Facing = spec.Facing! with { StockDiameter = d } } : spec with { Turning = spec.Turning! with { StockDiameter = d } };
        }

        if (stock?.FaceZ is { } z && kind == LatheOpKind.Facing)
        {
            missing.Remove(StockFaceZField);
            spec = spec with { Facing = spec.Facing! with { StockFaceZ = z } };
        }

        // TORNO-PERFIL-02: com tubo, o Faceamento novo nasce no Ø interno e o torneamento interno no Ø do pré-furo
        if (stock is { Tube: true, InnerDiameter: { } inner })
        {
            if (kind == LatheOpKind.Facing)
            {
                missing.Remove(FacingInnerField);
                spec = spec with { Facing = spec.Facing! with { InnerDiameter = inner } };
            }
            else if (kind == LatheOpKind.Turning && isInternal)
            {
                missing.Remove(PreDrillField);
                spec = spec with { Turning = spec.Turning! with { StockDiameter = inner } };
            }
        }

        return spec with { MissingFields = missing };
    }

    /// <summary>
    /// Largura da ferramenta vinda do bedame do banco (canal de face e sangramento): grava o valor e tira a marca de campo vazio.
    /// Outras operações ficam como estão.
    /// </summary>
    public static LatheOperationSpec WithToolWidth(LatheOperationSpec s, double width) => s.Kind switch
    {
        LatheOpKind.FaceGrooving when s.FaceGroove is { } fg => SetMissing(s with { FaceGroove = fg with { ToolWidth = width } }, ToolWidthField, false),
        LatheOpKind.Parting when s.Parting is { } pt => SetMissing(s with { Parting = pt with { ToolWidth = width } }, ToolWidthField, false),
        _ => s,
    };

    private static string Q(double? v) => v is { } x ? N(x) : "?";

    /// <summary>Linha do bruto do trabalho: "Bruto do trabalho: Ø 50 × 120 mm · face em Z 2" ("?" no que falta); null = sem bruto.</summary>
    public static string? JobStockTitle(LatheJobStock? stock) => stock is null || stock.IsEmpty
        ? null
        : stock.Tube
            ? $"Bruto do trabalho: tubo Ø {Q(stock.Diameter)} × Ø {Q(stock.InnerDiameter)} × {Q(stock.Length)} mm · face em Z {Q(stock.FaceZ)}"
            : $"Bruto do trabalho: Ø {Q(stock.Diameter)} × {Q(stock.Length)} mm · face em Z {Q(stock.FaceZ)}";
}
