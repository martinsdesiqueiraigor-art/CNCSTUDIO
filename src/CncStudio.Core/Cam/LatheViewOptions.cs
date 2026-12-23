namespace CncStudio.Core.Cam;

/// <summary>Como a peça aparece no 3D do Trabalho torno.</summary>
public enum LathePartDisplay
{
    /// <summary>Com um quarto aberto, para ver o furo.</summary>
    Section,

    /// <summary>Volta inteira.</summary>
    Whole,

    /// <summary>Volta inteira transparente.</summary>
    Transparent,
}

/// <summary>
/// CAM-TORNO-PADRAO-01: escolhas de exibição do Perfil e do 3D do torno. Só visualização; ficam nas preferências do app
/// (<see cref="ToText"/>), nunca no trabalho.
/// </summary>
public sealed record LatheViewOptions
{
    public static LatheViewOptions Default { get; } = new();

    public LathePartDisplay Part { get; init; } = LathePartDisplay.Section;

    /// <summary>Pinta o volume que a operação tirou, em vez da superfície que ela deixou.</summary>
    public bool RemovedVolume { get; init; }

    /// <summary>Pinta todas as operações, cada uma na cor dela, em vez de só a escolhida.</summary>
    public bool PaintAll { get; init; }

    public bool Path { get; init; } = true;

    public bool Rapids { get; init; } = true;

    public string ToText() => string.Join(';',
        "peca=" + Part switch { LathePartDisplay.Whole => "inteira", LathePartDisplay.Transparent => "transparente", _ => "corte" },
        "pintar=" + (RemovedVolume ? "volume" : "superficie"), "todas=" + Bit(PaintAll), "trajetoria=" + Bit(Path), "rapidos=" + Bit(Rapids));

    /// <summary>Lê o texto das preferências; o que faltar ou vier errado fica no padrão.</summary>
    public static LatheViewOptions Parse(string? text)
    {
        LatheViewOptions o = Default;
        foreach (string pair in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            o = pair.ToLowerInvariant() switch
            {
                "peca=corte" => o with { Part = LathePartDisplay.Section },
                "peca=inteira" => o with { Part = LathePartDisplay.Whole },
                "peca=transparente" => o with { Part = LathePartDisplay.Transparent },
                "pintar=superficie" => o with { RemovedVolume = false },
                "pintar=volume" => o with { RemovedVolume = true },
                "todas=0" => o with { PaintAll = false },
                "todas=1" => o with { PaintAll = true },
                "trajetoria=0" => o with { Path = false },
                "trajetoria=1" => o with { Path = true },
                "rapidos=0" => o with { Rapids = false },
                "rapidos=1" => o with { Rapids = true },
                _ => o,
            };
        }

        return o;
    }

    private static string Bit(bool value) => value ? "1" : "0";
}
