using System.Globalization;
using System.Text;

namespace CncStudio.Core.Editing;

/// <summary>
/// Ciclo lido do programa para o assistente: os campos, o perfil e as linhas (base 0) que o assistente
/// pode trocar ao "Atualizar no programa".
/// </summary>
public sealed record CycleRead(
    string Code,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<(double X, double Z)> Profile,
    int FirstLine,
    int LastLine,
    bool ProfileInRange,
    string Note)
{
    /// <summary>Ao atualizar, reescrever o perfil (ele está logo depois do ciclo e só tem retas).</summary>
    public bool WriteProfile => ProfileInRange;

    /// <summary>DESK-CICLOS-01: 1ª linha (base 0) só do ciclo, sem cabeçalho nem aproximação.</summary>
    public int CycleFirstLine { get; init; } = FirstLine;

    /// <summary>DESK-CICLOS-01: última linha (base 0) só do ciclo, sem perfil nem recuo.</summary>
    public int CycleLastLine { get; init; } = LastLine;
}

/// <summary>
/// CODE-CICLOS-01 S4: lê o ciclo do torno Fanuc onde está o cursor (o par de blocos, a aproximação G00 de antes,
/// o cabeçalho T/G50/G96-G97 e o recuo G00/M9 de depois) para o formulário da ajuda de programação.
/// </summary>
public static class LatheCycleReader
{
    private static readonly string[] Codes = ["G70", "G71", "G72", "G73", "G74", "G75", "G76", "G90", "G92", "G94"];

    /// <summary>Linha separada em palavras (letra + valor), sem comentário.</summary>
    private sealed class Block
    {
        public List<(char Letter, string Value)> Words { get; } = [];

        public string Comment { get; set; } = "";

        public bool Empty => Words.Count == 0 && Comment.Length == 0;

        public string? Get(char letter) => Words.FirstOrDefault(w => w.Letter == letter && w.Value.Length > 0).Value;

        public bool Has(char letter) => Words.Any(w => w.Letter == letter);

        public IEnumerable<int> GCodes => Words.Where(w => w.Letter == 'G').Select(w => ToInt(w.Value)).OfType<int>();

        public IEnumerable<int> MCodes => Words.Where(w => w.Letter == 'M').Select(w => ToInt(w.Value)).OfType<int>();

        /// <summary>Palavras sem o N do bloco.</summary>
        public IEnumerable<(char Letter, string Value)> Body => Words.Where(w => w.Letter != 'N');

        public int? N => ToInt(Get('N'));

        public string? Cycle()
        {
            foreach (int g in GCodes)
            {
                string code = "G" + g.ToString("00", CultureInfo.InvariantCulture);
                if (Codes.Contains(code))
                {
                    return code;
                }
            }

            return null;
        }
    }

    private static int? ToInt(string? v) =>
        v is not null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && Math.Abs(d - Math.Round(d)) < 1e-9
            ? (int)Math.Round(d)
            : null;

    private static double? ToNum(string? v) =>
        v is not null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && double.IsFinite(d) ? d : null;

    /// <summary>Número do programa para o campo: sem o ponto final do Fanuc ("26." vira "26").</summary>
    private static string Field(string? v) =>
        v is null ? "" : v.EndsWith('.') ? v[..^1] : v.StartsWith('.') ? "0" + v : v.StartsWith("-.", StringComparison.Ordinal) ? "-0" + v[1..] : v;

    private static Block Split(string line)
    {
        var block = new Block();
        var comment = new StringBuilder();
        string text = line.ToUpperInvariant();
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '(')
            {
                int close = text.IndexOf(')', i + 1);
                string inner = close < 0 ? line[(i + 1)..] : line[(i + 1)..close];
                comment.Append(comment.Length > 0 ? " " : "").Append(inner.Trim());
                i = close < 0 ? text.Length : close + 1;
                continue;
            }

            if (c is ';' or '%')
            {
                break;
            }

            if (c is >= 'A' and <= 'Z')
            {
                int j = i + 1;
                while (j < text.Length && (char.IsDigit(text[j]) || text[j] is '.' or '-' or '+' or ' ') && !(text[j] == ' ' && j + 1 < text.Length && text[j + 1] is >= 'A' and <= 'Z'))
                {
                    j++;
                }

                block.Words.Add((c, text[(i + 1)..j].Replace(" ", "", StringComparison.Ordinal)));
                i = j;
                continue;
            }

