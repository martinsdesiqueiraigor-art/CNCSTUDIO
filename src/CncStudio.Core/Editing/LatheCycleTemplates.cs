using System.Globalization;
using System.Text;

namespace CncStudio.Core.Editing;

/// <summary>Passo do assistente onde o campo aparece.</summary>
public enum CycleStep
{
    /// <summary>Ferramenta, rotação, sentido e refrigeração.</summary>
    Header,

    /// <summary>Ponto de aproximação e recuo final.</summary>
    Approach,

    /// <summary>Os campos do ciclo.</summary>
    Cycle,
}

/// <summary>Como o valor do campo é lido e escrito.</summary>
public enum CycleFieldKind
{
    /// <summary>Número com ponto (mm, mm/rot, rpm…), escrito como o Fanuc ("26." ou "0.25").</summary>
    Number,

    /// <summary>Inteiro sem ponto (µm, contagem, número de bloco, ângulo).</summary>
    Integer,

    /// <summary>Lista de números separados por espaço (passes extras do G90/G92/G94).</summary>
    NumberList,

    /// <summary>Texto livre (ferramenta, comentário).</summary>
    Text,

    /// <summary>Escolha entre opções fixas (G96/G97, M3/M4).</summary>
    Choice,

    /// <summary>Liga/desliga ("1" ligado).</summary>
    Flag,
}

/// <summary>Campo do assistente: chave, rótulo, unidade, passo e explicação.</summary>
public sealed record CycleField(
    string Key,
    string Label,
    CycleStep Step,
    CycleFieldKind Kind,
    bool Required,
    string Unit = "",
    string Help = "",
    IReadOnlyList<string>? Options = null)
{
    /// <summary>Unidade em µm: a tela mostra o valor em mm embaixo.</summary>
    public bool IsMicron => Unit == "µm";
}

/// <summary>Ciclo do torno Fanuc (formato de dois blocos 0i/21i) que o simulador entende.</summary>
public sealed record LatheCycle(string Code, string Name, string Description, string Group, IReadOnlyList<CycleField> Fields, bool HasProfile)
{
    /// <summary>Rosca: a rotação tem de ser fixa (G97).</summary>
    public bool IsThread => Code is "G76" or "G92";
}

/// <summary>Resultado da montagem: as linhas, o que impede de inserir e os avisos de conferência.</summary>
public sealed record CycleBuild(IReadOnlyList<string> Lines, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings)
{
    /// <summary>Sem problema: pode ir para o programa.</summary>
    public bool Ok => Problems.Count == 0;
}

/// <summary>
/// CODE-CICLOS-01: modelos dos ciclos do torno Fanuc para a ajuda de programação do Editar.
/// Monta o bloco completo (cabeçalho, aproximação, ciclo, perfil e recuo) a partir dos campos.
/// Nada suposto: campo vazio fica fora do bloco; obrigatório vazio vira problema.
/// </summary>
public static class LatheCycleTemplates
{
    private const string Desbaste = "Desbaste";
    private const string Rosca = "Rosca";
    private const string CanalFuro = "Canal/Furo";

    /// <summary>Campos comuns do cabeçalho e da aproximação (os mesmos em todos os ciclos).</summary>
    public static IReadOnlyList<CycleField> CommonFields { get; } =
    [
        new("tool", "Ferramenta", CycleStep.Header, CycleFieldKind.Text, false, Help: "Ex.: T0404 (ferramenta 4, corretor 4)."),
        new("comment", "Comentário", CycleStep.Header, CycleFieldKind.Text, false, Help: "Vai entre parênteses na linha do T."),
        new("speedMode", "Rotação", CycleStep.Header, CycleFieldKind.Choice, false, Help: "G96 = velocidade de corte constante (m/min); G97 = rpm fixo.", Options: ["G97", "G96"]),
        new("speed", "S", CycleStep.Header, CycleFieldKind.Number, false, "rpm ou m/min", "Com G97 em rpm; com G96 em m/min."),
        new("maxRpm", "Rotação máxima (G50)", CycleStep.Header, CycleFieldKind.Number, false, "rpm", "Só com G96: limita a rotação perto do centro."),
        new("direction", "Sentido", CycleStep.Header, CycleFieldKind.Choice, false, Options: ["M3", "M4"]),
        new("coolant", "Ligar refrigeração (M8)", CycleStep.Header, CycleFieldKind.Flag, false),
        new("appX", "X de aproximação", CycleStep.Approach, CycleFieldKind.Number, true, "mm Ø", "Ponto inicial do ciclo (G00), fora do material."),
        new("appZ", "Z de aproximação", CycleStep.Approach, CycleFieldKind.Number, true, "mm", "Antes da face."),
        new("retX", "X do recuo final", CycleStep.Approach, CycleFieldKind.Number, false, "mm Ø", "Com X e Z do recuo, o bloco termina com G00 (e M9 se ligou o M8)."),
        new("retZ", "Z do recuo final", CycleStep.Approach, CycleFieldKind.Number, false, "mm"),
    ];

