using System.Globalization;
using System.Text.RegularExpressions;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Trajectory;

/// <summary>Troca de fixação: os giros da peça e onde o zero novo (<see cref="Code"/>) fica nela, medido do zero de antes (<see cref="Base"/>), com a peça ainda como estava.</summary>
public sealed record FixtureStep(int Number, IReadOnlyList<ModelTurn> Turns, int Code, Point3 Origin, int Base);

/// <summary>O que está escrito num M00: o texto dele e a linha da fixação (null = não tem, ou não dá para ler).</summary>
public sealed record FixtureNote(string Text, FixtureStep? Step);

/// <summary>
/// CODE-FIXACOES-01: a linha de comentário que o CAM grava depois do M00, para o Code saber como a peça foi virada:
/// "(FIXACAO 2: GIRO X-90, G55 EM X0 Y-15. Z-25. DO G54)". A máquina ignora. Sem ela nada é suposto.
/// </summary>
public static partial class FixtureHeader
{
    private static readonly (string Text, ModelTurn Turn)[] Names =
    [
        ("X+90", ModelTurn.XPlus90), ("X-90", ModelTurn.XMinus90), ("Y+90", ModelTurn.YPlus90), ("Y-90", ModelTurn.YMinus90),
        ("Z+90", ModelTurn.ZPlus90), ("Z-90", ModelTurn.ZMinus90), ("X180", ModelTurn.Flip), ("Y180", ModelTurn.FlipY),
    ];

    /// <summary>Texto da linha, sem parênteses nem ";".</summary>
    public static string Note(FixtureStep step, bool fanuc)
    {
        ArgumentNullException.ThrowIfNull(step);
        string N(double v)
        {
            string s = (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
            return fanuc && s != "0" && !s.Contains('.', StringComparison.Ordinal) ? s + "." : s;
        }

        string turns = step.Turns.Count == 0 ? "SEM GIRO" : "GIRO " + string.Join(' ', step.Turns.Select(t => Names.First(n => n.Turn == t).Text));
        return $"FIXACAO {step.Number}: {turns}, G{step.Code} EM X{N(step.Origin.X)} Y{N(step.Origin.Y)} Z{N(step.Origin.Z)} DO G{step.Base}";
    }

    /// <summary>
    /// Os M00 do programa (linha → o que está escrito neles). A linha da fixação vale quando vem logo depois do M00, só com comentário ou
    /// linha vazia entre os dois.
    /// </summary>
    public static IReadOnlyDictionary<int, FixtureNote> Read(string program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var found = new Dictionary<int, FixtureNote>();
        if (!program.Contains("M0", StringComparison.OrdinalIgnoreCase))
        {
            return found;
        }

        string[] lines = program.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (!line.Contains("M0", StringComparison.OrdinalIgnoreCase) || !StopPattern().IsMatch(CommentPattern().Replace(line, " ")))
            {
                continue;
            }

            string text = CommentPattern().Match(line).Value.Trim().Trim('(', ')', ';').Trim();
            FixtureStep? step = null;
            for (int k = i + 1; k < lines.Length && step is null && CommentPattern().Replace(lines[k], "").Trim().Length == 0; k++)
            {
                step = StepOf(lines[k]);
            }

            found[i + 1] = new FixtureNote(text, step);
        }

        return found;
    }

    private static FixtureStep? StepOf(string line)
    {
        Match m = NotePattern().Match(line);
        if (!m.Success)
        {
            return null;
        }

        var turns = new List<ModelTurn>();
        foreach (string name in m.Groups["turns"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int at = Array.FindIndex(Names, n => n.Text == name.ToUpperInvariant());
            if (at < 0)
            {
                return null;
            }

            turns.Add(Names[at].Turn);
        }

        int I(string g) => int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
        double V(string g) => double.Parse(m.Groups[g].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
        return new FixtureStep(I("n"), turns, I("code"), new Point3(V("x"), V("y"), V("z")), I("base"));
    }

    /// <summary>Para onde vai a direção (ou o ponto, em volta da origem) depois dos giros.</summary>
    internal static Point3 Turned(Point3 v, IEnumerable<ModelTurn> turns) => turns.Aggregate(v, (p, t) => TriangleMesh.Turn(t, p));

    [GeneratedRegex(@"\([^)]*\)?|;.*")]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"(?<![A-Z_\d.])M0{1,2}(?![\d.=])", RegexOptions.IgnoreCase)]
    private static partial Regex StopPattern();

    [GeneratedRegex(@"^\s*(?:\(|;)\s*FIXACAO (?<n>\d{1,3}): (?:SEM GIRO|GIRO (?<turns>[XYZ+\-\d ]+)), G(?<code>\d{1,3}) EM X(?<x>-?\d+\.?\d*) Y(?<y>-?\d+\.?\d*) Z(?<z>-?\d+\.?\d*) DO G(?<base>\d{1,3})\s*\)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex NotePattern();
}