            i++;
        }

        block.Comment = comment.ToString();
        return block;
    }

    /// <summary>Próximo N livre: depois do maior N do programa, arredondado para a dezena seguinte.</summary>
    public static int NextFreeN(IReadOnlyList<string> lines)
    {
        int max = 0;
        foreach (string line in lines)
        {
            if (Split(line).N is { } n && n > max)
            {
                max = n;
            }
        }

        return (max / 10 + 1) * 10;
    }

    /// <summary>
    /// Lê o ciclo da linha do cursor (base 0). O cursor pode estar em qualquer um dos dois blocos do ciclo.
    /// Devolve null quando a linha não tem ciclo do torno.
    /// </summary>
    public static CycleRead? Read(IReadOnlyList<string> lines, int caretLine)
    {
        if (caretLine < 0 || caretLine >= lines.Count)
        {
            return null;
        }

        Block[] blocks = lines.Select(Split).ToArray();
        string? code = blocks[caretLine].Cycle();
        if (code is null)
        {
            return null;
        }

        // Par de blocos: o 1º só tem os parâmetros, o 2º tem P/Q (G71-G73) ou X/Z (G74-G76)
        int first = caretLine;
        int second = caretLine;
        bool twoBlocks = code is "G71" or "G72" or "G73" or "G74" or "G75" or "G76";
        if (twoBlocks)
        {
            if (IsSecond(code, blocks[caretLine]))
            {
                int prev = caretLine - 1;
                first = prev >= 0 && blocks[prev].Cycle() == code && !IsSecond(code, blocks[prev]) ? prev : caretLine;
            }
            else
            {
                int next = caretLine + 1;
                if (next < blocks.Length && blocks[next].Cycle() == code && IsSecond(code, blocks[next]))
                {
                    second = next;
                }
                else
                {
                    return null;
                }
            }
        }

        var values = new Dictionary<string, string>();
        Block b1 = blocks[first];
        Block b2 = blocks[second];
        int last = second;
        switch (code)
        {
            case "G71" or "G72":
                values["depth"] = Field(code == "G71" ? b1.Get('U') : b1.Get('W'));
                values["retract"] = Field(b1.Get('R'));
                ReadProfilePair(b2, values);
                break;
            case "G73":
                values["reliefX"] = Field(b1.Get('U'));
                values["reliefZ"] = Field(b1.Get('W'));
                values["passes"] = Field(b1.Get('R'));
                ReadProfilePair(b2, values);
                break;
            case "G70":
                values["ns"] = Field(b2.Get('P'));
                values["nf"] = Field(b2.Get('Q'));
                break;
            case "G90" or "G92" or "G94":
                values["x"] = Field(b2.Get('X'));
                values["z"] = Field(b2.Get('Z'));
                values["taper"] = Field(b2.Get('R'));
                values[code == "G92" ? "pitch" : "feed"] = Field(b2.Get('F'));
                var more = new List<string>();
                char axis = code == "G94" ? 'Z' : 'X';
                while (last + 1 < blocks.Length && blocks[last + 1].Body.Any() && blocks[last + 1].Body.All(w => w.Letter == axis))
                {
                    last++;
                    more.Add(Field(blocks[last].Get(axis)));
                }

                values["more"] = string.Join(' ', more);
                break;
            case "G76":
                string p = (b1.Get('P') ?? "").Split('.')[0];
                if (p.Length is > 0 and <= 6)
                {
                    p = p.PadLeft(6, '0');
                    values["finishPasses"] = int.Parse(p[..2], CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                    values["chamfer"] = int.Parse(p[2..4], CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                    values["angle"] = int.Parse(p[4..6], CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                }

                values["minCut"] = Field(b1.Get('Q'));
                values["finish"] = Field(b1.Get('R'));
                values["x"] = Field(b2.Get('X'));
                values["z"] = Field(b2.Get('Z'));
                values["taper"] = Field(b2.Get('R'));
                values["height"] = Field(b2.Get('P'));
                values["firstCut"] = Field(b2.Get('Q'));
                values["pitch"] = Field(b2.Get('F'));
                break;
            case "G74" or "G75":
                bool face = code == "G74";
                if (first != second)
                {
                    values["peckRetract"] = Field(b1.Get('R'));
                }

                values["x"] = Field(b2.Get('X'));
                values["z"] = Field(b2.Get('Z'));
                values["peck"] = Field(face ? b2.Get('Q') : b2.Get('P'));
                values["shift"] = Field(face ? b2.Get('P') : b2.Get('Q'));
                values["feed"] = Field(b2.Get('F'));
                break;
        }

        int cycleLast = last;

        // Aproximação e cabeçalho, de baixo para cima
        int top = first;
        double? appX = null;
        double? appZ = null;
        if (top - 1 >= 0 && IsRapidXz(blocks[top - 1], out double ax, out double az, allowCoolant: true))
        {
            top--;
            appX = ax;
            appZ = az;
            if (blocks[top].MCodes.Contains(8))
            {
                values["coolant"] = "1"; // M8 na aproximação: o assistente escreve na linha da rotação
            }

            values["appX"] = Field(blocks[top].Get('X'));
            values["appZ"] = Field(blocks[top].Get('Z'));
        }

        bool spindle = false;
        bool g50 = false;
        bool tool = false;
        while (top - 1 >= 0)
        {
            Block h = blocks[top - 1];
            if (!spindle && IsSpindle(h))
            {
                spindle = true;
                foreach (int g in h.GCodes)
                {
                    values["speedMode"] = g == 96 ? "G96" : "G97";
                }

                if (h.Get('S') is { } s)
                {
                    values["speed"] = Field(s);
                }

                foreach (int m in h.MCodes)
                {
                    if (m is 3 or 4)
                    {
                        values["direction"] = "M" + m.ToString(CultureInfo.InvariantCulture);
                    }
                    else if (m == 8)
                    {
                        values["coolant"] = "1";
                    }
                }
            }
            else if (!g50 && h.Body.Count() == 2 && h.GCodes.SequenceEqual([50]) && h.Get('S') is { } max)
            {
                g50 = true;
                values["maxRpm"] = Field(max);
            }
            else if (!tool && h.Body.All(w => w.Letter == 'T') && (h.Has('T') || (h.Comment.Length > 0 && h.Words.Count == 0)))
            {
                tool = true;
                if (h.Get('T') is { } t)
                {
                    values["tool"] = "T" + t;
                }

                if (h.Comment.Length > 0)
                {
                    values["comment"] = h.Comment;
                }
            }
            else
            {
                break;
            }

            top--;
        }

        // Perfil do G71/G72/G73
        var profile = new List<(double X, double Z)>();
        bool inRange = false;
        string note = "";
        if (code is "G71" or "G72" or "G73")
        {
            int? ns = ToInt(values.GetValueOrDefault("ns"));
            int? nf = ToInt(values.GetValueOrDefault("nf"));
            int start = ns is { } a ? Array.FindIndex(blocks, b => b.N == a) : -1;
            int end = nf is { } z ? Array.FindIndex(blocks, b => b.N == z) : -1;
            if (start < 0 || end < start)
            {
                note = "Perfil não encontrado (N do P e do Q): a tabela fica vazia.";
            }
            else if (!ReadProfile(code, blocks, start, end, appX, appZ, profile))
            {
                profile.Clear();
                note = "O perfil tem arco, avanço F, incremental ou outros comandos: fica como está no programa.";
            }
            else if (start == second + 1)
            {
                inRange = true;
                last = end;
            }
            else
            {
                note = "O perfil está em outro lugar do programa: ao atualizar, só o ciclo muda.";
            }
        }

        // Recuo final (só quando o perfil não ficou no meio)
        bool profileOutside = code is "G71" or "G72" or "G73" && !inRange;
        if (!profileOutside && last + 1 < blocks.Length && IsRapidXz(blocks[last + 1], out _, out _))
        {
            last++;
            values["retX"] = Field(blocks[last].Get('X'));
            values["retZ"] = Field(blocks[last].Get('Z'));
            if (last + 1 < blocks.Length && blocks[last + 1].Body.Count() == 1 && blocks[last + 1].MCodes.SequenceEqual([9]))
            {
                last++;
            }
        }

        foreach (string key in values.Where(kv => kv.Value.Length == 0).Select(kv => kv.Key).ToList())
        {
            values.Remove(key);
        }

        return new CycleRead(code, values, profile, top, last, inRange, note) { CycleFirstLine = first, CycleLastLine = cycleLast };
    }

    private static bool IsSecond(string code, Block b) => code switch
    {
        "G71" or "G72" or "G73" => b.Has('P') && b.Has('Q'),
        "G76" => b.Has('X') || b.Has('Z'),
        _ => b.Has('X') || b.Has('Z') || b.Has('P') || b.Has('Q') || b.Has('F'),
    };

    private static void ReadProfilePair(Block b, Dictionary<string, string> values)
    {
        values["ns"] = Field(b.Get('P'));
        values["nf"] = Field(b.Get('Q'));
        values["finishX"] = Field(b.Get('U'));
        values["finishZ"] = Field(b.Get('W'));
        values["feed"] = Field(b.Get('F'));
    }

    /// <summary>"G00 X.. Z.." sozinho (sem outras palavras além do N; na aproximação aceita M8).</summary>
    private static bool IsRapidXz(Block b, out double x, out double z, bool allowCoolant = false)
    {
        x = 0;
        z = 0;
        var body = b.Body.Where(w => !(allowCoolant && w.Letter == 'M' && ToInt(w.Value) == 8)).ToList();
        if (body.Count != 3 || body.Any(w => w.Letter is not ('G' or 'X' or 'Z')) || !b.GCodes.SequenceEqual([0]) || ToNum(b.Get('X')) is not { } bx || ToNum(b.Get('Z')) is not { } bz)
        {
            return false;
        }

        x = bx;
        z = bz;
        return true;
    }

    /// <summary>Linha de rotação: só G96/G97, S, M3/M4/M8.</summary>
    private static bool IsSpindle(Block b) =>
        b.Body.Any() && b.Body.All(w => w.Letter is 'S' || (w.Letter == 'G' && ToInt(w.Value) is 96 or 97) || (w.Letter == 'M' && ToInt(w.Value) is 3 or 4 or 8))
        && (b.Has('S') || b.GCodes.Any() || b.MCodes.Any(m => m is 3 or 4));

    /// <summary>Perfil só com retas G00/G01 em X/Z absolutos; junta o 1º par (entra num eixo, depois no outro) num ponto.</summary>
    private static bool ReadProfile(string code, Block[] blocks, int start, int end, double? appX, double? appZ, List<(double X, double Z)> points)
    {
        double? x = appX;
        double? z = appZ;
        var steps = new List<(bool X, bool Z)>();
        for (int i = start; i <= end; i++)
        {
            Block b = blocks[i];
            foreach (var (letter, value) in b.Body)
            {
                bool ok = letter switch
                {
                    'G' => ToInt(value) is 0 or 1,
                    'X' or 'Z' => true, // F no perfil (avanço do acabamento) se perderia ao reescrever
                    _ => false,
                };
                if (!ok)
                {
                    return false;
                }
            }

            double? nx = ToNum(b.Get('X'));
            double? nz = ToNum(b.Get('Z'));
            if (nx is null && nz is null)
            {
                continue;
            }

            x = nx ?? x;
            z = nz ?? z;
            if (x is null || z is null)
            {
                // Sem aproximação antes, o 1º bloco que só anda num eixo não tem o outro: espera o próximo
                if (points.Count == 0 && steps.Count == 0)
                {
                    steps.Add((nx is not null, nz is not null));
                    continue;
                }

                return false;
            }

            points.Add((x.Value, z.Value));
            steps.Add((nx is not null, nz is not null));
        }

        // Escrita do assistente: G71 "N G00 X" + "G01 Z" (G72 ao contrário) = um ponto só
        if (steps.Count >= 2)
        {
            bool merge = code == "G72"
                ? steps[0] == (false, true) && steps[1] == (true, false)
                : steps[0] == (true, false) && steps[1] == (false, true);
            if (merge && points.Count >= 2 && points.Count == steps.Count)
            {
                points.RemoveAt(0);
            }
        }

        return points.Count >= 2;
    }
}