    private static CycleField F(string key, string label, CycleFieldKind kind, bool required, string unit = "", string help = "") =>
        new(key, label, CycleStep.Cycle, kind, required, unit, help);

    private static readonly CycleField[] ProfileCycleFields =
    [
        F("ns", "N inicial do perfil (P)", CycleFieldKind.Integer, true, "", "Número do 1º bloco do perfil."),
        F("nf", "N final do perfil (Q)", CycleFieldKind.Integer, true, "", "Número do último bloco do perfil."),
        F("finishX", "Sobremetal em X (U)", CycleFieldKind.Number, false, "mm Ø", "Deixa para o acabamento (G70)."),
        F("finishZ", "Sobremetal em Z (W)", CycleFieldKind.Number, false, "mm"),
        F("feed", "Avanço F", CycleFieldKind.Number, false, "mm/rot"),
    ];

    /// <summary>Os ciclos, na ordem da lista.</summary>
    public static IReadOnlyList<LatheCycle> All { get; } =
    [
        new("G71", "Desbaste longitudinal", "Tira material ao longo de Z seguindo um perfil.", Desbaste,
        [
            F("depth", "Profundidade por passe (U)", CycleFieldKind.Number, true, "mm raio", "Δd: quanto cada passe entra, em raio."),
            F("retract", "Recuo (R)", CycleFieldKind.Number, true, "mm", "e: quanto sai a cada passe."),
            .. ProfileCycleFields,
        ], HasProfile: true),
        new("G72", "Desbaste de face", "Tira material em passes de face (em X).", Desbaste,
        [
            F("depth", "Profundidade por passe (W)", CycleFieldKind.Number, true, "mm", "Δd: quanto cada passe entra em Z."),
            F("retract", "Recuo (R)", CycleFieldKind.Number, true, "mm"),
            .. ProfileCycleFields,
        ], HasProfile: true),
        new("G73", "Repetição de padrão", "Repete o perfil inteiro, para peça forjada ou fundida.", Desbaste,
        [
            F("reliefX", "Afastamento em X (U)", CycleFieldKind.Number, true, "mm raio", "Δi: sobra total em X, em raio."),
            F("reliefZ", "Afastamento em Z (W)", CycleFieldKind.Number, true, "mm", "Δk: sobra total em Z."),
            F("passes", "Número de passes (R)", CycleFieldKind.Integer, true, "", "d: quantas vezes repete."),
            .. ProfileCycleFields,
        ], HasProfile: true),
        new("G70", "Acabamento", "Passa uma vez no perfil do G71, G72 ou G73.", Desbaste,
        [
            F("ns", "N inicial do perfil (P)", CycleFieldKind.Integer, true),
            F("nf", "N final do perfil (Q)", CycleFieldKind.Integer, true),
        ], HasProfile: false),
        new("G90", "Torneamento simples", "Um passe reto ou cônico por bloco.", Desbaste,
        [
            F("x", "X do passe", CycleFieldKind.Number, true, "mm Ø"),
            F("z", "Z final", CycleFieldKind.Number, true, "mm"),
            F("taper", "Conicidade (R)", CycleFieldKind.Number, false, "mm raio", "Diferença de raio entre o início e o fim."),
            F("feed", "Avanço F", CycleFieldKind.Number, true, "mm/rot"),
            F("more", "Mais passes em X", CycleFieldKind.NumberList, false, "mm Ø", "Ex.: 28 26 24 (um bloco por valor)."),
        ], HasProfile: false),
        new("G94", "Faceamento simples", "Um passe de face por bloco.", Desbaste,
        [
            F("x", "X final", CycleFieldKind.Number, true, "mm Ø"),
            F("z", "Z do passe", CycleFieldKind.Number, true, "mm"),
            F("taper", "Conicidade (R)", CycleFieldKind.Number, false, "mm", "Diferença em Z entre o início e o fim."),
            F("feed", "Avanço F", CycleFieldKind.Number, true, "mm/rot"),
            F("more", "Mais passes em Z", CycleFieldKind.NumberList, false, "mm", "Ex.: -1 -2 -3 (um bloco por valor)."),
        ], HasProfile: false),
        new("G76", "Rosca em vários passes", "Calcula os passes até a raiz.", Rosca,
        [
            F("finishPasses", "Passes de acabamento (P m)", CycleFieldKind.Integer, true, "", "1 a 99."),
            F("chamfer", "Saída chanfrada (P r)", CycleFieldKind.Integer, true, "décimos do passo", "0 a 99 (0 = sem chanfro)."),
            F("angle", "Ângulo da ferramenta (P a)", CycleFieldKind.Integer, true, "°", "0, 29, 30, 55, 60 ou 80."),
            F("minCut", "Corte mínimo (Q)", CycleFieldKind.Integer, true, "µm", "Δdmin: nenhum passe menor que isso."),
            F("finish", "Sobremetal de acabamento (R)", CycleFieldKind.Number, true, "mm"),
            F("x", "X da raiz", CycleFieldKind.Number, true, "mm Ø"),
            F("z", "Z do fim da rosca", CycleFieldKind.Number, true, "mm"),
            F("taper", "Conicidade (R)", CycleFieldKind.Number, false, "mm raio"),
            F("height", "Altura do filete (P)", CycleFieldKind.Integer, true, "µm", "k, em raio."),
            F("firstCut", "1º passe (Q)", CycleFieldKind.Integer, true, "µm", "Δd do primeiro passe, em raio."),
            F("pitch", "Passo F", CycleFieldKind.Number, true, "mm"),
        ], HasProfile: false),
        new("G92", "Rosca simples", "Um passe de rosca por bloco.", Rosca,
        [
            F("x", "X do passe", CycleFieldKind.Number, true, "mm Ø"),
            F("z", "Z do fim da rosca", CycleFieldKind.Number, true, "mm"),
            F("taper", "Conicidade (R)", CycleFieldKind.Number, false, "mm raio"),
            F("pitch", "Passo F", CycleFieldKind.Number, true, "mm"),
            F("more", "Mais passes em X", CycleFieldKind.NumberList, false, "mm Ø", "Ex.: 27.4 27 26.7 (um bloco por valor)."),
        ], HasProfile: false),
        new("G75", "Canal em X", "Bicadas em X; anda em Z entre os canais.", CanalFuro,
        [
            F("peckRetract", "Recuo da bicada (R)", CycleFieldKind.Number, true, "mm", "e: quanto volta a cada bicada."),
            F("x", "X do fundo", CycleFieldKind.Number, true, "mm Ø"),
            F("z", "Z do último canal", CycleFieldKind.Number, false, "mm", "Vazio = um canal só, no Z de aproximação."),
            F("peck", "Bicada em X (P)", CycleFieldKind.Integer, true, "µm", "Δi, em raio."),
            F("shift", "Deslocamento em Z (Q)", CycleFieldKind.Integer, false, "µm", "Δk entre canais; obrigatório com Z."),
            F("feed", "Avanço F", CycleFieldKind.Number, true, "mm/rot"),
        ], HasProfile: false),
        new("G74", "Furo / canal de face", "Bicadas em Z; anda em X entre as colunas.", CanalFuro,
        [
            F("peckRetract", "Recuo da bicada (R)", CycleFieldKind.Number, true, "mm"),
            F("x", "X da última coluna", CycleFieldKind.Number, false, "mm Ø", "Vazio = furo no centro (X de aproximação)."),
            F("z", "Z do fundo", CycleFieldKind.Number, true, "mm"),
            F("shift", "Deslocamento em X (P)", CycleFieldKind.Integer, false, "µm", "Δi entre colunas; obrigatório com X."),
            F("peck", "Bicada em Z (Q)", CycleFieldKind.Integer, true, "µm", "Δk."),
            F("feed", "Avanço F", CycleFieldKind.Number, true, "mm/rot"),
        ], HasProfile: false),
    ];

