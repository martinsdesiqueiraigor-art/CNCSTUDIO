using System.Globalization;
using System.Text.RegularExpressions;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Execution;

/// <summary>Zero de um lado da peça: <see cref="Code"/> fica a <see cref="Shift"/> do <see cref="Base"/> (55, 54 e X0 Y0 Z15 = G55 é o G54 mais 15 em Z).</summary>
public sealed record WorkOffsetShift(int Code, int Base, Point3 Shift);

/// <summary>
/// CAM-ZEROS-01: o programa com um G5x por lado leva no cabeçalho onde cada zero fica em relação ao do Lado 1 ("ZERO G55: G54 + X0 Y0 Z15"). Sem
/// isso o simulador poria todos no mesmo lugar e acusaria batida, ou deixaria de acusar.
/// </summary>
public static partial class WorkOffsetHeader
{
    private static string N(double v) => (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Texto da linha, sem parênteses nem ";".</summary>
    public static string Note(WorkOffsetShift s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return string.Create(CultureInfo.InvariantCulture, $"ZERO G{s.Code}: G{s.Base} + X{N(s.Shift.X)} Y{N(s.Shift.Y)} Z{N(s.Shift.Z)}");
    }

    /// <summary>Lê as linhas dos comentários. Zero repetido: vale a primeira linha dele.</summary>
    public static IReadOnlyDictionary<int, WorkOffsetShift> Read(string program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var found = new Dictionary<int, WorkOffsetShift>();
        foreach (Match m in Pattern().Matches(program))
        {
            int D(string g) => int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
            double V(string g) => double.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
            if (D("code") != D("base"))
            {
                found.TryAdd(D("code"), new WorkOffsetShift(D("code"), D("base"), new Point3(V("x"), V("y"), V("z"))));
            }
        }

        return found;
    }

    [GeneratedRegex(@"(?m)^[ \t]*(?:\(|;)[ \t]*ZERO G(?<code>5(?:[4-9]|0[5-9]|[1-9][0-9])): G(?<base>5(?:[4-9]|0[5-9]|[1-9][0-9])) \+ X(?<x>-?\d+(?:\.\d+)?) Y(?<y>-?\d+(?:\.\d+)?) Z(?<z>-?\d+(?:\.\d+)?)[ \t]*\)?[ \t]*\r?$")]
    private static partial Regex Pattern();
}
