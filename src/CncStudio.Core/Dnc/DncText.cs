using System.Text;

namespace CncStudio.Core.Dnc;

/// <summary>Problema que trava o envio (linha 1 = primeira linha do programa; 0 = o programa todo).</summary>
public sealed record DncProblem(int Line, string Message);

/// <summary>Programa pronto para a porta.</summary>
/// <param name="Bytes">Exatamente o que sai na porta (nulos, marcadores, fins de linha).</param>
/// <param name="LineEnds">Posição (em bytes) logo depois do fim de cada linha do programa original, para mostrar "linha N de M".</param>
/// <param name="Preview">Primeiras linhas como vão sair, com os nulos escritos como "⟨N nulos⟩".</param>
public sealed record DncPrepared(byte[] Bytes, int[] LineEnds, string Preview, IReadOnlyList<DncProblem> Problems)
{
    public bool CanSend => Problems.Count == 0;
}

/// <summary>
/// DNC-01: prepara o texto do programa para a máquina e limpa o que a máquina manda de volta.
/// Não muda o conteúdo das linhas: só junta nulos, marcadores e cabeçalho que o perfil pede e o fim de linha escolhido.
/// </summary>
public static class DncText
{
    private const int PreviewLines = 6;

    public static DncPrepared Prepare(string text, string fileName, DncProfile profile)
    {
        var problems = new List<DncProblem>();
        foreach (string missing in profile.MissingForSend())
            problems.Add(new DncProblem(0, "Perfil incompleto: " + missing));
        if (problems.Count > 0) return new DncPrepared([], [], "", problems);

        List<string> lines = SplitLines(text);
        for (int i = 0; i < lines.Count; i++)
        {
            string bad = BadChars(lines[i]);
            if (bad.Length > 0)
                problems.Add(new DncProblem(i + 1, $"Caractere que a máquina não lê: {bad}"));
        }
        if (lines.All(string.IsNullOrWhiteSpace)) problems.Add(new DncProblem(0, "O programa está vazio."));

        // Cabeçalho e marcadores que faltam (o que o programa já tem não se repete)
        var head = new List<string>();
        var tail = new List<string>();
        int first = FirstContentLine(lines);
        string firstLine = first >= 0 ? lines[first].Trim() : "";
        if (profile.SiemensHeader == true)
        {
            if (firstLine == "%")
                problems.Add(new DncProblem(first + 1, "O programa começa com % sozinho (jeito Fanuc); no Siemens o início é o cabeçalho %_N_. Tire o % ou desligue o cabeçalho Siemens."));
            else if (!firstLine.StartsWith("%_N_", StringComparison.Ordinal))
            {
                string? header = SiemensHeader(fileName, out string? error);
                if (header is null) problems.Add(new DncProblem(0, error!));
                else { head.Add(header); head.Add(";$PATH=/_N_" + (header.EndsWith("_SPF", StringComparison.Ordinal) ? "SPF" : "MPF") + "_DIR"); }
            }
        }
        else if (profile.Marker == DncMarker.Percent && firstLine != "%")
        {
            head.Add("%");
        }
        if (profile.Marker == DncMarker.Percent)
        {
            int last = LastContentLine(lines);
            if (last < 0 || lines[last].Trim() != "%" || last == first) tail.Add("%");
        }

        string eol = profile.LineEnd switch { DncLineEnd.CrLf => "\r\n", DncLineEnd.Cr => "\r", _ => "\n" };
        var bytes = new List<byte>();
        bytes.AddRange(new byte[profile.LeaderNulls!.Value]);
        var preview = new StringBuilder();
        if (profile.LeaderNulls > 0) preview.Append($"⟨{profile.LeaderNulls} nulos⟩\n");
        int previewCount = 0;
        void Write(string line)
        {
            bytes.AddRange(Encoding.ASCII.GetBytes(line + eol));
            if (previewCount++ < PreviewLines) preview.Append(line).Append('\n');
        }
        foreach (string h in head) Write(h);
        int[] lineEnds = new int[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            Write(lines[i]);
            lineEnds[i] = bytes.Count;
        }
        foreach (string t in tail) Write(t);
        bytes.AddRange(new byte[profile.TrailerNulls!.Value]);
        if (previewCount > PreviewLines) preview.Append("…\n");
        if (problems.Count > 0) return new DncPrepared([], [], preview.ToString().TrimEnd('\n'), problems);
        return new DncPrepared(bytes.ToArray(), lineEnds, preview.ToString().TrimEnd('\n'), problems);
    }

