using System.Globalization;
using System.Text.RegularExpressions;

namespace CncStudio.Core.Scene;

/// <summary>
/// CODE-ROSCA-01: suporte de rosca do torno com as medidas do catálogo. Externo (SER): cabo quadrado "Shank", comprimento L,
/// cabeça L1 e largura B da ponta da pastilha até o lado de trás do cabo. Interno (barra SNR): Ø da barra D, f do eixo da barra
/// até a ponta, comprimento L, cabeça L1 (rebaixo até o eixo) e furo mínimo Dmin. "InsertSize" = 11 ou 16 (pastilha 11/16 ER/NR).
/// Valores típicos de catálogo (o Igor confere com o fornecedor; no cadastro todos podem ser mudados).
/// </summary>
public sealed partial record ThreadHolder(string Code, bool Internal, int InsertSize, double Shank, double B, double D, double F, double L, double L1, double Dmin)
{
    /// <summary>Lista do cadastro (16/12, Igor usa barras Ø10, 16, 25 e 32).</summary>
    public static readonly IReadOnlyList<ThreadHolder> Catalog =
    [
        External("SER2525M16", 16, shank: 25, l: 150, l1: 22, b: 32),
        External("SER2020K16", 16, shank: 20, l: 125, l1: 20, b: 25),
        Bar("SNR0010K11", 11, d: 10, f: 7, l: 125, l1: 15, dmin: 13),
        Bar("SNR0016Q16", 16, d: 16, f: 11, l: 180, l1: 25, dmin: 20),
        Bar("SNR0025S16", 16, d: 25, f: 17, l: 250, l1: 32, dmin: 30),
        Bar("SNR0032T16", 16, d: 32, f: 22, l: 300, l1: 40, dmin: 40),
    ];

    /// <summary>Desenho padrão quando o suporte não foi informado (como a pastilha 80° sem código ISO no torneamento).</summary>
    public static ThreadHolder Default(bool isInternal) => Find(isInternal ? "SNR0016Q16" : "SER2525M16")!;

    public static ThreadHolder External(string code, int insert, double shank, double l, double l1, double b) =>
        new(code, false, insert, shank, b, 0, 0, l, l1, 0);

    public static ThreadHolder Bar(string code, int insert, double d, double f, double l, double l1, double dmin) =>
        new(code, true, insert, 0, 0, d, f, l, l1, dmin);

    /// <summary>Suporte da lista pelo código (sem espaços, maiúsculas indiferentes); null quando não está na lista.</summary>
    public static ThreadHolder? Find(string? code)
    {
        string key = (code ?? "").Replace(" ", "").ToUpperInvariant();
        return key.Length == 0 ? null : Catalog.FirstOrDefault(h => h.Code == key);
    }

    /// <summary>Aresta da pastilha de rosca (lado do triângulo, mm) pelo tamanho: 16 → 16,5 (IC 9,525); 11 → 11 (IC 6,35).</summary>
    public static double InsertEdge(int size) => size switch
    {
        11 => 6.35 * Math.Sqrt(3),
        22 => 12.7 * Math.Sqrt(3),
        27 => 15.875 * Math.Sqrt(3),
        _ => 9.525 * Math.Sqrt(3),
    };

    /// <summary>Tamanho da pastilha de rosca pelo código ("16ER", "11NR", "16 ER AG60"); null quando não é pastilha de rosca.</summary>
    public static int? InsertSizeOf(string? code)
    {
        Match m = InsertRegex().Match((code ?? "").Replace(" ", "").ToUpperInvariant());
        if (!m.Success)
        {
            return null;
        }

        int size = int.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture);
        return size is 11 or 16 or 22 or 27 ? size : null;
    }

    [GeneratedRegex(@"^(?<s>\d{2})[EN][RL]")]
    private static partial Regex InsertRegex();
}
