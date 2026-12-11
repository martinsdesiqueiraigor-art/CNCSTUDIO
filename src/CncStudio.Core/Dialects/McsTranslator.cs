using System.Globalization;
using System.Text;
using CncStudio.Core.Parsing;

namespace CncStudio.Core.Dialects;

/// <summary>Parâmetros de um ciclo MCS (CYC CALL n NOME + linhas "NOME valor").</summary>
/// <param name="LineNumber">Linha do CYC CALL (base 1).</param>
/// <param name="Number">Número do ciclo (22, 23, 24, 33...).</param>
/// <param name="Name">Nome escrito depois do número (DLONG, CANAL...), ou vazio.</param>
/// <param name="Values">Parâmetros na ordem, com o nome em maiúsculas e sem espaços ("NCANAIS", "V.CORTE").</param>
public sealed record McsCycle(int LineNumber, int Number, string Name, IReadOnlyList<KeyValuePair<string, double>> Values)
{
    /// <summary>Valor de um parâmetro (nome sem espaços), ou null se não veio.</summary>
    public double? Get(string name)
    {
        foreach (KeyValuePair<string, double> pair in Values)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }
}

/// <summary>Resultado da tradução: texto ISO (uma linha por linha do original), avisos, ciclos e perfis.</summary>
public sealed record McsTranslation(
    string Text,
    IReadOnlyList<ParseDiagnostic> Diagnostics,
    IReadOnlyList<McsCycle> Cycles,
    IReadOnlyDictionary<int, int> LabelLines);

/// <summary>
/// MCS-01: lê um programa do comando MCS série 500 (torno) e escreve o equivalente em ISO (Fanuc de torno),
/// linha por linha, para o mesmo interpretador desenhar. As linhas do original e da tradução são as mesmas,
/// então avisos e o passo a passo apontam para a linha que o usuário escreveu.
///
/// Fontes: apostila "Comando MCS série 500" (ciclos e códigos M), artigo COBEF 2013 (listagem MCS) e um
/// programa real enviado pelo Igor (docs/tarefas/MCS-01.md). O que não está nessas fontes não é suposto:
/// vira aviso "não suportado".
/// </summary>
public static class McsTranslator
{
    /// <summary>Base do número de programa ISO usado para as sub-rotinas LBS SET n (O9001...).</summary>
    public const int LabelProgramBase = 9000;

    private static readonly HashSet<int> CyclesWithParameters = [3, 22, 23, 24, 33, 34];

    // Códigos M só de máquina (apostila): placa, contraponto, gamas, parada precisa. Não mexem no desenho.
    private static readonly HashSet<int> MachineOnlyM = [28, 29, 37, 38, 39, 40, 41, 46, 47, 68, 69, 97];

    private static readonly Dictionary<int, string> CycleNames = new()
    {
        [1] = "tempo de espera",
        [3] = "rosca passe a passe",
        [4] = "zero peça",
        [22] = "canal",
        [23] = "furação profunda",
        [24] = "desbaste longitudinal",
        [33] = "rosca",
        [34] = "desbaste transversal",
    };

    /// <summary>Traduz o programa inteiro.</summary>
    public static McsTranslation Translate(string text)
    {
        var state = new State();
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        bool colonStyle = lines.Any(l => l.TrimStart().StartsWith(':'));

        // Sub-rotinas definidas depois do fim do programa (M30/M02): viram O9001... M99
        var labelLines = new Dictionary<int, int>();
        bool ended = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string body = Body(lines[i], out _);
            if (!ended && IsProgramEnd(body))
            {
                ended = true;
            }

            if (TryLabelSet(body, out int label) && label > 0)
            {
                labelLines.TryAdd(label, i + 1);
                if (ended)
                {
                    state.LabelsAfterEnd.Add(label);
                }
            }
        }

        var output = new StringBuilder();
        McsCycle? openCycle = null;
        var cycleValues = new List<KeyValuePair<string, double>>();
        var cycleSlots = new List<int>(); // linhas da tradução do ciclo: CYC CALL + parâmetros

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string raw = lines[i];
            string body = Body(raw, out bool hasColon);

            // Linhas de parâmetro do ciclo: sem ":" (no estilo com ":") e logo depois do CYC CALL
            if (openCycle is not null && body.Length > 0 && (colonStyle ? !hasColon : !StartsWithKeyword(body)))
            {
                ReadCycleParameters(body, lineNumber, cycleValues, state);
                cycleSlots.Add(state.Lines.Count);
                state.Lines.Add("");
                continue;
            }

            if (openCycle is not null)
            {
                CloseCycle(openCycle with { Values = [.. cycleValues] }, cycleSlots, state);
                openCycle = null;
            }

            if (body.Length == 0)
            {
                state.Lines.Add("");
                continue;
            }

            string upper = body.ToUpperInvariant();
            if (upper.StartsWith('%'))
            {
                state.Lines.Add(""); // cabeçalho "%0.103"
                continue;
            }

            if (TryCycleCall(upper, out int cycle, out string cycleName, out string cycleRest))
            {
                int slot = state.Lines.Count;
                state.Lines.Add(TranslateCycleCall(cycle, cycleName, cycleRest, lineNumber, state));
                if (CyclesWithParameters.Contains(cycle))
                {
                    openCycle = new McsCycle(lineNumber, cycle, cycleName, []);
                    cycleValues.Clear();
                    cycleSlots.Clear();
                    cycleSlots.Add(slot);
                }

                continue;
            }

            if (TryLabelSet(upper, out int labelNumber))
            {
                state.Lines.Add(TranslateLabelSet(labelNumber, lineNumber, state));
                continue;
            }

            if (TryLabelCall(upper, out int callNumber, out string callRest))
            {
                state.Lines.Add(TranslateLabelCall(callNumber, callRest, lineNumber, state));
                continue;
            }

            if (upper.StartsWith("POL", StringComparison.Ordinal) && (upper.Length == 3 || !char.IsLetter(upper[3])))
            {
                state.Lines.Add(TranslatePole(upper[3..], lineNumber, state));
                continue;
            }