    /// <summary>
    /// Limpa o que veio da máquina: tira nulos, DEL e os códigos DC1–DC4, junta os fins de linha em "\n"
    /// e, com marcador %, guarda do primeiro % até o % que fecha (o que vem depois é descartado).
    /// </summary>
    public static string Extract(byte[] received, DncProfile profile)
    {
        var sb = new StringBuilder(received.Length);
        foreach (byte raw in received)
        {
            byte b = profile.DataBits == 7 ? (byte)(raw & 0x7F) : raw;
            if (b is 0x00 or 0x7F or >= 0x11 and <= 0x14) continue;
            sb.Append(b < 0x80 ? (char)b : '?');
        }
        List<string> lines = SplitLines(sb.ToString());
        if (profile.Marker == DncMarker.Percent)
        {
            int start = lines.FindIndex(l => l.TrimStart().StartsWith('%'));
            if (start >= 0)
            {
                int end = lines.FindIndex(start + 1, l => l.Trim() == "%");
                lines = end >= 0 ? lines.GetRange(start, end - start + 1) : lines.GetRange(start, lines.Count - start);
            }
        }
        int a = FirstContentLine(lines), z = LastContentLine(lines);
        return a < 0 ? "" : string.Join("\n", lines.GetRange(a, z - a + 1)) + "\n";
    }

    /// <summary>True quando a recepção com marcador já recebeu o % que fecha o programa.</summary>
    public static bool ReceiveComplete(byte[] received, DncProfile profile)
    {
        if (profile.ReceiveEnd != DncReceiveEnd.Marker) return false;
        int percentLines = 0;
        bool lineStart = true;
        foreach (byte raw in received)
        {
            byte b = (byte)(raw & 0x7F);
            if (b is 0x0A or 0x0D) { lineStart = true; continue; }
            if (b is 0x00 or 0x20 or >= 0x11 and <= 0x14) continue;
            if (lineStart && b == (byte)'%' && ++percentLines >= 2) return true;
            lineStart = false;
        }
        return false;
    }

    /// <summary>"%_N_NOME_MPF" a partir do nome do arquivo (.spf = subprograma); null e erro se o nome não serve.</summary>
    public static string? SiemensHeader(string fileName, out string? error)
    {
        string name = Path.GetFileNameWithoutExtension(fileName ?? "").ToUpperInvariant();
        string kind = Path.GetExtension(fileName ?? "").Equals(".spf", StringComparison.OrdinalIgnoreCase) ? "SPF" : "MPF";
        bool ok = name.Length is >= 2 and <= 24 && name.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_');
        error = ok ? null : $"Nome \"{name}\" não serve para o Siemens: use de 2 a 24 letras, números ou _ (renomeie o arquivo).";
        return ok ? $"%_N_{name}_{kind}" : null;
    }

    private static List<string> SplitLines(string text)
    {
        var lines = (text ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').ToList();
        if (lines.Count > 1 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    private static string BadChars(string line)
    {
        var bad = new List<string>();
        foreach (char c in line)
        {
            if (c is >= ' ' and <= '~') continue;
            string shown = c == '\t' ? "TAB" : char.IsControl(c) ? $"0x{(int)c:X2}" : c.ToString();
            if (!bad.Contains(shown)) bad.Add(shown);
        }
        return string.Join(" ", bad);
    }

    private static int FirstContentLine(List<string> lines) => lines.FindIndex(l => !string.IsNullOrWhiteSpace(l));
    private static int LastContentLine(List<string> lines) => lines.FindLastIndex(l => !string.IsNullOrWhiteSpace(l));
}
