using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Scene;

/// <summary>De onde veio o centro do eixo rotativo usado na simulação.</summary>
public enum RotaryCenterSource
{
    /// <summary>O programa não gira a peça.</summary>
    NotTurned,

    /// <summary>Linha "4O EIXO" do programa.</summary>
    Program,

    /// <summary>Perfil de máquina ativo.</summary>
    Profile,

    /// <summary>Ninguém disse: zero da peça.</summary>
    Supposed,

    /// <summary>Não dá para simular a peça girada (eixo no cabeçote, ou C sozinho sem quem diga onde ele está).</summary>
    Unknown,
}

/// <summary>
/// SIM-UNICA-01: a escolha única do centro do 4º eixo. O programa vale mais que o perfil, porque foi calculado para aquele centro;
/// sem os dois, o centro é suposto no zero da peça. Dúvida nunca vira "conferido": <see cref="Doubt"/> diz por quê.
/// </summary>
/// <param name="Source">De onde veio (com eixos de origens diferentes, a menos certa).</param>
/// <param name="Frame">Onde a mesa gira; null = o corte com a peça girada não é simulado.</param>
public sealed record RotaryCenter(RotaryCenterSource Source, RotaryPartFrame? Frame)
{
    /// <summary>Diferença (mm) que ainda é o mesmo centro: o programa leva três casas.</summary>
    private const double Same = 0.0011;

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Por que o resultado com a peça girada não conta como conferido; null = sem dúvida sobre o centro.</summary>
    public string? Doubt { get; init; }

    /// <summary>Aviso para a lista de problemas; null = nada a dizer.</summary>
    public string? Warning { get; init; }

    /// <summary>
    /// Escolhe o centro. <paramref name="path"/>: a trajetória do programa (diz quais eixos giram). <paramref name="profile"/>: perfil de
    /// máquina ativo. Programa que não gira a peça recebe o centro do programa ou do perfil sem aviso: o bruto deitado usa o eixo dele.
    /// </summary>
    public static RotaryCenter Resolve(string program, MachineProfile? profile, ToolPath path)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(path);
        RotaryPartFrame? written = RotaryProgramHeader.Read(program), known = RotaryPartFrame.From(profile);
        string[] turned = path.Machine == MachineKind.Mill ? [.. new[] { "A", "B", "C" }.Where(l => path.Modals.Any(m => Math.Abs(AngleOf(m.Rotary, l)) > 1e-9))] : [];
        if (turned.Length == 0)
        {
            return new RotaryCenter(RotaryCenterSource.NotTurned, written ?? known);
        }

        bool InHead(string l) => profile?.AxisOf(l) is { Carrier: RotaryCarrier.Head };
        string[] missing = [.. turned.Where(l => !Has(written, l))];
        if (missing.FirstOrDefault(InHead) is { } head)
        {
            return new RotaryCenter(RotaryCenterSource.Unknown, null)
            {
                Doubt = $"o eixo {head} é do cabeçote",
                Warning = $"4º eixo: no perfil \"{profile!.Name}\" o eixo {head} é do cabeçote. O corte com ele girado não é simulado nem conferido.",
            };
        }

        RotaryPartFrame frame = written ?? Empty;
        RotaryCenterSource source = RotaryCenterSource.Program;
        foreach (string l in missing.Where(l => Has(known, l)))
        {
            frame = Take(frame, known!, l);
            source = RotaryCenterSource.Profile;
        }

        string[] nobody = [.. missing.Where(l => !Has(known, l))];
        if (nobody.Length > 0)
        {
            if (turned.Length == 1 && nobody[0] == "C")
            {
                // C sozinho pode ser a orientação do fuso: sem quem diga, não se supõe mesa
                return new RotaryCenter(RotaryCenterSource.Unknown, null)
                {
                    Doubt = "o programa não diz onde fica o centro do eixo C",
                    Warning = "Eixo C: o programa e o perfil da máquina não dizem se ele está na mesa. O corte com ele girado não é simulado nem conferido.",
                };
            }

            foreach (string l in nobody)
            {
                frame = Take(frame, AtZero, l);
            }

            return new RotaryCenter(RotaryCenterSource.Supposed, frame) { Doubt = "o programa não diz onde fica o centro do 4º eixo", Warning = RotaryProgramHeader.SupposedText };
        }