            if (upper.StartsWith("POS", StringComparison.Ordinal) && (upper.Length == 3 || !char.IsLetter(upper[3])))
            {
                state.Lines.Add(TranslatePosition(upper[3..], lineNumber, state));
                continue;
            }

            if (upper.StartsWith("RND", StringComparison.Ordinal) || upper.StartsWith("CHF", StringComparison.Ordinal))
            {
                TranslateCorner(upper, lineNumber, state);
                state.Lines.Add("");
                continue;
            }

            if (upper[0] is 'G' or 'M' or 'T' or 'F' or 'S' or 'D' or 'X' or 'Z')
            {
                state.Lines.Add(TranslateIso(upper, lineNumber, state));
                continue;
            }

            state.Warn(lineNumber, $"Bloco MCS não reconhecido: \"{body.Trim()}\". Foi ignorado.");
            state.Lines.Add("");
        }

        if (openCycle is not null)
        {
            CloseCycle(openCycle with { Values = [.. cycleValues] }, cycleSlots, state);
        }

        for (int i = 0; i < state.Lines.Count; i++)
        {
            if (i > 0)
            {
                output.Append('\n');
            }

            output.Append(state.Lines[i]);
        }

        return new McsTranslation(output.ToString(), state.Diagnostics, state.Cycles, labelLines);
    }

    // ───────────────────────── Estado ─────────────────────────

    private sealed class State
    {
        public List<string> Lines { get; } = [];
        public List<ParseDiagnostic> Diagnostics { get; } = [];
        public List<McsCycle> Cycles { get; } = [];
        public HashSet<int> LabelsAfterEnd { get; } = [];

        public bool Incremental;            // G91
        public double? LastFeed;            // último F > 0 escrito (para voltar depois da rosca)
        public bool AfterArc;               // último POS foi arco: a próxima reta sem F é G01
        public bool? RapidMode;             // F0 (rápido) ou F > 0 (avanço) em vigor, lido na ordem do texto
        public bool ConstantSpeed;          // M58 ativo
        public double? X;                   // posição atual conhecida (diâmetro)
        public double? Z;
        public double? PoleX;               // POL (diâmetro)
        public double? PoleZ;
        public int LastMotionIndex = -1;    // linha da tradução com o último movimento (para RND/CHF)
        public bool G20Reported;
        public bool InLabelAfterEnd;        // dentro de LBS SET n (n > 0) depois do fim do programa
        public int CurrentLabel;
        public int LabelFirstMotion = -1;   // linhas da tradução com o 1º e o último movimento do LBS
        public int LabelLastMotion = -1;

        public void MarkMotion(int index)
        {
            LastMotionIndex = index;
            if (InLabelAfterEnd)
            {
                if (LabelFirstMotion < 0)
                {
                    LabelFirstMotion = index;
                }

                LabelLastMotion = index;
            }
        }

        public void Warn(int line, string message) =>
            Diagnostics.Add(new ParseDiagnostic(line, 0, 0, DiagnosticSeverity.Warning, message));

        public void Info(int line, string message) =>
            Diagnostics.Add(new ParseDiagnostic(line, 0, 0, DiagnosticSeverity.Info, message));
    }

    // ───────────────────────── Detecção de partes ─────────────────────────

    /// <summary>Texto da linha sem o ":" inicial e sem o número de bloco ":0009." do MCS.</summary>
    private static string Body(string raw, out bool hasColon)
    {
        string s = raw.Trim();
        hasColon = s.StartsWith(':');
        if (!hasColon)
        {
            return s;
        }

        s = s[1..].TrimStart();
        // ":0009.CYC CALL 24" (número de bloco com ponto)
        int k = 0;
        while (k < s.Length && char.IsDigit(s[k]))
        {
            k++;
        }

        if (k > 0 && k < s.Length && s[k] == '.' && k + 1 < s.Length && char.IsLetter(s[k + 1]))
        {
            s = s[(k + 1)..];
        }

        return s.Trim();
    }

    private static bool StartsWithKeyword(string body)
    {
        string u = body.ToUpperInvariant();
        return u.StartsWith("POS", StringComparison.Ordinal) || u.StartsWith("POL", StringComparison.Ordinal)
            || u.StartsWith("CYC", StringComparison.Ordinal) || u.StartsWith("LB", StringComparison.Ordinal)
            || u.StartsWith("RND", StringComparison.Ordinal) || u.StartsWith("CHF", StringComparison.Ordinal)
            || (u.Length > 1 && u[0] is 'G' or 'M' or 'T' or 'F' or 'S' && (char.IsDigit(u[1]) || u[1] is ' ' or '.'));
    }

    private static bool IsProgramEnd(string body)
    {
        string u = body.ToUpperInvariant();
        foreach (string word in u.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word is "M30" or "M02" or "M2")
            {
                return true;
            }
        }

        return u.Contains("M 30", StringComparison.Ordinal) || u.Contains("M 02", StringComparison.Ordinal);
    }

    private static string[] Words(string s) => s.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>"CYC CALL 24 DLONG", "CYC CL 2 M 59 S2500".</summary>
    private static bool TryCycleCall(string upper, out int cycle, out string name, out string rest)
    {
        cycle = 0;
        name = "";
        rest = "";
        string[] w = Words(upper);
        if (w.Length < 3 || w[0] != "CYC" || w[1] is not ("CALL" or "CL") || !int.TryParse(w[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out cycle))
        {
            return false;
        }

        rest = string.Join(' ', w[3..]);
        if (cycle != 2 && w.Length > 3 && w[3].Length > 0 && char.IsLetter(w[3][0]))
        {
            name = string.Join(' ', w[3..]);
        }

        return true;
    }

    /// <summary>"LBS SET 1", "LBS ST 1", "LBS SET 0".</summary>
    private static bool TryLabelSet(string body, out int label)
    {
        label = -1;
        string[] w = Words(body.ToUpperInvariant());
        return w.Length >= 3 && w[0] == "LBS" && w[1] is "SET" or "ST"
            && int.TryParse(w[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out label);
    }

    /// <summary>"LBR CALL 1 REP 2", "LBC CL 1", "LBC CALL 1".</summary>
    private static bool TryLabelCall(string upper, out int label, out string rest)
    {
        label = 0;
        rest = "";
        string[] w = Words(upper);
        if (w.Length < 3 || w[0] is not ("LBR" or "LBC") || w[1] is not ("CALL" or "CL") || !int.TryParse(w[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out label))
        {
            return false;
        }

        rest = string.Join(' ', w[3..]);
        return true;
    }

    // ───────────────────────── Leitura de palavras ─────────────────────────

    /// <summary>Uma palavra "letra(s) [A|I] valor": XA 19.000, X A 15.000, Z A - 13.000, F0, M 59, S2500.</summary>
    private readonly record struct Word(string Address, char Mode, double? Value, string Raw);

    /// <summary>Lê as palavras de um trecho. Endereços de eixo aceitam A (absoluto) e I (incremental).</summary>
    private static List<Word> ReadWords(string s, int lineNumber, State state)
    {
        var words = new List<Word>();
        int i = 0;
        int n = s.Length;
        while (i < n)
        {
            if (char.IsWhiteSpace(s[i]))
            {
                i++;
                continue;
            }

            int start = i;
            if (!char.IsLetter(s[i]))
            {
                // número solto ou símbolo: não esperado
                while (i < n && !char.IsWhiteSpace(s[i]))
                {
                    i++;
                }

                state.Warn(lineNumber, $"Trecho \"{s[start..i]}\" não reconhecido no bloco MCS; foi ignorado.");
                continue;
            }

            char address = s[i];
            i++;
            char mode = '\0';
            if (address is 'X' or 'Z')
            {
                int j = i;
                while (j < n && s[j] == ' ')
                {
                    j++;
                }

                // "XA", "X A", "ZI": A/I seguido de espaço, sinal ou número
                if (j < n && s[j] is 'A' or 'I' && (j + 1 >= n || !char.IsLetter(s[j + 1])))
                {
                    mode = s[j];
                    i = j + 1;
                }
            }

            double? value = ReadNumber(s, ref i);
            if (value is null)
            {
                // letra sem número: "FO" (letra O no lugar de zero), "ZA" sem valor
                int end = i;
                while (end < n && !char.IsWhiteSpace(s[end]))
                {
                    end++;
                }

                string raw = s[start..end];
                state.Warn(lineNumber, $"\"{raw}\" sem valor numérico no bloco MCS; foi ignorado.");
                i = end;
                continue;
            }

            words.Add(new Word(address.ToString(), mode, value, s[start..i]));
        }

        return words;
    }

    /// <summary>Número com sinal, aceitando espaços entre a letra, o sinal e os dígitos ("- 13.000", ".250").</summary>
    private static double? ReadNumber(string s, ref int i)
    {
        int n = s.Length;
        int j = i;
        while (j < n && s[j] == ' ')
        {
            j++;
        }

        int sign = 1;
        if (j < n && s[j] is '-' or '+')
        {
            sign = s[j] == '-' ? -1 : 1;
            j++;
            while (j < n && s[j] == ' ')
            {
                j++;
            }
        }

        int digits = j;
        while (j < n && (char.IsDigit(s[j]) || s[j] == '.'))
        {
            j++;
        }

        if (j == digits || !double.TryParse(s[digits..j], NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
        {
            return null;
        }

        i = j;
        return sign * v;
    }

    private static string Num(double v)
    {
        double r = Math.Round(v, 4);
        if (r == 0)
        {
            r = 0; // sem "-0"
        }

        return r.ToString("0.0###", CultureInfo.InvariantCulture);
    }

    // ───────────────────────── Ciclos ─────────────────────────

    private static string TranslateCycleCall(int cycle, string name, string rest, int lineNumber, State state)
    {
        switch (cycle)
        {
            case 0:
                return ""; // início do programa / reset dos parâmetros ativos
            case 2:
                return TranslateIso(rest, lineNumber, state, fromCycle2: true);
            case 22 or 23 or 24 or 33:
                return ""; // MCS-01 S3/S4: traduzido quando os parâmetros terminam (CloseCycle)
            default:
                string what = CycleNames.TryGetValue(cycle, out string? known) ? $" ({known})" : "";
                state.Warn(lineNumber, $"CYC CALL {cycle}{what} ainda não é simulado no MCS; o ciclo foi ignorado.");
                state.X = null; // o ciclo move a ferramenta: posição deixa de ser conhecida
                state.Z = null;
                return "";
        }
    }

    /// <summary>Linhas "X0 17.000 Z0 2.000", "N CANAIS 1.000 DIST 0.000", "R1/-B1 0 R2/-B2 0".</summary>
    private static void ReadCycleParameters(string body, int lineNumber, List<KeyValuePair<string, double>> values, State state)
    {
        string[] w = Words(body.ToUpperInvariant());
        var name = new StringBuilder();
        for (int k = 0; k < w.Length; k++)
        {
            string token = w[k];
            // Número (com sinal possivelmente separado): fecha o par
            string candidate = token;
            if (token is "-" or "+" && k + 1 < w.Length)
            {
                candidate = token + w[k + 1];
            }

            bool isNumber = double.TryParse(candidate, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                && (name.Length > 0);
            // "X0 17.000": X0 é nome (letra + dígito), 17.000 é o valor
            if (isNumber)
            {
                values.Add(new(name.ToString(), v));
                name.Clear();
                if (candidate.Length > token.Length)
                {
                    k++;
                }

                continue;
            }

            name.Append(token);
        }

        if (name.Length > 0)
        {
            state.Warn(lineNumber, $"Parâmetro de ciclo \"{name}\" sem valor.");
        }
    }

    /// <summary>N do 1º movimento do perfil LBS SET n (P do G71/G70).</summary>
    public static int ProfileStart(int label) => 80000 + label * 10 + 1;

    /// <summary>N do último movimento do perfil LBS SET n (Q do G71/G70).</summary>
    public static int ProfileEnd(int label) => 80000 + label * 10 + 2;

    /// <summary>Fim dos parâmetros de um ciclo: guarda e, para 23 e 24, escreve o ISO nas linhas do ciclo.</summary>
    private static void CloseCycle(McsCycle cycle, List<int> slots, State state)
    {
        state.Cycles.Add(cycle);
        switch (cycle.Number)
        {
            case 24:
                TranslateRoughing(cycle, slots, state);
                break;
            case 23:
                TranslateDeepDrilling(cycle, slots, state);
                break;
            case 33:
                TranslateThreading(cycle, slots, state);
                break;
            case 22:
                TranslateGroove(cycle, slots, state);
                break;
        }
    }

    /// <summary>
    /// Depois do ciclo, volta o modo de movimento (F0 rápido ou avanço) e o avanço que estavam antes, numa linha livre do
    /// ciclo: o ISO do ciclo termina em G00, e no MCS o POS seguinte sem F continua no modo de antes.
    /// </summary>
    private static void RestoreMode(List<int> slots, int used, State state)
    {
        if (used >= slots.Count || state.RapidMode is not { } rapid)
        {
            return;
        }

        state.Lines[slots[used]] = rapid ? "G00" : (state.LastFeed is { } f ? $"G01 F{Num(f)}" : "G01");
    }

    private static bool Require(McsCycle cycle, State state, params string[] names)
    {
        var missing = names.Where(n => cycle.Get(n) is null).ToList();
        if (missing.Count == 0)
        {
            return true;
        }

        state.Warn(cycle.LineNumber, $"CYC CALL {cycle.Number} sem {string.Join(", ", missing)}: o ciclo foi ignorado.");
        state.X = null;
        state.Z = null;
        return false;
    }

    /// <summary>
    /// CYC CALL 24 DLONG (apostila): X0 Z0 = ponto inicial (fora do bruto); X1 Z1 = menor Ø e menor Z da peça;
    /// INCR = profundidade por passe (raio); PERFIL = LBS SET do perfil acabado; SOBREMX/SOBREMZ = sobremetal;
    /// TIPO 0 desbaste, 1 desbaste e acabamento, 2 só acabamento; FERR 0 ferramenta no lado +X.
    /// Vira G00 até X0 Z0 + G71 U(INCR) + G71 P Q U(SOBREMX) W(SOBREMZ) e/ou G70 P Q, nas linhas do próprio ciclo.
    /// </summary>
    private static void TranslateRoughing(McsCycle cycle, List<int> slots, State state)
    {
        if (!Require(cycle, state, "X0", "Z0", "INCR", "PERFIL", "TIPO"))
        {
            return;
        }

        double x0 = cycle.Get("X0")!.Value, z0 = cycle.Get("Z0")!.Value;
        double depth = cycle.Get("INCR")!.Value;
        int profile = (int)cycle.Get("PERFIL")!.Value;
        int type = (int)cycle.Get("TIPO")!.Value;
        double allowX = cycle.Get("SOBREMX") ?? 0, allowZ = cycle.Get("SOBREMZ") ?? 0;

        if (type is < 0 or > 2)
        {
            state.Warn(cycle.LineNumber, $"CYC CALL 24: TIPO {type} não existe (0, 1 ou 2); o ciclo foi ignorado.");
            return;
        }

        if (!state.LabelsAfterEnd.Contains(profile))
        {
            state.Warn(cycle.LineNumber, $"CYC CALL 24: o PERFIL {profile} (LBS SET {profile}) não foi achado depois do fim do programa; o ciclo foi ignorado.");
            return;
        }

        if (depth <= 0 && type != 2)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 24: INCR deve ser maior que zero; o ciclo foi ignorado.");
            return;
        }

        int needed = type == 1 ? 4 : type == 0 ? 3 : 2;
        if (slots.Count < needed)
        {
            state.Warn(cycle.LineNumber, $"CYC CALL 24: o ciclo precisa de pelo menos {needed} linhas (CYC CALL e parâmetros) para ser desenhado; foi ignorado.");
            return;
        }

        if (cycle.Get("FERR") is { } side && side != 0)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 24: FERR 1 (ferramenta no lado −X) ainda não é simulado; desenhado como FERR 0.");
        }

        // Interno (X0 abaixo do menor Ø da peça): o sobremetal em X fica para dentro
        bool inside = cycle.Get("X1") is { } x1 && x0 < x1;
        double u = inside ? -Math.Abs(allowX) : Math.Abs(allowX);
        string pq = $"P{ProfileStart(profile)} Q{ProfileEnd(profile)}";

        state.Lines[slots[0]] = $"G00 X{Num(x0)} Z{Num(z0)}";
        int next = 1;
        if (type != 2)
        {
            state.Lines[slots[next++]] = $"G71 U{Num(depth)}";
            state.Lines[slots[next++]] = $"G71 {pq} U{Num(u)} W{Num(allowZ)}";
        }

        if (type != 0)
        {
            state.Lines[slots[next++]] = $"G70 {pq}";
        }

        RestoreMode(slots, next, state);

        state.Info(cycle.LineNumber, $"CYC CALL 24: desbaste pelo LBS SET {profile} desde X{Num(x0)} Z{Num(z0)}; SOBREMX lido em diâmetro (a confirmar).");
        state.X = x0;
        state.Z = z0;
        state.AfterArc = false;
    }

    /// <summary>
    /// CYC CALL 23 FURAÇÃO PROFUNDA (apostila): Z1 = aproximação; Z2 = início do furo; PROF = profundidade;
    /// INCR = bicada (quebra-cavaco); DIAM, V.CORTE, TEMPO não mudam o desenho.
    /// Vira G00 até Z1 + G74 Z(Z2 − PROF) Q(INCR): bicadas desde Z1, na posição X atual.
    /// </summary>
    private static void TranslateDeepDrilling(McsCycle cycle, List<int> slots, State state)
    {
        if (!Require(cycle, state, "Z1", "Z2", "PROF", "INCR"))
        {
            return;
        }

        double z1 = cycle.Get("Z1")!.Value, z2 = cycle.Get("Z2")!.Value;
        double depth = Math.Abs(cycle.Get("PROF")!.Value), peck = Math.Abs(cycle.Get("INCR")!.Value);
        double bottom = z2 - depth;
        if (slots.Count < 2)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 23: o ciclo precisa de pelo menos 2 linhas (CYC CALL e parâmetros) para ser desenhado; foi ignorado.");
            return;
        }

        if (state.X is { } x && Math.Abs(x) > 1e-6)
        {
            state.Warn(cycle.LineNumber, $"CYC CALL 23 fora do centro (X{Num(x)}): o furo foi desenhado nesse X.");
        }

        state.Lines[slots[0]] = $"G00 Z{Num(z1)}";
        state.Lines[slots[1]] = peck > 0 ? $"G74 Z{Num(bottom)} Q{Num(peck)}" : $"G01 Z{Num(bottom)}";
        if (peck <= 0 && slots.Count > 2)
        {
            state.Lines[slots[2]] = $"G00 Z{Num(z1)}"; // sem bicada: volta ao ponto de aproximação
        }

        RestoreMode(slots, peck > 0 ? 2 : 3, state);

        state.Info(cycle.LineNumber, $"CYC CALL 23: furo de Z{Num(z2)} até Z{Num(bottom)} (Z2 − PROF, como na apostila), bicadas de {Num(peck)} desde Z{Num(z1)}.");
        if (cycle.Get("TEMPO") is > 0)
        {
            state.Info(cycle.LineNumber, "CYC CALL 23: o tempo de espera no fundo não muda o desenho.");
        }

        state.Z = z1;
    }

    /// <summary>
    /// CYC CALL 33 ROSCA (apostila): X1 Z1 início, X2 Z2 fim (X1 ≠ X2 = cônica), AFAST = distância de aceleração,
    /// PASSO, PROF (+ externa, − interna), ACABAMEN = sobremetal do último passe, TIPO 0 entrada a 90° / 1 pelo flanco,
    /// ANG FER = meio ângulo, N PASSA = passes de corte, N VAZIO = passes sem aprofundar, ANG SAI = saída, FERR.
    /// Vira G00 até o início (afastado AFAST antes de Z1) + G76 em dois blocos, nas linhas do próprio ciclo.
    /// </summary>
    private static void TranslateThreading(McsCycle cycle, List<int> slots, State state)
    {
        if (!Require(cycle, state, "X1", "Z1", "X2", "Z2", "PASSO", "PROF", "NPASSA"))
        {
            return;
        }

        double x1 = cycle.Get("X1")!.Value, z1 = cycle.Get("Z1")!.Value;
        double x2 = cycle.Get("X2")!.Value, z2 = cycle.Get("Z2")!.Value;
        double pitch = Math.Abs(cycle.Get("PASSO")!.Value), height = cycle.Get("PROF")!.Value;
        int passes = (int)Math.Round(cycle.Get("NPASSA")!.Value);
        double approach = Math.Abs(cycle.Get("AFAST") ?? 0);
        double allowance = Math.Abs(cycle.Get("ACABAMEN") ?? 0);
        int spring = Math.Max(0, (int)Math.Round(cycle.Get("NVAZIO") ?? 0));

        if (pitch <= 0 || height == 0 || passes < 1 || Math.Abs(z1 - z2) < 1e-9 || allowance >= Math.Abs(height))
        {
            state.Warn(cycle.LineNumber, "CYC CALL 33: PASSO, PROF, N PASSA ou Z1/Z2 inválidos; a rosca foi ignorada.");
            return;
        }

        if (slots.Count < 3)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 33: o ciclo precisa de pelo menos 3 linhas (CYC CALL e parâmetros) para ser desenhado; foi ignorado.");
            return;
        }

        if (cycle.Get("FERR") is { } side && side != 0)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 33: FERR 1 (ferramenta no lado −X) ainda não é simulado; desenhado como FERR 0.");
        }

        bool external = height > 0;
        double k = Math.Abs(height);
        // Início: no X atual se estiver do lado de fora da rosca; senão afastado de 1 mm (raio) além do filete
        double startX = state.X is { } cx && (external ? cx > x1 + 1e-6 : cx < x1 - 1e-6) ? cx : (external ? x1 + 2 : x1 - 2);
        if (state.X is null || Math.Abs(startX - state.X.Value) > 1e-6)
        {
            state.Info(cycle.LineNumber, $"CYC CALL 33: a rosca começa em X{Num(startX)} (fora do filete), Z{Num(z1 + Math.Sign(z1 - z2) * approach)} (Z1 + AFAST).");
        }

        double startZ = z1 + Math.Sign(z1 - z2) * approach;
        double root = x2 - 2 * height;                      // diâmetro da raiz no fim (PROF negativo = interna)
        // Δd do G76 (Δd·√n por passe) para dar exatamente N PASSA passes até PROF − ACABAMEN; arredondado para cima
        double firstDepth = Math.Ceiling((k - allowance) / Math.Sqrt(passes) * 1e8) / 1e8;
        int finish = 1 + spring;                             // passe de acabamento + passes sem aprofundar

        state.Lines[slots[0]] = $"G00 X{Num(startX)} Z{Num(startZ)}";
        state.Lines[slots[1]] = $"G76 P{(finish * 10000).ToString(CultureInfo.InvariantCulture)} R{Num(allowance)}";
        string taper = Math.Abs(x1 - x2) > 1e-9 ? $" R{Num(x1 - x2)}" : "";
        state.Lines[slots[2]] = $"G76 X{Num(root)} Z{Num(z2)}{taper} P{Num(k)} Q{firstDepth.ToString("0.0#######", CultureInfo.InvariantCulture)} F{Num(pitch)}";
        RestoreMode(slots, 3, state); // e o PASSO não fica como avanço dos próximos POS

        if (cycle.Get("ANGSAI") is { } exit && exit != 0)
        {
            state.Info(cycle.LineNumber, "CYC CALL 33: a saída inclinada (ANG SAI) não é desenhada; a saída é a 90°.");
        }

        state.X = startX;
        state.Z = startZ;
        state.AfterArc = false;
    }

    /// <summary>
    /// CYC CALL 22 CANAL (apostila): X1 = Ø externo do canal, Z1 = centro da base, A = altura (raio), RECUO = profundidade
    /// para alívio (bicada), B = largura da base, A1/A2 = ângulos das faces, RI = raios internos, R1/-B1 e R2/-B2 = raio ou
    /// chanfro nas bordas, W = largura do bedame, FERR, N CANAIS e DIST. Só o canal reto (sem ângulo, raio ou chanfro)
    /// é desenhado: G00 até X1 + G75 com bicadas, pelo centro do bedame.
    /// </summary>
    private static void TranslateGroove(McsCycle cycle, List<int> slots, State state)
    {
        if (!Require(cycle, state, "X1", "Z1", "A", "B", "W"))
        {
            return;
        }

        double x1 = cycle.Get("X1")!.Value, z1 = cycle.Get("Z1")!.Value;
        double depth = Math.Abs(cycle.Get("A")!.Value), baseWidth = Math.Abs(cycle.Get("B")!.Value), tool = Math.Abs(cycle.Get("W")!.Value);
        double peck = Math.Abs(cycle.Get("RECUO") ?? 0);
        int count = Math.Max(1, (int)Math.Round(cycle.Get("NCANAIS") ?? 1));
        double pitch = Math.Abs(cycle.Get("DIST") ?? 0);

        string[] shaped = ["A1", "A2", "RI", "R1/-B1", "R2/-B2"];
        if (shaped.Any(n => cycle.Get(n) is { } v && Math.Abs(v) > 1e-9))
        {
            state.Warn(cycle.LineNumber, "CYC CALL 22: canal com ângulo, raio ou chanfro ainda não é simulado; o canal foi ignorado.");
            state.X = null;
            state.Z = null;
            return;
        }

        if (depth <= 0 || tool <= 0 || (count > 1 && pitch <= 0))
        {
            state.Warn(cycle.LineNumber, "CYC CALL 22: A, W ou DIST inválidos; o canal foi ignorado.");
            return;
        }

        if (slots.Count < 2)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 22: o ciclo precisa de pelo menos 2 linhas (CYC CALL e parâmetros) para ser desenhado; foi ignorado.");
            return;
        }

        if (cycle.Get("FERR") is { } side && side != 0)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 22: FERR 1 (ferramenta no lado −X) ainda não é simulado; desenhado como FERR 0.");
        }

        double root = x1 - 2 * depth;
        // Mergulhos pelo centro do bedame, cobrindo a base; base menor que o bedame = um mergulho no centro
        double half = Math.Max(0, (baseWidth - tool) / 2);
        double first = z1 + half, last = z1 - half - (count - 1) * pitch;
        string peckWord = peck > 0 && peck < depth ? $" P{Num(peck)}" : "";
        string shift = Math.Abs(first - last) > 1e-9 ? $" Q{Num(count > 1 && half == 0 ? pitch : tool)}" : "";

        if (count > 1 && half > 0)
        {
            state.Warn(cycle.LineNumber, "CYC CALL 22: vários canais mais largos que o bedame ainda não são simulados; o canal foi ignorado.");
            return;
        }

        state.Lines[slots[0]] = $"G00 X{Num(x1)} Z{Num(first)}";
        state.Lines[slots[1]] = $"G75 X{Num(root)} Z{Num(last)}{peckWord}{shift}";
        RestoreMode(slots, 2, state);
        if (baseWidth < tool - 1e-9)
        {
            state.Info(cycle.LineNumber, $"CYC CALL 22: base B {Num(baseWidth)} menor que o bedame W {Num(tool)}: um mergulho no centro (Z{Num(z1)}).");
        }

        if (count > 1)
        {
            state.Info(cycle.LineNumber, $"CYC CALL 22: {count} canais a cada {Num(pitch)} mm, a partir de Z{Num(z1)} no sentido −Z.");
        }

        state.X = x1;
        state.Z = first;
        state.AfterArc = false;
    }

    // ───────────────────────── Sub-rotinas ─────────────────────────

    private static string TranslateLabelSet(int label, int lineNumber, State state)
    {
        if (label == 0)
        {
            state.X = null;
            state.Z = null;
            bool closes = state.InLabelAfterEnd;
            state.InLabelAfterEnd = false;
            if (closes && state.LabelLastMotion > state.LabelFirstMotion && state.LabelFirstMotion >= 0)
            {
                // Perfil do ciclo 24: N do primeiro e do último movimento (P e Q do G71/G70)
                state.Lines[state.LabelFirstMotion] = $"N{ProfileStart(state.CurrentLabel)} " + state.Lines[state.LabelFirstMotion];
                state.Lines[state.LabelLastMotion] = $"N{ProfileEnd(state.CurrentLabel)} " + state.Lines[state.LabelLastMotion];
            }

            return closes ? "M99" : "";
        }

        state.X = null;
        state.Z = null;
        if (state.LabelsAfterEnd.Contains(label))
        {
            state.InLabelAfterEnd = true;
            state.CurrentLabel = label;
            state.LabelFirstMotion = -1;
            state.LabelLastMotion = -1;
            return "O" + (LabelProgramBase + label).ToString(CultureInfo.InvariantCulture);
        }

        state.Warn(lineNumber, $"LBS SET {label} no meio do programa: o trecho foi desenhado uma vez, no lugar em que está escrito.");
        return "";
    }

    private static string TranslateLabelCall(int label, string rest, int lineNumber, State state)
    {
        if (!state.LabelsAfterEnd.Contains(label))
        {
            state.Warn(lineNumber, $"Chamada da sub-rotina {label}: o LBS SET {label} não foi achado depois do fim do programa. A chamada foi ignorada.");
            return "";
        }

        if (rest.Contains("REP", StringComparison.Ordinal))
        {
            state.Warn(lineNumber, "REP (repetição da sub-rotina) ainda não é simulado no MCS: a sub-rotina foi desenhada uma vez.");
        }

        state.X = null;
        state.Z = null;
        return "M98 P" + (LabelProgramBase + label).ToString(CultureInfo.InvariantCulture);
    }

    // ───────────────────────── Movimentos ─────────────────────────

    private static string TranslatePole(string rest, int lineNumber, State state)
    {
        foreach (Word w in ReadWords(rest, lineNumber, state))
        {
            bool incremental = w.Mode == 'I' || (w.Mode == '\0' && state.Incremental);
            switch (w.Address)
            {
                case "X":
                    state.PoleX = incremental ? (state.X is { } x ? x + w.Value!.Value : null) : w.Value;
                    break;
                case "Z":
                    state.PoleZ = incremental ? (state.Z is { } z ? z + w.Value!.Value : null) : w.Value;
                    break;
                default:
                    state.Warn(lineNumber, $"\"{w.Raw}\" não é esperado no POL; foi ignorado.");
                    break;
            }
        }

        if (state.PoleX is null || state.PoleZ is null)
        {
            state.Warn(lineNumber, "POL sem X e Z conhecidos: o centro do arco não está definido.");
        }

        return "";
    }

    /// <summary>POS, POS L, POS C H / POS CH (horário), POS C AH / POS CAH (anti-horário).</summary>
    private static string TranslatePosition(string rest, int lineNumber, State state)
    {
        string s = rest.TrimStart();
        int arc = 0; // 0 reta, 2 horário (G02), 3 anti-horário (G03)

        // Tipo do movimento
        string[] w = Words(s);
        int consumed = 0;
        if (w.Length > 0)
        {
            switch (w[0])
            {
                case "L":
                    consumed = 1;
                    break;
                case "CH":
                    arc = 2;
                    consumed = 1;
                    break;
                case "CAH":
                    arc = 3;
                    consumed = 1;
                    break;
                case "C" when w.Length > 1 && w[1] == "H":
                    arc = 2;
                    consumed = 2;
                    break;
                case "C" when w.Length > 1 && w[1] == "AH":
                    arc = 3;
                    consumed = 2;
                    break;
                case "C":
                    state.Warn(lineNumber, "POS C sem sentido (H horário ou AH anti-horário): o arco foi ignorado.");
                    return "";
            }
        }

        for (int k = 0; k < consumed; k++)
        {
            int at = s.IndexOf(w[k], StringComparison.Ordinal);
            s = s[(at + w[k].Length)..];
        }

        double? x = null, z = null;
        var extra = new List<string>();
        bool? rapid = null;
        double? feed = null;

        foreach (Word word in ReadWords(s, lineNumber, state))
        {
            double v = word.Value!.Value;
            bool incremental = word.Mode == 'I' || (word.Mode == '\0' && state.Incremental);
            switch (word.Address)
            {
                case "X":
                    x = incremental ? (state.X is { } cx ? cx + v : null) : v;
                    if (incremental && state.X is null)
                    {
                        extra.Add("U" + Num(v));
                    }

                    break;
                case "Z":
                    z = incremental ? (state.Z is { } cz ? cz + v : null) : v;
                    if (incremental && state.Z is null)
                    {
                        extra.Add("W" + Num(v));
                    }

                    break;
                case "F":
                    if (v == 0)
                    {
                        rapid = true;
                    }
                    else
                    {
                        rapid = false;
                        feed = v;
                    }

                    break;
                case "M":
                    extra.Add(MWords((int)v, lineNumber, state));
                    break;
                case "S":
                    extra.Add("S" + Num(v));
                    break;
                default:
                    state.Warn(lineNumber, $"\"{word.Raw}\" não é esperado no POS; foi ignorado.");
                    break;
            }
        }

        // F0 = rápido, F > 0 = avanço. Sem F, o modo segue o do comando (o mesmo bloco pode rodar
        // chamado de outro ponto do programa), só que reta depois de arco volta a ser G01.
        var line = new StringBuilder();
        if (arc != 0)
        {
            line.Append(arc == 2 ? "G02" : "G03");
        }
        else if (rapid is { } isRapid)
        {
            line.Append(isRapid ? "G00" : "G01");
        }
        else if (state.AfterArc)
        {
            line.Append("G01");
        }

        state.AfterArc = arc != 0;
        if (rapid is { } mode)
        {
            state.RapidMode = mode;
        }

        if (x is { } nx)
        {
            line.Append(" X").Append(Num(nx));
        }

        if (z is { } nz)
        {
            line.Append(" Z").Append(Num(nz));
        }

        if (arc != 0)
        {
            if (state.PoleX is not { } px || state.PoleZ is not { } pz)
            {
                state.Warn(lineNumber, "Arco sem POL antes: o centro não é conhecido e o arco foi ignorado.");
                return "";
            }

            if (state.X is { } sx && state.Z is { } sz)
            {
                // Torno Fanuc: I em raio, K em Z, incrementais do início do arco até o centro
                line.Append(" I").Append(Num((px - sx) / 2)).Append(" K").Append(Num(pz - sz));
            }
            else
            {
                double ex = x ?? 0, ez = z ?? 0;
                double radius = Math.Sqrt(Math.Pow((px - ex) / 2, 2) + Math.Pow(pz - ez, 2));
                line.Append(" R").Append(Num(radius));
                state.Info(lineNumber, "Arco com início desconhecido: desenhado pelo raio até o POL (arco menor).");
            }
        }

        if (feed is { } newFeed)
        {
            line.Append(" F").Append(Num(newFeed));
            state.LastFeed = newFeed;
        }

        foreach (string e in extra)
        {
            if (e.Length > 0)
            {
                line.Append(' ').Append(e);
            }
        }

        if (x is not null)
        {
            state.X = x;
        }
        else if (extra.Exists(e => e.StartsWith('U')))
        {
            state.X = null;
        }

        if (z is not null)
        {
            state.Z = z;
        }
        else if (extra.Exists(e => e.StartsWith('W')))
        {
            state.Z = null;
        }

        state.MarkMotion(state.Lines.Count);
        return line.ToString();
    }

    /// <summary>RND R 2.000 / RND 2.500 / CHF 2.000: canto entre o movimento anterior e o próximo.</summary>
    private static void TranslateCorner(string upper, int lineNumber, State state)
    {
        bool round = upper.StartsWith("RND", StringComparison.Ordinal);
        string rest = upper[3..].Trim();
        if (rest.StartsWith('R') && round)
        {
            rest = rest[1..];
        }

        int i = 0;
        double? size = ReadNumber(rest, ref i);
        if (size is not { } value || value <= 0)
        {
            state.Warn(lineNumber, $"{(round ? "RND" : "CHF")} sem medida: o canto foi ignorado.");
            return;
        }

        if (state.LastMotionIndex < 0 || state.Lines[state.LastMotionIndex].Length == 0)
        {
            state.Warn(lineNumber, $"{(round ? "RND" : "CHF")} sem movimento antes: o canto foi ignorado.");
            return;
        }

        state.Lines[state.LastMotionIndex] += (round ? " ,R" : " ,C") + Num(value);
        state.Info(lineNumber, $"{(round ? "Raio" : "Chanfro")} {Num(value)} aplicado no canto entre o movimento anterior e o próximo.");
    }

    // ───────────────────────── ISO e funções auxiliares ─────────────────────────

    /// <summary>Bloco ISO dentro do MCS (":G54", ":G20 G71 G90 G95", ":T1 D1", ":F0.2") ou o resto de um CYC CALL 2.</summary>
    private static string TranslateIso(string upper, int lineNumber, State state, bool fromCycle2 = false)
    {
        var parts = new List<string>();
        int? tool = null;
        int? offset = null;
        double? spindle = null;
        bool motion = false;
        double? x = null, z = null;
        int? motionCode = null;
        var deferredM = new List<int>();
        double? feedWord = null;

        foreach (Word w in ReadWords(upper, lineNumber, state))
        {
            double v = w.Value!.Value;
            switch (w.Address)
            {
                case "G":
                    int g = (int)v;
                    switch (g)
                    {
                        case 0 or 1 or 2 or 3:
                            motionCode = g;
                            state.AfterArc = g is 2 or 3;
                            state.RapidMode = g == 0;
                            parts.Add("G" + g.ToString("00", CultureInfo.InvariantCulture));
                            break;
                        case 90:
                            state.Incremental = false; // absoluto (no Fanuc de torno, G90 seria ciclo)
                            break;
                        case 91:
                            state.Incremental = true;
                            break;
                        case 71:
                            parts.Add("G21"); // milímetro (G71 do MCS, como no Siemens)
                            break;
                        case 70:
                            parts.Add("G20"); // polegada
                            break;
                        case 20:
                            if (!state.G20Reported)
                            {
                                state.G20Reported = true;
                                state.Info(lineNumber, "G20 do MCS: X é lido em diâmetro, como no torno.");
                            }

                            break;
                        case 94:
                            parts.Add("G98"); // avanço por minuto (Fanuc de torno)
                            break;
                        case 95:
                            parts.Add("G99"); // avanço por rotação
                            break;
                        default:
                            parts.Add("G" + g.ToString("00", CultureInfo.InvariantCulture));
                            break;
                    }

                    break;
                case "M":
                    deferredM.Add((int)v);
                    break;
                case "T":
                    tool = (int)v;
                    break;
                case "D":
                    offset = (int)v;
                    break;
                case "S":
                    spindle = v;
                    break;
                case "F":
                    feedWord = v;
                    break;
                case "X":
                    x = state.Incremental || w.Mode == 'I' ? (state.X is { } cx ? cx + v : null) : v;
                    parts.Add((state.Incremental || w.Mode == 'I' ? "U" : "X") + Num(v));
                    motion = true;
                    break;
                case "Z":
                    z = state.Incremental || w.Mode == 'I' ? (state.Z is { } cz ? cz + v : null) : v;
                    parts.Add((state.Incremental || w.Mode == 'I' ? "W" : "Z") + Num(v));
                    motion = true;
                    break;
                case "I" or "K" or "R":
                    parts.Add(w.Address + Num(v));
                    break;
                default:
                    state.Warn(lineNumber, $"\"{w.Raw}\" não é suportado no MCS e foi ignorado.");
                    break;
            }
        }

        // ":F0.2" sozinho: os próximos POS vão em avanço (G01); ":F0": em rápido (G00)
        if (feedWord is { } fv)
        {
            if (motionCode is null && !fromCycle2)
            {
                parts.Insert(0, fv == 0 ? "G00" : "G01");
                state.AfterArc = false;
                state.RapidMode = fv == 0;
            }

            if (fv > 0)
            {
                parts.Add("F" + Num(fv));
                state.LastFeed = fv;
            }
        }

        // Velocidade: M58 = Vcc (G96), M59 = rpm direta (G97) ou limite se vier com Vcc ativa (G50)
        bool m58 = deferredM.Contains(58);
        bool m59 = deferredM.Contains(59);
        if (m58)
        {
            state.ConstantSpeed = true;
            parts.Add("G96");
        }
        else if (m59)
        {
            if (state.ConstantSpeed && spindle is not null)
            {
                parts.Add("G50"); // limite de rotação com Vcc ativa
            }
            else
            {
                state.ConstantSpeed = false;
                parts.Add("G97");
            }
        }

        if (spindle is { } sp)
        {
            parts.Add("S" + Num(sp));
        }

        if (tool is { } t)
        {
            // T1 D1 → T0101 (ferramenta e corretor do Fanuc de torno)
            int d = offset ?? t;
            parts.Add("T" + (t * 100 + d).ToString("0000", CultureInfo.InvariantCulture));
            state.X = null;
            state.Z = null;
        }

        foreach (int m in deferredM)
        {
            if (m is 58 or 59)
            {
                continue;
            }

            string translated = MWords(m, lineNumber, state);
            if (translated.Length > 0)
            {
                parts.Add(translated);
            }
        }

        if (motion)
        {
            if (x is not null || parts.Exists(p => p.StartsWith('X')))
            {
                state.X = x;
            }

            if (z is not null || parts.Exists(p => p.StartsWith('Z')))
            {
                state.Z = z;
            }

            state.MarkMotion(state.Lines.Count);
        }

        return string.Join(' ', parts);
    }

    /// <summary>Códigos M do MCS no equivalente ISO (apostila). Vazio = só máquina, sem efeito no desenho.</summary>
    private static string MWords(int m, int lineNumber, State state)
    {
        switch (m)
        {
            case 13: return "M03 M08";
            case 14: return "M04 M08";
            case 15: return "M05 M09";
            case 90: return "G40";
            case 91: return "G42"; // compensação de raio à direita
            case 92: return "G41"; // compensação de raio à esquerda
            case 58:
                state.ConstantSpeed = true;
                return "G96";
            case 59:
                state.ConstantSpeed = false;
                return "G97";
        }

        if (MachineOnlyM.Contains(m))
        {
            return "";
        }

        return "M" + m.ToString("00", CultureInfo.InvariantCulture);
    }
}
