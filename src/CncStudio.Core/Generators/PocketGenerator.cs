namespace CncStudio.Core.Generators;

/// <summary>
/// Bolsão retangular: passes em Z e varredura em zigue-zague com fresa de topo. O sobremetal <c>U</c> fica nas paredes e
/// não há passe de acabamento. Entrada vertical (fresa com corte ao centro). Macro B correspondente: <c>O9011</c>.
/// </summary>
public sealed class PocketGenerator : ProgramGenerator
{
    private static readonly IReadOnlyList<GeneratorParameter> Fields =
    [
        new("X", "Centro X", "mm", 0, -9999, 9999),
        new("Y", "Centro Y", "mm", 0, -9999, 9999),
        new("I", "Comprimento (X)", "mm", 30, 0.1, 9999),
        new("J", "Largura (Y)", "mm", 20, 0.1, 9999),
        new("W", "Z inicial (topo do bruto)", "mm", 0, -500, 40, Hint: "Onde o bruto começa; a ferramenta desce daqui. Se o material vier maior, informe aqui."),
        new("Z", "Profundidade", "mm", -4, -500, 50, Hint: "Negativa (abaixo do topo da peça)."),
        new("Q", "Passe em Z", "mm", 1, 0.01, 100),
        new("D", "Diâmetro da fresa", "mm", 10, 0.1, 500, Hint: "Precisa ter corte ao centro (entrada vertical)."),
        new("U", "Sobremetal nas paredes", "mm", 0.2, 0.01, 50, Hint: "Fica nas paredes; não há passe de acabamento."),
        new("F", "Avanço", "mm/min", 100, 1, 10000),
        new("S", "Rotação", "rpm", 1800, 1, 30000),
        new("T", "Ferramenta (T)", "", 1, 1, 99, IsInteger: true, Hint: "Fresa de topo, com corretor H igual ao T."),
    ];

    public override string Id => "pocket";

    public override string Title => "Bolsão retangular";

    public override string Description => "Bolsão retangular por camadas, varredura em zigue-zague.";

    public override IReadOnlyList<GeneratorParameter> Parameters => Fields;

    protected override IEnumerable<string> ValidateRules(IReadOnlyDictionary<string, double> v)
    {
        if (v["Z"] >= v["W"])
        {
            yield return "Profundidade: precisa ficar abaixo do Z inicial.";
        }

        double min = v["D"] + 2 * v["U"];
        if (v["I"] <= min)
        {
            yield return $"Comprimento: precisa ser maior que a fresa mais o sobremetal ({Fmt(min)} mm).";
        }

        if (v["J"] <= min)
        {
            yield return $"Largura: precisa ser maior que a fresa mais o sobremetal ({Fmt(min)} mm).";
        }
    }

    protected override string Build(IReadOnlyDictionary<string, double> v, GeneratorOutput output, GeneratorControl control)
    {
        ProgramWriter nc = ProgramWriter.For(control);
        nc.Header("BOLSAO RETANGULAR", 1011, (int)Math.Round(v["T"]), v["S"], $"FRESA DE TOPO D{Whole(v["D"])}");

        if (output == GeneratorOutput.MacroCall && control == GeneratorControl.Siemens)
        {
            return SiemensParametric("BOLSAO RETANGULAR", "02_BOLSAO_RETANGULAR_R.mpf", v, $"FRESA DE TOPO D{Whole(v["D"])}");
        }

        if (output == GeneratorOutput.MacroCall)
        {
            return MacroProgram(nc, 9011, "02_BOLSAO_RETANGULAR_macro.nc",
                ('X', v["X"]), ('Y', v["Y"]), ('I', v["I"]), ('J', v["J"]), ('W', v["W"]), ('Z', v["Z"]), ('Q', v["Q"]),
                ('D', v["D"]), ('U', v["U"]), ('F', v["F"]), ('S', v["S"]));
        }

        // Mesma varredura da macro O9011: linhas espaçadas de meio diâmetro, a última encostada no limite
        double xLeft = v["X"] - v["I"] / 2 + v["D"] / 2 + v["U"], xRight = v["X"] + v["I"] / 2 - v["D"] / 2 - v["U"];
        double yLow = v["Y"] - v["J"] / 2 + v["D"] / 2 + v["U"], yHigh = v["Y"] + v["J"] / 2 - v["D"] / 2 - v["U"];
        double step = v["D"] * 0.5;
        int rows = (int)Math.Ceiling((yHigh - yLow) / step - 1e-9);

        nc.Line("G00", ('Z', Math.Max(5, v["W"] + 5)));
        nc.Line("G00", ('X', xLeft), ('Y', yLow));
        double z = v["W"];
        while (z > v["Z"] + 1e-9)
        {
            z = Math.Max(z - v["Q"], v["Z"]);
            nc.Line("G01", ('Z', z), ('F', v["F"]));
            bool toRight = true;
            for (int row = 0; row <= rows; row++)
            {
                double y = Math.Min(yLow + row * step, yHigh);
                nc.Line("G01", ('Y', y), ('F', v["F"]));
                nc.Line("G01", ('X', toRight ? xRight : xLeft), ('F', v["F"]));
                toRight = !toRight;
            }

            nc.Line("G01", ('X', xLeft), ('Y', yLow), ('F', v["F"]));
        }

        nc.Line("G00", ('Z', Math.Max(5, v["W"] + 5)));
        return Finish(nc);
    }
}
