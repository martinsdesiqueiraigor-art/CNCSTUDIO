using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>Uma ferramenta oferecida na escolha da operação: a do banco e o texto da lista.</summary>
public sealed record BankToolChoice(BankTool Tool, string Label);

/// <summary>Resultado de "Adicionar ao banco": o banco novo e a ferramenta, ou o motivo da recusa e o próximo T livre (se houver).</summary>
public sealed record BankAddResult(ToolBank? Bank, BankTool? Tool, string? Error, int? NextFree);

/// <summary>
/// O Trabalho fresa e o banco ativo (UX-04h B2). O trabalho guarda uma cópia dos valores da ferramenta (<see cref="CamTool"/>); a ligação
/// com o banco é só por T e nome. Nada aqui muda o G-code nem o arquivo do trabalho: escolher copia valores, o aviso só avisa.
/// </summary>
public static class ToolBankPick
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.###", Br);

    /// <summary>
    /// Banco ativo da fresa: o de <paramref name="activeId"/> se existir e for de fresa; senão, o mesmo que o simulador usa
    /// (<see cref="ToolBankLookup.Primary"/>). Null = não há banco de fresa.
    /// </summary>
    public static ToolBank? ActiveMillBank(IEnumerable<ToolBank> banks, string? activeId)
    {
        var list = banks.ToList();
        return list.FirstOrDefault(b => b.Id == activeId && b.Machine == ToolBankMachine.Mill) ?? ToolBankLookup.Primary(list, ToolBankMachine.Mill);
    }

    /// <summary>
    /// Banco ativo do torno (UX-04h D1): o de <paramref name="activeId"/> se existir e for de torno; senão, o
    /// <see cref="ToolBankLookup.Primary"/> do torno, o mesmo de antes do D1. Null = não há banco de torno.
    /// </summary>
    public static ToolBank? ActiveLatheBank(IEnumerable<ToolBank> banks, string? activeId)
    {
        var list = banks.ToList();
        return list.FirstOrDefault(b => b.Id == activeId && b.Machine == ToolBankMachine.Lathe) ?? ToolBankLookup.Primary(list, ToolBankMachine.Lathe);
    }

    /// <summary>Nome do tipo na tela ("Fresa de topo"); null = sem tipo.</summary>
    public static string? TypeName(BankToolType? type) => type switch
    {
        BankToolType.EndMill => "Fresa de topo",
        BankToolType.FaceMill => "Fresa de facear",
        BankToolType.Tap => "Macho",
        BankToolType.BallEndMill => "Fresa esférica",
        BankToolType.BullNoseEndMill => "Fresa toroidal",
        BankToolType.Drill => "Broca",
        BankToolType.CenterDrill => "Broca de centro",
        BankToolType.Reamer => "Alargador",
        BankToolType.BoringHead => "Mandrilhadora",
        BankToolType.TurnExternal => "Desbaste externo",
        BankToolType.TurnInternal => "Barra de furar",
        BankToolType.PartExternal => "Bedame externo",
        BankToolType.PartInternal => "Bedame interno",
        BankToolType.PartFace => "Bedame de face",
        BankToolType.ThreadExternal => "Rosca externa",
        BankToolType.ThreadInternal => "Rosca interna",
        null => null,
        _ => type.ToString(),
    };

    /// <summary>Tipo que o gerador não distingue (só cadastro): aparece na escolha com a marca.</summary>
    public static bool RegistryOnly(BankTool t) => t.Type is { } type && BankToolTypes.ToToolKind(type) is null;

    /// <summary>
    /// Ferramentas oferecidas na operação: as ativas do banco, em ordem de T. Inativa não aparece; tipo "só cadastro" aparece com a marca.
    /// Ferramenta sem Ø aparece (o Ø fica vazio na operação, que pede o valor).
    /// </summary>
    public static IReadOnlyList<BankToolChoice> Choices(ToolBank? bank) =>
        bank is null ? [] : [.. bank.Tools.Where(t => t.Active).OrderBy(t => t.Number).Select(t => new BankToolChoice(t, Label(t)))];

    /// <summary>"F3 · Fresa topo Z4 · Ø10 · só cadastro · a conferir". Campo ausente não aparece.</summary>
    public static string Label(BankTool t)
    {
        var parts = new List<string> { "F" + t.Number.ToString(CultureInfo.InvariantCulture) };
        if (!string.IsNullOrWhiteSpace(t.Name))
        {
            parts.Add(t.Name!);
        }
        else if (TypeName(t.Type) is { } type)
        {
            parts.Add(type);
        }

        parts.Add(t.Diameter is { } d ? "Ø" + N(d) : "sem Ø");
        if (RegistryOnly(t))
        {
            parts.Add("só cadastro");
        }

        if (t.ToCheck)
        {
            parts.Add("a conferir");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Texto da escolha no Trabalho do torno (UX-04h D1): "T3 · Desbaste CNMG · inserto 3 · a conferir". O Ø não aparece (a operação de
    /// torno não usa); a largura do inserto só nos bedames. Campo ausente não aparece.
    /// </summary>
    public static string LatheLabel(BankTool t)
    {
        var parts = new List<string> { "F" + t.Number.ToString(CultureInfo.InvariantCulture) };
        if (!string.IsNullOrWhiteSpace(t.Name))
        {
            parts.Add(t.Name!);
        }
        else if (TypeName(t.Type) is { } type)
        {
            parts.Add(type);
        }

        if (BankToolTypes.IsParting(t.Type) && t.InsertWidth is { } w)
        {
            parts.Add("inserto " + N(w));
        }

        if (t.ToCheck)
        {
            parts.Add("a conferir");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Escolher a ferramenta do banco numa operação de torno: copia T e nome (sem nome no banco = vazio), e a rotação só se cadastrada
    /// (senão a operação fica como estava), como a escolha da tabela antiga fazia. Velocidade de corte e rotação máxima são da operação.
    /// TORNO-FERR-01: copia também tipo, código ISO, raio da ponta, largura, Ø, ângulo da ponta, lado, referência, suporte, ângulo de
    /// posição e corretor, como estão no banco (vazio no banco = vazio na operação). É uma cópia: mudar o banco depois não muda o trabalho.
    /// </summary>
    public static LatheOperationSpec ApplyLathe(LatheOperationSpec s, BankTool t, int? number = null) =>
        s with
        {
            Tool = s.Tool with
            {
                Number = number ?? t.Number, F = t.Number, CuttingLength = t.CuttingLength, Name = t.Name ?? "", Rpm = t.Rpm is { } rpm && rpm > 0 ? rpm : s.Tool.Rpm,
                Type = t.Type, IsoCode = t.IsoCode, NoseRadius = t.NoseRadius, InsertWidth = t.InsertWidth, Diameter = t.Diameter,
                TipAngle = t.TipAngle, Hand = t.Hand, Reference = t.Reference, HolderCode = t.HolderCode, LeadAngle = t.LeadAngle, Offset = t.Offset,
            },
        };

    /// <summary>
    /// Resumo só para ler da ferramenta copiada na operação (TORNO-FERR-01, aba Ferramenta): "CNMG 120408 · R0,8 · direita · ponta
    /// teórica · T0101". Campo ausente não aparece; o T e o corretor sempre (corretor vazio = igual ao T).
    /// </summary>
    public static string LatheCopySummary(LatheTool t)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(t.IsoCode))
        {
            parts.Add(t.IsoCode!);
        }

        if (t.Diameter is { } d)
        {
            parts.Add("Ø" + N(d));
        }

        if (t.NoseRadius is { } r)
        {
            parts.Add("R" + N(r));
        }

        if (t.InsertWidth is { } w)
        {
            parts.Add("largura " + N(w));
        }

        if (t.TipAngle is { } a)
        {
            parts.Add(N(a) + "°");
        }

        if (t.Hand is { } h)
        {
            parts.Add(LatheToolCodes.Label(h).ToLowerInvariant());
        }

        if (t.Reference is { } rf)
        {
            parts.Add(LatheToolCodes.Label(rf).ToLowerInvariant());
        }

        if (!string.IsNullOrWhiteSpace(t.HolderCode))
        {
            parts.Add("suporte " + t.HolderCode);
        }

        if (t.CuttingLength is { } cut)
        {
            parts.Add("corte " + N(cut));
        }

        parts.Add(LatheTCode(t.Number, t.Offset));
        return string.Join(" · ", parts);
    }

    /// <summary>T e corretor como o Fanuc escreve: T2 sem corretor → "T0202"; T2 com corretor 12 → "T0212".</summary>
    public static string LatheTCode(int number, int? offset) =>
        $"T{number.ToString("00", CultureInfo.InvariantCulture)}{(offset ?? number).ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>Nome do campo de avanço no plano conforme a operação (o texto no cilindro chama de superfície).</summary>
    public static string FeedXYField(CamOperationSpec s) => s.Kind == JobOpKind.WrapText ? "Avanço na superfície" : "Avanço no plano";

    public const string FeedZField = "Avanço de descida";

    /// <summary>
    /// Campos de ferramenta de uma operação nova (UX-04h B2): T, Ø, rotação e avanços vazios, nada sugerido. Os números guardados
    /// ficam escondidos atrás da marca de vazio (<see cref="CamOperationSpec.MissingFields"/>) e não valem até o usuário escolher ou digitar.
    /// </summary>
    public static CamOperationSpec EmptyTool(CamOperationSpec s)
    {
        foreach (string f in new[] { CamJobInfo.ToolNumberField, CamJobInfo.DiameterField, CamJobInfo.SpindleField, FeedXYField(s), FeedZField })
        {
            s = CamJobInfo.SetFieldState(s, f, true, false);
        }

        if (s.Kind == JobOpKind.Chamfer)
        {
            // OPS-A-02: nada suposto, os quatro campos do chanfro também nascem vazios
            foreach (string f in new[] { CamJobInfo.TipAngleField, CamJobInfo.ChamferWidthField, CamJobInfo.ChamferDepthField, CamJobInfo.ChamferLeadField })
            {
                s = CamJobInfo.SetFieldState(s, f, true, false);
            }
        }

        return s with { Tool = s.Tool with { Name = "" } };
    }

    /// <summary>
    /// Escolher a ferramenta do armário na operação: copia F, Ø e nome. Ø ausente no banco fica vazio na operação. Rotação e avanços só
    /// entram se cadastrados; senão a operação fica como estava (vazia continua vazia, nada sugerido). <paramref name="number"/> é o T
    /// (posição no magazine, <see cref="SuggestT"/>); sem ele o T começa igual ao F.
    /// </summary>
    public static CamOperationSpec Apply(CamOperationSpec s, BankTool t, int? number = null)
    {
        s = CamJobInfo.SetFieldState(s, CamJobInfo.ToolNumberField, false, false);
        s = CamJobInfo.SetFieldState(s, CamJobInfo.DiameterField, t.Diameter is null, false);
        CamTool tool = s.Tool with { Number = number ?? t.Number, F = t.Number, Diameter = t.Diameter ?? s.Tool.Diameter, Name = t.Name ?? "" };
        if (t.Rpm is { } rpm)
        {
            s = CamJobInfo.SetFieldState(s, CamJobInfo.SpindleField, false, false);
            tool = tool with { SpindleRpm = rpm };
        }

        if (t.FeedXY is { } xy)
        {
            s = CamJobInfo.SetFieldState(s, FeedXYField(s), false, false);
            tool = tool with { FeedXY = xy };
        }

        if (t.FeedZ is { } z)
        {
            s = CamJobInfo.SetFieldState(s, FeedZField, false, false);
            tool = tool with { FeedZ = z };
        }

        // CAM-FURO-02: a Furação guarda o ângulo da ponta do banco (usado em "ponta passa")
        if (s.Kind == JobOpKind.Drilling && s.Drill is { } drill && t.TipAngle is { } angle && angle > 0 && angle < 180)
        {
            s = CamJobInfo.SetMissing(s with { Drill = drill with { TipAngle = angle } }, CamJobInfo.TipAngleField, false);
        }

        // CAM-3D-01: operação 3D guarda a forma da ferramenta do banco (tipo e raio de canto)
        if (s.Surface3D is { } surface)
        {
            s = s with { Surface3D = surface with { ToolType = t.Type is { } type ? BankToolTypes.Code(type) : null, CornerRadius = t.CornerRadius ?? 0 } };
        }

        return s with { Tool = tool };
    }

    /// <summary>
    /// T sugerido ao escolher a ferramenta F na operação <paramref name="index"/>: o T que o mesmo F já usa no trabalho (CAM-AVISOS-01: a
    /// mesma ferramenta não ocupa dois lugares do magazine); senão o T atual, se nenhuma outra usa; senão o menor livre. Como no torno.
    /// </summary>
    public static int SuggestT(CamJob job, int index, int f)
    {
        static bool HasT(CamOperationSpec o) => !CamJobInfo.Unknown(o, CamJobInfo.ToolNumberField);
        CamOperationSpec s = job.Operations[index];
        CamOperationSpec[] others = [.. job.Operations.Where((o, i) => i != index && HasT(o))];
        if (others.FirstOrDefault(o => o.Tool.F == f) is { } same)
        {
            return same.Tool.Number;
        }

        if (HasT(s) && others.All(o => o.Tool.Number != s.Tool.Number))
        {
            return s.Tool.Number;
        }

        var used = others.Select(o => o.Tool.Number).ToHashSet();
        int n = 1;
        while (used.Contains(n))
        {
            n++;
        }

        return n;
    }

    /// <summary>
    /// A ferramenta do banco que a do trabalho representa. Com F, a de número F (nome e Ø são conferidos à parte, <see cref="SameTool"/>).
    /// Sem F (digitada ou trabalho antigo), a única com o mesmo Ø e nome; duas ou mais iguais = nenhuma. O T não conta.
    /// </summary>
    public static BankTool? Find(CamTool job, ToolBank? bank)
    {
        if (bank is null)
        {
            return null;
        }

        if (job.F is { } f)
        {
            return bank.Tools.FirstOrDefault(t => t.Number == f);
        }

        BankTool[] same = [.. bank.Tools.Where(t => SameDiameter(job, t) && SameName(job, t)).Take(2)];
        return same.Length == 1 ? same[0] : null;
    }

    /// <summary>
    /// BANCO-T-01: no CAM da fresa toda ferramenta vem do armário. Uma linha por operação ligada sem F, ou com um F que o banco ativo
    /// não tem. Qualquer linha aqui impede o programa. Ø ou nome diferentes do cadastro continuam só avisando (<see cref="Conflict"/>).
    /// </summary>
    public static IReadOnlyList<(int Index, string Error)> OutsideCabinet(CamJob job, ToolBank? bank)
    // TORNO-BANCO-01: com o F achado, o armário ainda precisa ter o que o Code pede para simular
    {
        ArgumentNullException.ThrowIfNull(job);
        var list = new List<(int, string)>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            string why;
            if (s.Tool.F is not { } f)
            {
                why = "escolha a ferramenta no armário";
            }
            else if (Find(s.Tool, bank) is not { } b)
            {
                why = $"F{f} não está no armário ativo";
            }
            else if (MissingForCode(b) is { Count: > 0 } missing)
            {
                why = $"F{f} não tem {string.Join(" nem ", missing)} no armário (o Code precisa para simular)";
            }
            else
            {
                continue;
            }

            list.Add((i, $"{CamJobInfo.OpTitle(i, s)}: {why}."));
        }

        return list;
    }

    /// <summary>TORNO-BANCO-01: dados da ferramenta de fresa que o Setup do Code pede e o banco não tem.</summary>
    public static IReadOnlyList<string> MissingForCode(BankTool t)
    {
        var missing = new List<string>();
        if (t.Diameter is not > 0)
        {
            missing.Add("Ø");
        }

        if (t.CuttingLength is not > 0)
        {
            missing.Add("comprimento de corte");
        }

        if (t.Type is BankToolType.Drill or BankToolType.CenterDrill && t.TipAngle is not > 0)
        {
            missing.Add("ângulo da ponta");
        }

        if (t.Type == BankToolType.BullNoseEndMill && t.CornerRadius is not > 0)
        {
            missing.Add("raio de canto");
        }

        return missing;
    }

    /// <summary>
    /// TORNO-BANCO-01: T sugerido ao escolher a ferramenta F numa operação do torno: o T que o mesmo F já usa; senão o T atual, se
    /// nenhuma outra operação usa; senão o menor livre.
    /// </summary>
    public static int LatheSuggestT(LatheJob job, int index, int f)
    {
        ArgumentNullException.ThrowIfNull(job);
        List<LatheTool> others = job.Operations.Where((o, i) => i != index && o.Enabled).Select(o => o.Tool).ToList();
        if (others.FirstOrDefault(t => t.F == f && t.Number > 0) is { } same)
        {
            return same.Number;
        }

        int current = index >= 0 && index < job.Operations.Count ? job.Operations[index].Tool.Number : 0;
        if (current is >= 1 and <= 99 && others.All(t => t.Number != current))
        {
            return current;
        }

        return Enumerable.Range(1, 99).FirstOrDefault(n => others.All(t => t.Number != n), 99);
    }

    /// <summary>
    /// TORNO-BANCO-01: no CAM do torno toda ferramenta vem do banco ativo, com o que o Code pede. Uma linha por operação ligada; qualquer
    /// linha impede o programa. Os dados conferidos são os da cópia na operação (os que vão para o programa).
    /// </summary>
    public static IReadOnlyList<(int Index, string Error)> LatheOutsideBank(LatheJob job, ToolBank? bank)
    {
        ArgumentNullException.ThrowIfNull(job);
        var list = new List<(int, string)>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (!s.Enabled)
            {
                continue;
            }

            LatheTool t = s.Tool;
            var missing = new List<string>();
            if (t.Type is null)
            {
                missing.Add("tipo");
            }

            if (t.Type is BankToolType.Drill or BankToolType.Tap)
            {
                if (t.Diameter is not > 0)
                {
                    missing.Add("Ø");
                }

                if (t.CuttingLength is not > 0)
                {
                    missing.Add("comprimento de corte");
                }

                if (t.Type == BankToolType.Drill && t.TipAngle is not > 0)
                {
                    missing.Add("ângulo da ponta");
                }
            }

            if (BankToolTypes.IsParting(t.Type) && t.InsertWidth is not > 0)
            {
                missing.Add("largura do inserto");
            }

            string why;
            if (t.F is not { } f)
            {
                why = "escolha a ferramenta no banco";
            }
            else if (bank is null || bank.Tools.All(x => x.Number != f))
            {
                why = $"F{f} não está no banco ativo";
            }
            else if (missing.Count > 0)
            {
                why = $"F{f} sem {string.Join(" nem ", missing)} (complete no banco e escolha de novo)";
            }
            else
            {
                continue;
            }

            list.Add((i, $"Operação {i + 1} (T{t.Number}): {why}."));
        }

        return list;
    }

    /// <summary>
    /// Aviso de ferramenta em conflito com o banco ativo (só avisa, não bloqueia; o valor do trabalho vale). Compara o que a operação usa
    /// da ferramenta: o Ø e o nome (só quando o banco tem o nome). Rotação e avanços não entram: são da operação. Com F, compara com a
    /// ferramenta F do banco; sem F, avisa quando não há uma única com o mesmo Ø e nome. Null = sem conflito, sem banco, ou Ø vazio.
    /// </summary>
    public static string? Conflict(CamOperationSpec s, ToolBank? bank)
    {
        CamTool job = s.Tool;
        if (bank is null || (job.F is null && CamJobInfo.Unknown(s, CamJobInfo.DiameterField)))
        {
            return null;
        }

        if (Find(job, bank) is not { } b)
        {
            string what = job.F is { } f ? $"F{f}"
                : $"A ferramenta {(job.Name.Length > 0 ? $"\"{job.Name}\" " : "")}Ø{N(job.Diameter)}";
            string why = job.F is null ? " (ou há mais de uma igual)" : "";
            return $"{what} não está no banco \"{bank.Name}\"{why}. O trabalho usa a cópia dele.";
        }

        var diffs = new List<string>();
        if (!CamJobInfo.Unknown(s, CamJobInfo.DiameterField) && !SameDiameter(job, b))
        {
            diffs.Add(b.Diameter is { } d ? $"Ø: trabalho {N(job.Diameter)} × banco {N(d)}" : $"Ø: trabalho {N(job.Diameter)} × banco sem Ø");
        }

        if (!SameName(job, b))
        {
            diffs.Add($"nome: trabalho \"{job.Name}\" × banco \"{b.Name}\"");
        }

        string inactive = b.Active ? "" : " (inativa no banco)";
        return diffs.Count == 0 ? null
            : $"F{b.Number} no banco \"{bank.Name}\"{inactive} é diferente do trabalho: {string.Join("; ", diffs)}. O trabalho usa a cópia dele.";
    }

    /// <summary>
    /// Aviso de T fora do banco ativo do torno (TORNO-T0): o mesmo texto do aviso da fresa para T que não está no banco. Só avisa; o
    /// trabalho usa a cópia dele. O torno não compara Ø nem nome (a operação não usa o Ø). Null = T no banco, sem banco ou T vazio.
    /// </summary>
    public static string? LatheConflict(LatheOperationSpec s, ToolBank? bank)
    {
        if (bank is null || s.MissingFields.Contains(LatheJobInfo.ToolNumberField))
        {
            return null;
        }

        // TORNO-BANCO-01: com F, é o F que identifica a ferramenta no banco; o T é só a posição na torre
        if (s.Tool.F is { } f)
        {
            return bank.Tools.Any(t => t.Number == f) ? null : $"F{f} não está no banco \"{bank.Name}\". O trabalho usa a cópia dele.";
        }

        return bank.Tools.Any(t => t.Number == s.Tool.Number)
            ? null
            : $"T{s.Tool.Number} não está no banco \"{bank.Name}\". O trabalho usa a cópia dele.";
    }

    /// <summary>
    /// TORNO-BEDAME-FACE-01: canal de face com ferramenta cujo tipo (copiado do banco) não é bedame de face. Só avisa (Conferir): o
    /// G-code sai igual. Tipo não informado (trabalho antigo, ferramenta digitada) não avisa: nada suposto. Null = sem aviso.
    /// </summary>
    public static string? FaceGrooveToolNote(LatheOperationSpec s)
    {
        if (s.Kind != LatheOpKind.FaceGrooving || s.Tool.Type is not { } type || type == BankToolType.PartFace)
        {
            return null;
        }

        return $"Canal de face com T{s.Tool.Number} ({TypeName(type)}): o canal de face pede bedame de face (lâmina paralela ao eixo). "
            + "Escolha no banco uma ferramenta do tipo \"Bedame de face\"; com outro tipo, a simulação corta com a forma dele.";
    }

    /// <summary>Ø do trabalho igual ao do banco (banco sem Ø conta como diferente).
    private static bool SameDiameter(CamTool job, BankTool b) => b.Diameter is { } d && Math.Abs(d - job.Diameter) <= 1e-6;

    /// <summary>Nome igual (só conta quando o banco tem o nome; espaços nas pontas não contam).</summary>
    private static bool SameName(CamTool job, BankTool b) => string.IsNullOrWhiteSpace(b.Name) || b.Name.Trim() == job.Name.Trim();

    /// <summary>
    /// A ferramenta do trabalho é a do banco, sem conflito: a mesma comparação de <see cref="Conflict"/> (Ø e nome), para uma ferramenta
    /// já gerada (sem campo vazio). Usada pelo pacote do CAM (UX-04h C). Inativa no banco não conta como conflito.
    /// </summary>
    public static bool SameTool(CamTool job, BankTool b) => (job.F is null || b.Number == job.F) && SameDiameter(job, b) && SameName(job, b);

    /// <summary>
    /// BANCO-01: "Atualizar o banco com esta": a ferramenta F do banco passa a ter o Ø e o nome do trabalho (só os campos com
    /// valor; tipo, arestas e o resto do cadastro ficam), marcada "a conferir". Null = sem F ou F fora do banco (use Adicionar).
    /// </summary>
    public static ToolBank? UpdateBank(ToolBank bank, CamOperationSpec s)
    {
        if (s.Tool.F is not { } f || bank.Tools.FirstOrDefault(t => t.Number == f) is not { } b)
        {
            return null;
        }

        string name = s.Tool.Name.Trim();
        BankTool updated = b with
        {
            Diameter = CamJobInfo.Unknown(s, CamJobInfo.DiameterField) ? b.Diameter : s.Tool.Diameter,
            Name = name.Length == 0 ? b.Name : name[..Math.Min(name.Length, ToolBank.MaxNameLength)],
            ToCheck = true,
        };
        return bank.With(updated);
    }

    /// <summary>
    /// "Adicionar ao banco" a ferramenta digitada na operação: cria no armário com a marca "a conferir" e copia só os campos com valor
    /// (vazio continua ausente; tipo fica ausente). Sem <paramref name="number"/>, usa o menor F livre (o T não vira F). F já existente:
    /// recusa com o motivo e oferece o próximo livre; sem F livre, recusa com o motivo. Quem chama grava o F na operação.
    /// </summary>
    public static BankAddResult AddToBank(ToolBank bank, CamOperationSpec s, int? number = null)
    {
        if (number is null && CamJobInfo.Unknown(s, CamJobInfo.DiameterField))
        {
            return new BankAddResult(null, null, "Digite o Ø da ferramenta antes de adicionar ao banco.", null);
        }

        if ((number ?? bank.NextFreeNumber(0)) is not { } f)
        {
            return new BankAddResult(null, null, $"Não há F livre neste banco (vai de 1 a {ToolBank.MaxNumber(bank.Machine)}).", null);
        }

        if (bank.Tools.Any(x => x.Number == f))
        {
            int? free = bank.NextFreeNumber(f);
            string reason = $"F{f} já existe no banco \"{bank.Name}\".";
            return new BankAddResult(null, null,
                free is null ? reason + $" Não há F livre neste banco (vai de 1 a {ToolBank.MaxNumber(bank.Machine)})." : reason, free);
        }

        double? Value(string field, double v) => CamJobInfo.Unknown(s, field) ? null : v;
        string name = s.Tool.Name.Trim();
        var tool = new BankTool(f)
        {
            Name = name.Length == 0 ? null : name[..Math.Min(name.Length, ToolBank.MaxNameLength)],
            Diameter = Value(CamJobInfo.DiameterField, s.Tool.Diameter),
            Rpm = Value(CamJobInfo.SpindleField, s.Tool.SpindleRpm),
            FeedXY = Value(FeedXYField(s), s.Tool.FeedXY),
            FeedZ = Value(FeedZField, s.Tool.FeedZ),
            ToCheck = true,
        };
        if (bank.CanAdd(tool) is { } error)
        {
            return new BankAddResult(null, null, error, null);
        }

        return new BankAddResult(bank.With(tool), tool, null, null);
    }
}
