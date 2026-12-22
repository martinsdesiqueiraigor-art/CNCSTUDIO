using System.Globalization;
using System.Text;

namespace CncStudio.Core.Generators;

/// <summary>Controle em que o programa gerado vai rodar.</summary>
public enum GeneratorControl
{
    Fanuc,
    Siemens,
}

/// <summary>
/// Escreve o programa gerado no formato de um controle: cabeçalho, linhas, comentários, furação e rodapé. O gerador só
/// calcula as posições; o que muda entre Fanuc e Siemens fica aqui.
/// </summary>
internal abstract class ProgramWriter
{
    protected StringBuilder Text { get; } = new();

    public static ProgramWriter For(GeneratorControl control) =>
        control == GeneratorControl.Siemens ? new SiemensProgramWriter() : new FanucProgramWriter();

    /// <summary>Cabeçalho: identificação, estado inicial, zero-peça, ferramenta e rotação.</summary>
    public abstract void Header(string title, int program, int tool, double speed, string toolNote);

    /// <summary>Sobe a ferramenta, para o fuso e termina o programa.</summary>
    public abstract void Footer();

    public abstract void Comment(string text);

    /// <summary>
    /// Furos nas posições dadas, na ordem, e cancelamento do ciclo. <paramref name="peck"/> = 0 fura direto;
    /// <paramref name="indentPositions"/> escreve as posições do Fanuc com um espaço antes.
    /// </summary>
    public abstract void Drill(IReadOnlyList<(double X, double Y)> points, double top, double clearance, double bottom, double peck, double feed, bool indentPositions = false);

    /// <summary>Uma linha de movimento: comando ("G00" a "G03") seguido das palavras.</summary>
    public void Line(string command, params (char Letter, double Value)[] words)
    {
        Text.Append(Command(command));
        foreach ((char letter, double value) in words)
        {
            Text.Append(' ').Append(Word(letter, value));
        }

        Text.Append('\n');
    }

    /// <summary>Linha já pronta, sem conversão.</summary>
    public void Raw(string line) => Text.Append(line).Append('\n');

    public string Word(char letter, double value) => letter + Number(value);

    public override string ToString() => Text.ToString();

    protected abstract string Command(string command);

    protected abstract string Number(double value);

    /// <summary>Até 3 casas, sem zeros à direita e sem "-0".</summary>
    protected static string Plain(double value)
    {
        double rounded = Math.Round(value, 3);
        return (rounded == 0 ? 0 : rounded).ToString("0.###", CultureInfo.InvariantCulture);
    }

    protected static string Integer(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Formato Fanuc: "%", número O, comentário entre parênteses, número com ponto e ciclos G81/G83.</summary>
internal sealed class FanucProgramWriter : ProgramWriter
{
    public override void Header(string title, int program, int tool, double speed, string toolNote)
    {
        Raw("%");
        Raw($"O{Integer(program)} ({title})");
        Comment("RASCUNHO GERADO PELO CASILLAS CODE - CONFIRA ANTES DE USAR NA MAQUINA");
        Raw("G21 G17 G40 G49 G80 G90 G94");
        Raw("G54");
        Raw($"T{Integer(tool)} M06 ({toolNote})");
        Raw($"G43 H{Integer(tool)} Z50.");
        Raw(Word('S', speed).TrimEnd('.') + " M03");
    }

    public override void Footer()
    {
        Raw("G00 Z50.");
        Raw("M05");
        Raw("M30");
    }

    public override void Comment(string text) => Raw($"({text})");

    public override void Drill(IReadOnlyList<(double X, double Y)> points, double top, double clearance, double bottom, double peck, double feed, bool indentPositions = false)
    {
        (double x, double y) = points[0];
        Line("G00", ('X', x), ('Y', y));
        List<(char, double)> cycle = [('X', x), ('Y', y), ('Z', bottom), ('R', top + clearance)];
        if (peck > 0)
        {
            cycle.Add(('Q', peck));
        }

        cycle.Add(('F', feed));
        Line(peck > 0 ? "G83" : "G81", [.. cycle]);
        foreach ((double px, double py) in points.Skip(1))
        {
            Raw($"{(indentPositions ? " " : "")}{Word('X', px)} {Word('Y', py)}");
        }

        Raw("G80");
    }

    protected override string Command(string command) => command;

    /// <summary>Sempre com ponto decimal (50.), para o controle não ler em milésimos.</summary>
    protected override string Number(double value)
    {
        string s = Plain(value);
        return s.Contains('.') ? s : s + ".";
    }
}

/// <summary>
/// Formato Siemens: comentário com ";", G0/G1/G2/G3, aresta D1 e furação com MCALL CYCLE81/CYCLE83.
/// G-code novo: nunca rodado em máquina.
/// </summary>
internal sealed class SiemensProgramWriter : ProgramWriter
{
    public override void Header(string title, int program, int tool, double speed, string toolNote)
    {
        Title(title);
        Start(tool, speed, toolNote);
    }

    public void Title(string title)
    {
        Comment(title);
        Comment("RASCUNHO GERADO PELO CASILLAS CODE - CONFIRA ANTES DE USAR NA MAQUINA");
    }

    /// <summary>Estado inicial, zero-peça, ferramenta (aresta D1) e rotação.</summary>
    public void Start(int tool, double speed, string toolNote)
    {
        Raw("G71 G17 G40 G90 G94");
        Raw("G54");
        Raw($"T{Integer(tool)} ; {toolNote}");
        Raw("M6");
        Raw("D1");
        Raw("G0 Z50");
        Raw($"{Word('S', speed)} M3");
    }

    public override void Footer()
    {
        Raw("G0 Z50");
        Raw("M5");
        Raw("M30");
    }

    public override void Comment(string text) => Raw("; " + text);

    /// <summary>
    /// CYCLE81(RTP, RFP, SDIS, DP) e CYCLE83(RTP, RFP, SDIS, DP, DPR, FDEP, FDPR, DAM, DTB, DTS, FRF, VARI): recua ao topo + folga;
    /// picada em FDPR, sem redução (DAM = 0) e com retirada total (VARI = 1). DPR fica vazio: a profundidade é só a absoluta (DP).
    /// </summary>
    public override void Drill(IReadOnlyList<(double X, double Y)> points, double top, double clearance, double bottom, double peck, double feed, bool indentPositions = false)
    {
        Line("G00", ('X', points[0].X), ('Y', points[0].Y));
        Raw(Word('F', feed));
        string args = $"{Number(top + clearance)},{Number(top)},{Number(clearance)},{Number(bottom)}";
        Raw(peck > 0 ? $"MCALL CYCLE83({args},,,{Number(peck)},0,,,1,1)" : $"MCALL CYCLE81({args})");
        foreach ((double x, double y) in points)
        {
            Raw($"{Word('X', x)} {Word('Y', y)}");
        }

        Raw("MCALL");
    }

    /// <summary>"G01" → "G1".</summary>
    protected override string Command(string command) => command.StartsWith("G0", StringComparison.Ordinal) ? "G" + command[2..] : command;

    protected override string Number(double value) => Plain(value);
}
