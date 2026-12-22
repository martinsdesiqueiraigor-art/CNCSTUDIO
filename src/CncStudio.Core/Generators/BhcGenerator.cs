namespace CncStudio.Core.Generators;

/// <summary>
/// Furação em círculo (BHC): 2 a 36 furos equidistantes num círculo, a partir de um ângulo inicial (de +X, anti-horário).
/// Sem picada usa G81, com picada (Q &gt; 0) usa G83. Macro B correspondente: <c>O9010</c>.
/// </summary>
public sealed class BhcGenerator : ProgramGenerator
{
    private static readonly IReadOnlyList<GeneratorParameter> Fields =
    [
        new("X", "Centro X", "mm", 0, -9999, 9999),
        new("Y", "Centro Y", "mm", 0, -9999, 9999),
        new("D", "Diâmetro do círculo", "mm", 40, 0.1, 9999, Hint: "Diâmetro, não raio."),
        new("N", "Número de furos", "", 6, 2, 36, IsInteger: true),
        new("A", "Ângulo do 1º furo", "graus", 0, -360, 360, Hint: "Medido de +X, anti-horário."),
        new("W", "Z inicial (topo do bruto)", "mm", 0, -500, 40, Hint: "Onde o bruto começa; a ferramenta desce daqui. Se o material vier maior, informe aqui."),
        new("Z", "Fundo", "mm", -12, -500, 50, Hint: "Negativo (abaixo do zero da peça)."),
        new("R", "Folga acima do bruto", "mm", 2, 0.1, 100, Hint: "O ciclo recua a Z inicial + esta folga."),
        new("Q", "Picada (0 = sem)", "mm", 3, 0, 100, Hint: "0 usa G81; maior que 0 usa G83."),
        new("F", "Avanço", "mm/min", 90, 1, 10000),
        new("S", "Rotação", "rpm", 1100, 1, 30000),
        new("T", "Ferramenta (T)", "", 1, 1, 99, IsInteger: true, Hint: "Broca, com corretor H igual ao T."),
    ];

    public override string Id => "bhc";

    public override string Title => "Furação em círculo";

    public override string Description => "Furos equidistantes num círculo (BHC), com G81 ou G83.";

    public override IReadOnlyList<GeneratorParameter> Parameters => Fields;

    protected override IEnumerable<string> ValidateRules(IReadOnlyDictionary<string, double> v)
    {
        if (v["Z"] >= v["W"])
        {
            yield return "Fundo: precisa ficar abaixo do Z inicial.";
        }

        if (v["Q"] > 0 && v["Q"] > v["W"] - v["Z"])
        {
            yield return "Picada: não pode ser maior que a profundidade.";
        }
    }

    protected override string Build(IReadOnlyDictionary<string, double> v, GeneratorOutput output, GeneratorControl control)
    {
        int count = (int)Math.Round(v["N"]);
        bool peck = v["Q"] > 0;
        ProgramWriter nc = ProgramWriter.For(control);
        nc.Header("BHC - FURACAO EM CIRCULO", 1010, (int)Math.Round(v["T"]), v["S"], $"BROCA - {count} FUROS");

        if (output == GeneratorOutput.MacroCall && control == GeneratorControl.Siemens)
        {
            return SiemensParametric("BHC - FURACAO EM CIRCULO", "01_BHC_R.mpf", v, $"BROCA - {count} FUROS");
        }

        if (output == GeneratorOutput.MacroCall)
        {
            List<(char, double)> words =
            [
                ('X', v["X"]), ('Y', v["Y"]), ('D', v["D"]), ('H', count), ('A', v["A"]), ('Z', v["Z"]), ('R', v["W"] + v["R"]),
            ];
            if (peck)
            {
                words.Add(('Q', v["Q"]));
            }

            words.Add(('F', v["F"]));
            return MacroProgram(nc, 9010, "01_BHC_macro.nc", [.. words]);
        }

        double radius = v["D"] / 2;
        List<(double X, double Y)> holes = [];
        for (int i = 0; i < count; i++)
        {
            double angle = (v["A"] + i * 360.0 / count) * Math.PI / 180;
            holes.Add((v["X"] + radius * Math.Cos(angle), v["Y"] + radius * Math.Sin(angle)));
        }

        nc.Drill(holes, v["W"], v["R"], v["Z"], v["Q"], v["F"]);
        return Finish(nc);
    }
}