        // o programa manda, mas a máquina ativa diz outra coisa: na máquina a peça gira em outro lugar
        foreach (string l in turned.Where(l => Has(written, l)))
        {
            if (InHead(l))
            {
                return new RotaryCenter(source, frame)
                {
                    Doubt = "o programa e o perfil da máquina dizem eixos diferentes",
                    Warning = $"4º eixo: o programa tem o eixo {l} na mesa e o perfil \"{profile!.Name}\" tem no cabeçote. Confira antes de rodar.",
                };
            }

            // lote B2: centro confirmado no trabalho vale mais que o do perfil, que só sugere; o sentido do giro continua conferido
            bool own = RotaryProgramHeader.Confirmed(program, l) && Has(known, l) && Of(written!, l).Reversed == Of(known!, l).Reversed;
            if (Has(known, l) && !own && !SameCenter(written!, known!, l))
            {
                return new RotaryCenter(source, frame)
                {
                    Doubt = "o programa e o perfil da máquina dizem centros diferentes",
                    Warning = $"4º eixo: o programa usa o eixo {l} com centro {Text(written!, l)} e o perfil \"{profile!.Name}\" usa {Text(known!, l)}. Confira antes de rodar.",
                };
            }
        }

        return new RotaryCenter(source, frame);
    }

    private static readonly RotaryPartFrame Empty = new(0, 0, false, 0, 0, false) { HasA = false, HasB = false };

    private static readonly RotaryPartFrame AtZero = Empty with { HasA = true, HasB = true, HasC = true };

    private static double AngleOf(RotaryAngles r, string letter) => letter switch { "A" => r.A, "B" => r.B, _ => r.C };

    private static bool Has(RotaryPartFrame? f, string letter) => f is not null && letter switch { "A" => f.HasA, "B" => f.HasB, _ => f.HasC };

    private static (double U, double V, bool Reversed) Of(RotaryPartFrame f, string letter) =>
        letter switch { "A" => (f.AY, f.AZ, f.AReversed), "B" => (f.BX, f.BZ, f.BReversed), _ => (f.CX, f.CY, f.CReversed) };

    private static bool SameCenter(RotaryPartFrame a, RotaryPartFrame b, string letter)
    {
        (double u, double v, bool reversed) = Of(a, letter);
        (double u2, double v2, bool reversed2) = Of(b, letter);
        return Math.Abs(u - u2) <= Same && Math.Abs(v - v2) <= Same && reversed == reversed2;
    }

    /// <summary><paramref name="frame"/> com o eixo <paramref name="letter"/> de <paramref name="from"/>.</summary>
    internal static RotaryPartFrame Take(RotaryPartFrame frame, RotaryPartFrame from, string letter) => letter switch
    {
        "A" => frame with { HasA = true, AY = from.AY, AZ = from.AZ, AReversed = from.AReversed },
        "B" => frame with { HasB = true, BX = from.BX, BZ = from.BZ, BReversed = from.BReversed },
        _ => frame with { HasC = true, CX = from.CX, CY = from.CY, CReversed = from.CReversed },
    };

    private static string Text(RotaryPartFrame f, string letter)
    {
        (double u, double v, bool reversed) = Of(f, letter);
        (string h, string w) = letter switch { "A" => ("Y", "Z"), "B" => ("X", "Z"), _ => ("X", "Y") };
        string N(double n) => Math.Round(n, 3).ToString("0.###", Br);
        return $"{h}{N(u)} {w}{N(v)}{(reversed ? ", sentido invertido" : "")}";
    }
}