    /// <summary>Ciclo pelo código ("G76"), sem diferenciar maiúscula.</summary>
    public static LatheCycle? Find(string code) =>
        All.FirstOrDefault(c => string.Equals(c.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Monta o bloco completo: [T (comentário)] [G50 S] [G96/G97 S M3/M4 M8] G00 aproximação, o ciclo,
    /// o perfil (G71/G72/G73) e [G00 recuo M9]. Valores com vírgula ou ponto.
    /// Com "cycleOnly" (DESK-CICLOS-01, gaveta do desktop): só as linhas do ciclo, sem cabeçalho, aproximação nem
    /// recuo; appX/appZ, se vierem (lidos do programa), servem só para os avisos.
    /// </summary>
    public static CycleBuild Build(string code, IReadOnlyDictionary<string, string> values, IReadOnlyList<(double X, double Z)>? profile = null, bool writeProfile = true, bool cycleOnly = false)
    {
        var problems = new List<string>();
        var warnings = new List<string>();
        var lines = new List<string>();
        LatheCycle? cycle = Find(code);
        if (cycle is null)
        {
            return new CycleBuild(lines, [$"Ciclo {code} não existe na ajuda do torno Fanuc."], warnings);
        }

        var reader = new Reader(values, problems);
        foreach (CycleField field in cycleOnly ? cycle.Fields : CommonFields.Concat(cycle.Fields))
        {
            reader.Check(field);
        }

        bool coolant = !cycleOnly && reader.Flag("coolant");
        if (!cycleOnly)
        {
            BuildHeader(cycle, reader, coolant, lines, problems, warnings);
        }

        // Aproximação
        double? appX = reader.Number("appX");
        double? appZ = reader.Number("appZ");
        if (!cycleOnly && appX is { } ax && appZ is { } az)
        {
            lines.Add($"G00 X{Num(ax)} Z{Num(az)}");
        }

        BuildCycle(cycle, reader, appX, appZ, writeProfile ? profile : null, writeProfile, lines, problems, warnings);
        if (!cycleOnly)
        {
            BuildRetract(reader, coolant, lines, problems);
        }

        return new CycleBuild(lines, problems.Distinct().ToList(), warnings);
    }

    /// <summary>T (comentário), G50 e a linha da rotação.</summary>
    private static void BuildHeader(LatheCycle cycle, Reader reader, bool coolant, List<string> lines, List<string> problems, List<string> warnings)
    {
        string tool = reader.Text("tool").ToUpperInvariant();
        string comment = reader.Text("comment").ToUpperInvariant().Replace("(", "", StringComparison.Ordinal).Replace(")", "", StringComparison.Ordinal);
        if (tool.Length > 0)
        {
            lines.Add(comment.Length > 0 ? $"{tool} ({comment})" : tool);
        }
        else if (comment.Length > 0)
        {
            lines.Add($"({comment})");
        }

        string mode = reader.Text("speedMode").ToUpperInvariant();
        double? speed = reader.Number("speed");
        double? maxRpm = reader.Number("maxRpm");
        bool css = mode == "G96";
        if (cycle.IsThread && css)
        {
            problems.Add("Rosca pede rotação fixa: escolha G97.");
        }

        if (speed is not null && mode.Length == 0)
        {
            problems.Add("Rotação: escolha G96 ou G97.");
        }

        if (speed is <= 0)
        {
            problems.Add("A rotação S tem de ser maior que zero.");
        }

        if (css && maxRpm is { } max)
        {
            lines.Add($"G50 S{Speed(max)}");
        }
        else if (!css && maxRpm is not null)
        {
            warnings.Add("Rotação máxima (G50) só vale com G96: ficou fora.");
        }

        var spindle = new StringBuilder();
        if (speed is { } s && mode.Length > 0)
        {
            spindle.Append(css ? "G96" : "G97").Append(" S").Append(Speed(s));
        }
        else if (mode.Length > 0)
        {
            spindle.Append(mode);
        }

        string direction = reader.Text("direction").ToUpperInvariant();
        if (direction.Length > 0)
        {
            spindle.Append(spindle.Length > 0 ? " " : "").Append(direction);
        }

        if (coolant)
        {
            spindle.Append(spindle.Length > 0 ? " " : "").Append("M8");
        }

        if (spindle.Length > 0)
        {
            lines.Add(spindle.ToString());
        }
    }

    /// <summary>As linhas do ciclo (e o perfil do G71/G72/G73, quando pedido).</summary>
    private static void BuildCycle(LatheCycle cycle, Reader reader, double? appX, double? appZ, IReadOnlyList<(double X, double Z)>? profile, bool writeProfile,
        List<string> lines, List<string> problems, List<string> warnings)
    {
        switch (cycle.Code)
        {
            case "G71" or "G72" or "G73":
                BuildProfileCycle(cycle.Code, reader, profile, lines, problems, writeProfile);
                break;
            case "G70":
                if (reader.Int("ns") is { } ns && reader.Int("nf") is { } nf)
                {
                    if (nf <= ns)
                    {
                        problems.Add("O N final do perfil tem de ser maior que o inicial.");
                    }

                    lines.Add($"G70 P{ns} Q{nf}");
                }

                break;
            case "G90" or "G92" or "G94":
                BuildSimpleCycle(cycle.Code, reader, appX, appZ, lines, problems, warnings);
                break;
            case "G76":
                BuildThreading(reader, appX, appZ, lines, problems, warnings);
                break;
            case "G74" or "G75":
                BuildGrooving(cycle.Code, reader, lines, problems);
                break;
        }
    }

    /// <summary>G00 do recuo final (e M9 se ligou o M8).</summary>
    private static void BuildRetract(Reader reader, bool coolant, List<string> lines, List<string> problems)
    {
        double? retX = reader.Number("retX");
        double? retZ = reader.Number("retZ");
        if (retX is { } rx && retZ is { } rz)
        {
            lines.Add($"G00 X{Num(rx)} Z{Num(rz)}");
            if (coolant)
            {
                lines.Add("M9");
            }
        }
        else if (retX is not null || retZ is not null)
        {
            problems.Add("Recuo final: preencha X e Z, ou deixe os dois vazios.");
        }
    }

    private static void BuildProfileCycle(string code, Reader r, IReadOnlyList<(double X, double Z)>? profile, List<string> lines, List<string> problems, bool writeProfile)
    {
        int? ns = r.Int("ns");
        int? nf = r.Int("nf");
        if (ns is { } a && nf is { } b && b <= a)
        {
            problems.Add("O N final do perfil tem de ser maior que o inicial.");
        }

        string first = code switch
        {
            "G71" => $"G71 U{Opt(r.Number("depth"))} R{Opt(r.Number("retract"))}",
            "G72" => $"G72 W{Opt(r.Number("depth"))} R{Opt(r.Number("retract"))}",
            _ => $"G73 U{Opt(r.Number("reliefX"))} W{Opt(r.Number("reliefZ"))} R{Opt(r.Int("passes"))}",
        };
        if (code == "G73" && r.Int("passes") is < 1)
        {
            problems.Add("O número de passes do G73 tem de ser 1 ou mais.");
        }

        if (r.Number("depth") is <= 0)
        {
            problems.Add("A profundidade por passe tem de ser maior que zero.");
        }

        var second = new StringBuilder($"{code} P{Opt(ns)} Q{Opt(nf)}");
        if (r.Number("finishX") is { } u)
        {
            second.Append(" U").Append(Num(u));
        }

        if (r.Number("finishZ") is { } w)
        {
            second.Append(" W").Append(Num(w));
        }

        if (r.Number("feed") is { } f)
        {
            second.Append(" F").Append(Num(f));
        }

        lines.Add(first);
        lines.Add(second.ToString());

        // Perfil: o 1º bloco só anda no eixo de entrada (X no G71, Z no G72), como pede o tipo I.
        // writeProfile = false: o perfil já está em outro lugar do programa e fica como está
        if (!writeProfile)
        {
            return;
        }

        if (profile is null || profile.Count < 2)
        {
            problems.Add("O perfil precisa de pelo menos 2 pontos.");
            return;
        }

        if (ns is not { } start || nf is not { } end)
        {
            return;
        }

        var p0 = profile[0];
        if (code == "G72")
        {
            lines.Add($"N{start} G00 Z{Num(p0.Z)}");
            lines.Add($"G01 X{Num(p0.X)}");
        }
        else
        {
            lines.Add($"N{start} G00 X{Num(p0.X)}");
            lines.Add($"G01 Z{Num(p0.Z)}");
        }

        for (int i = 1; i < profile.Count; i++)
        {
            var (x, z) = profile[i];
            var (px, pz) = profile[i - 1];
            var move = new StringBuilder();
            if (i == profile.Count - 1)
            {
                move.Append('N').Append(end).Append(' ');
            }

            move.Append("G01");
            if (Math.Abs(x - px) > 1e-9 || i == profile.Count - 1)
            {
                move.Append(" X").Append(Num(x));
            }

            if (Math.Abs(z - pz) > 1e-9)
            {
                move.Append(" Z").Append(Num(z));
            }

            lines.Add(move.ToString());
        }
    }

    private static void BuildSimpleCycle(string code, Reader r, double? appX, double? appZ, List<string> lines, List<string> problems, List<string> warnings)
    {
        double? x = r.Number("x");
        double? z = r.Number("z");
        double? taper = r.Number("taper");
        double? feed = code == "G92" ? r.Number("pitch") : r.Number("feed");
        if (feed is <= 0)
        {
            problems.Add(code == "G92" ? "O passo F tem de ser maior que zero." : "O avanço F tem de ser maior que zero.");
        }

        if (x is null || z is null || feed is null)
        {
            return;
        }

        var block = new StringBuilder($"{code} X{Num(x.Value)} Z{Num(z.Value)}");
        if (taper is { } t)
        {
            block.Append(" R").Append(Num(t));
        }

        block.Append(" F").Append(Num(feed.Value));
        lines.Add(block.ToString());
        foreach (double extra in r.List("more"))
        {
            lines.Add(code == "G94" ? $"Z{Num(extra)}" : $"X{Num(extra)}");
        }

        if (code != "G94" && appZ is { } az && Math.Abs(az - z.Value) < 1e-9)
        {
            warnings.Add("Z final igual ao Z de aproximação: o passe não anda.");
        }

        if (code == "G94" && appX is { } ax && Math.Abs(ax - x.Value) < 1e-9)
        {
            warnings.Add("X final igual ao X de aproximação: o passe não anda.");
        }
    }

    private static void BuildThreading(Reader r, double? appX, double? appZ, List<string> lines, List<string> problems, List<string> warnings)
    {
        int? m = r.Int("finishPasses");
        int? chamfer = r.Int("chamfer");
        int? angle = r.Int("angle");
        int? minCut = r.Int("minCut");
        double? finish = r.Number("finish");
        double? x = r.Number("x");
        double? z = r.Number("z");
        double? taper = r.Number("taper");
        int? height = r.Int("height");
        int? firstCut = r.Int("firstCut");
        double? pitch = r.Number("pitch");

        if (m is < 1 or > 99)
        {
            problems.Add("Passes de acabamento: de 1 a 99.");
        }

        if (chamfer is < 0 or > 99)
        {
            problems.Add("Saída chanfrada: de 0 a 99.");
        }

        if (angle is { } a && a is not (0 or 29 or 30 or 55 or 60 or 80))
        {
            problems.Add("Ângulo da ferramenta: 0, 29, 30, 55, 60 ou 80.");
        }

        if (height is <= 0)
        {
            problems.Add("A altura do filete tem de ser maior que zero.");
        }

        if (firstCut is <= 0)
        {
            problems.Add("O 1º passe tem de ser maior que zero.");
        }

        if (pitch is <= 0)
        {
            problems.Add("O passo F tem de ser maior que zero.");
        }

        if (firstCut is { } q && height is { } k && q > k)
        {
            warnings.Add("O 1º passe é maior que a altura do filete.");
        }

        if (appX is { } ax && x is { } xr && height is { } h && Math.Abs(ax - xr) * 1000 / 2 < h - 1e-6)
        {
            warnings.Add("X de aproximação mais perto da raiz que a altura do filete: confira se está fora do material.");
        }

        if (appZ is { } az && z is { } zz && Math.Abs(az - zz) < 1e-9)
        {
            warnings.Add("Z do fim igual ao Z de aproximação: a rosca não anda.");
        }

        if (m is null || chamfer is null || angle is null || minCut is null || finish is null || x is null || z is null || height is null || firstCut is null || pitch is null)
        {
            return;
        }

        lines.Add(string.Create(CultureInfo.InvariantCulture, $"G76 P{m:00}{chamfer:00}{angle:00} Q{minCut} R{Num(finish.Value)}"));
        var second = new StringBuilder($"G76 X{Num(x.Value)} Z{Num(z.Value)}");
        if (taper is { } t)
        {
            second.Append(" R").Append(Num(t));
        }

        second.Append(CultureInfo.InvariantCulture, $" P{height} Q{firstCut} F{Num(pitch.Value)}");
        lines.Add(second.ToString());
    }

    private static void BuildGrooving(string code, Reader r, List<string> lines, List<string> problems)
    {
        double? retract = r.Number("peckRetract");
        double? x = r.Number("x");
        double? z = r.Number("z");
        int? peck = r.Int("peck");
        int? shift = r.Int("shift");
        double? feed = r.Number("feed");
        bool face = code == "G74";
        if (peck is <= 0)
        {
            problems.Add("A bicada tem de ser maior que zero.");
        }

        if ((face ? x : z) is not null && shift is not > 0)
        {
            problems.Add(face ? "Com X da última coluna, preencha o deslocamento em X (P)." : "Com Z do último canal, preencha o deslocamento em Z (Q).");
        }

        if (feed is <= 0)
        {
            problems.Add("O avanço F tem de ser maior que zero.");
        }

        if (retract is { } e)
        {
            lines.Add($"{code} R{Num(e)}");
        }

        var block = new StringBuilder(code);
        if (x is { } xv)
        {
            block.Append(" X").Append(Num(xv));
        }

        if (z is { } zv)
        {
            block.Append(" Z").Append(Num(zv));
        }

        int? p = face ? shift : peck;
        int? q = face ? peck : shift;
        if (p is { } pv)
        {
            block.Append(CultureInfo.InvariantCulture, $" P{pv}");
        }

        if (q is { } qv)
        {
            block.Append(CultureInfo.InvariantCulture, $" Q{qv}");
        }

        if (feed is { } f)
        {
            block.Append(" F").Append(Num(f));
        }

        lines.Add(block.ToString());
    }

    /// <summary>S sem ponto quando é inteiro (S700), como se escreve rotação.</summary>
    private static string Speed(double value) =>
        Math.Abs(value - Math.Round(value)) < 1e-9 ? Math.Round(value).ToString(CultureInfo.InvariantCulture) : Num(value);

    private static string Opt(double? v) => v is { } d ? Num(d) : "";

    private static string Opt(int? v) => v is { } i ? i.ToString(CultureInfo.InvariantCulture) : "";

    /// <summary>Número como o Fanuc escreve: inteiro com ponto ("26."), decimal sem zeros sobrando ("0.25").</summary>
    public static string Num(double value)
    {
        double rounded = Math.Round(value, 4);
        if (Math.Abs(rounded) < 1e-12)
        {
            rounded = 0;
        }

        string text = rounded.ToString("0.####", CultureInfo.InvariantCulture);
        return text.Contains('.', StringComparison.Ordinal) ? text : text + ".";
    }

    /// <summary>Lê os campos e anota o que falta ou não é número.</summary>
    private sealed class Reader(IReadOnlyDictionary<string, string> values, List<string> problems)
    {
        private readonly Dictionary<string, CycleField> _fields = [];

        private string Raw(string key) => values.TryGetValue(key, out string? v) ? (v ?? "").Trim() : "";

        public void Check(CycleField field)
        {
            _fields[field.Key] = field;
            string raw = Raw(field.Key);
            if (raw.Length == 0)
            {
                if (field.Required)
                {
                    problems.Add($"Falta: {field.Label}.");
                }

                return;
            }

            bool ok = field.Kind switch
            {
                CycleFieldKind.Number => TryNumber(raw, out _),
                CycleFieldKind.Integer => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
                CycleFieldKind.NumberList => raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(p => TryNumber(p, out _)),
                CycleFieldKind.Choice => field.Options?.Contains(raw.ToUpperInvariant()) ?? true,
                _ => true,
            };
            if (!ok)
            {
                problems.Add(field.Kind == CycleFieldKind.Integer
                    ? $"{field.Label}: use um número inteiro{(field.IsMicron ? " em µm (sem ponto)" : "")}."
                    : $"{field.Label}: valor inválido.");
            }
        }

        public string Text(string key) => Raw(key);

        public bool Flag(string key) => Raw(key) is "1" or "true" or "True" or "sim";

        public double? Number(string key) => TryNumber(Raw(key), out double v) ? v : null;

        public int? Int(string key) => int.TryParse(Raw(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : null;

        public IEnumerable<double> List(string key) =>
            Raw(key).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => TryNumber(p, out double v) ? (double?)v : null).OfType<double>();

        private static bool TryNumber(string raw, out double value) =>
            double.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }
}
