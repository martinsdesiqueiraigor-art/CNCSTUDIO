using System.Globalization;
using System.Text.RegularExpressions;

namespace CncStudio.Core.Scene;

/// <summary>
/// WEB-FERR-ISO-01: pastilha de torneamento lida do código ISO 1832 (ex.: "DCMT11T308", "CNMG120408"):
/// 1ª letra = forma (ângulo da ponta), dois dígitos = tamanho (≈ comprimento da aresta em mm; na redonda, o diâmetro),
/// depois a espessura e o raio da ponta (décimos de mm). Só para desenho: a simulação não usa estes números.
/// </summary>
/// <param name="Shape">Letra da forma: C, D, K, V, S, T, W ou R.</param>
/// <param name="NoseAngle">Ângulo da ponta em graus (0 na redonda).</param>
/// <param name="Size">Tamanho do código em mm (aresta; diâmetro na redonda).</param>
/// <param name="Thickness">Espessura em mm (4,76 quando o código não diz).</param>
/// <param name="NoseRadius">Raio da ponta em mm, quando o código diz.</param>
/// <param name="Code">Parte do texto reconhecida, em maiúsculas.</param>
public sealed partial record InsertIso(char Shape, double NoseAngle, double Size, double Thickness, double? NoseRadius, string Code)
{
    private static readonly Dictionary<char, double> Angles = new()
    {
        ['C'] = 80, ['D'] = 55, ['K'] = 55, ['V'] = 35, ['S'] = 90, ['T'] = 60, ['W'] = 80, ['R'] = 0,
    };

    // Espessura (mm) pelo código de dois caracteres da ISO 1832
    private static readonly Dictionary<string, double> Thicknesses = new()
    {
        ["01"] = 1.59, ["T1"] = 1.98, ["02"] = 2.38, ["T2"] = 2.78, ["03"] = 3.18, ["T3"] = 3.97,
        ["04"] = 4.76, ["05"] = 5.56, ["06"] = 6.35, ["07"] = 7.94, ["09"] = 9.52,
    };

    /// <summary>Ângulo de posição κ (graus) pela letra do estilo do suporte (3ª letra do código: SDJCR → J = 93°).</summary>
    private static readonly Dictionary<char, double> Approach = new()
    {
        ['A'] = 90, ['B'] = 75, ['D'] = 45, ['E'] = 60, ['G'] = 90, ['H'] = 107.5, ['J'] = 93, ['K'] = 75, ['L'] = 95,
        ['M'] = 50, ['N'] = 63, ['Q'] = 107.5, ['R'] = 75, ['S'] = 45, ['T'] = 60, ['U'] = 93, ['V'] = 72.5, ['Y'] = 85,
    };

    /// <summary>Nome da forma para legendas ("rômbica 55°").</summary>
    public string ShapeName => Shape switch
    {
        'C' => "rômbica 80°",
        'D' => "rômbica 55°",
        'K' => "paralelogramo 55°",
        'V' => "rômbica 35°",
        'S' => "quadrada 90°",
        'T' => "triangular 60°",
        'W' => "trigonal 80°",
        _ => "redonda",
    };

    /// <summary>Lê o código; null quando o texto não é de pastilha de torneamento conhecida.</summary>
    public static InsertIso? Parse(string? code)
    {
        Match m = IsoRegex().Match((code ?? "").Trim().ToUpperInvariant());
        if (!m.Success)
        {
            return null;
        }

        char shape = m.Groups["shape"].Value[0];
        double size = double.Parse(m.Groups["size"].Value, CultureInfo.InvariantCulture);
        if (size <= 0)
        {
            return null;
        }

        double thickness = Thicknesses.TryGetValue(m.Groups["thick"].Value, out double t) ? t : 4.76;
        double? nose = m.Groups["nose"].Success && m.Groups["nose"].Value != "M0"
            ? double.Parse(m.Groups["nose"].Value, CultureInfo.InvariantCulture) / 10
            : null;
        return new InsertIso(shape, Angles[shape], size, thickness, nose, m.Value);
    }

    /// <summary>
    /// Ângulo de posição κ do suporte pelo código (ex.: "SDJCR2525M11", "PCLNR", "S16Q-SCLCR09"); null quando não reconhece.
    /// </summary>
    public static double? HolderApproach(string? holderCode)
    {
        Match m = HolderRegex().Match((holderCode ?? "").ToUpperInvariant());
        return m.Success ? Approach[m.Groups["style"].Value[0]] : null;
    }

    [GeneratedRegex(@"^(?<shape>[CDKRSTVW])[A-Z][A-Z][A-Z](?<size>\d{2})(?<thick>[0-9T]\d)(?<nose>\d{2}|M0)?")]
    private static partial Regex IsoRegex();

    [GeneratedRegex(@"[A-Z][CDKRSTVW](?<style>[ABDEGHJKLMNQRSTUVY])[A-Z][RLN]")]
    private static partial Regex HolderRegex();
}
