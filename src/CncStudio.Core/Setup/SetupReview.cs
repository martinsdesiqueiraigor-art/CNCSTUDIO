using System.Globalization;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Setup;

/// <summary>Nível de um item da conferência do setup.</summary>
public enum SetupCheckLevel
{
    Ok = 0,
    Warning = 1,
    Problem = 2,
}

/// <summary>Um item da faixa Conferência (texto curto em pt-BR).</summary>
public sealed record SetupCheck(SetupCheckLevel Level, string Text);

/// <summary>
/// SETUP-DESK-01 S5: conferência dimensional do bruto na fixação e do corte perto dela (faixa "Conferência" do Setup de
/// Usinagem). Usa as mesmas medidas que o desenho da simulação (<c>SceneMeshes</c>). É verificação simplificada, não garantia:
/// não vê o suporte da ferramenta nem a rotação da fixação.
/// </summary>
public static class SetupReview
{
    /// <summary>Folga mínima entre o corte e a frente da castanha (torno), mm. A mesma do CAM (TORNO-PERFIL-02).</summary>
    public const double JawClearance = 2;

    /// <summary>Diferença aceita entre a abertura da fixação e a medida do bruto, mm.</summary>
    public const double FitTolerance = 0.5;

    /// <summary>
    /// Comprimento preso nas castanhas do torno: o informado, senão a estimativa do desenho (18% da barra, entre 5 e 25 mm).
    /// </summary>
    public static double LatheGrip(SetupFixture chuck, double length)
    {
        ArgumentNullException.ThrowIfNull(chuck);
        return chuck.GripLength is > 0 and { } held
            ? Math.Min(held, Math.Max(1, length))
            : Math.Clamp(Math.Clamp(length, 1, 1e9) * 0.18, 5, 25);
    }

    /// <summary>Itens da conferência do bruto e da fixação, com os pontos de corte (fim e começo dos movimentos que não são rápidos).</summary>
    public static IReadOnlyList<SetupCheck> Check(SetupStock? stock, SetupFixture? fixture, IEnumerable<Move> moves, MachineKind machine)
    {
        ArgumentNullException.ThrowIfNull(moves);
        var cuts = new List<(Point3 P, int Line)>();
        foreach (Move m in moves)
        {
            if (!m.IsRapid)
            {
                cuts.Add((m.Start, m.LineNumber));
                cuts.Add((m.End, m.LineNumber));
            }
        }

        var list = new List<SetupCheck>();
        if (stock is null)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, "Sem bruto: a fixação não é conferida"));
            return list;
        }

        if (fixture is null)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, machine == MachineKind.Lathe ? "Sem placa: nada a conferir na fixação" : "Sem fixação: nada a conferir na fixação"));
        }
        else if (machine == MachineKind.Lathe)
        {
            Lathe(stock, fixture, cuts, list);
        }
        else if (fixture.Kind == SetupFixtureKind.Vise)
        {
            Vise(stock, fixture, cuts, list);
        }
        else if (fixture.Kind == SetupFixtureKind.ThreeJawChuck)
        {
            MillChuck(stock, fixture, cuts, list);
        }
        else
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, "Grampo: a posição da tira não é conferida"));
        }

        if (machine != MachineKind.Lathe && cuts.Count > 0)
        {
            // fresa: corte abaixo do fundo do bruto (furo passante, contorno) chega no apoio
            (Point3 low, int line) = cuts.MinBy(c => c.P.Z);
            double bottom = stock.Extent.Min.Z;
            if (low.Z < bottom - 0.01)
            {
                list.Add(new SetupCheck(SetupCheckLevel.Warning, $"Corte em Z{Mm(low.Z)} passa {Mm(bottom - low.Z)} mm do fundo do bruto (linha {line}): confira o apoio"));
            }
        }

        return list;
    }

    /// <summary>Medida que a castanha aperta: Ø do redondo/tubo, entre cantos do sextavado, maior lado do prisma.</summary>
    private static double GripSize(SetupStock s) => s.Kind switch
    {
        SetupStockKind.Hexagon => s.Width * 2 / Math.Sqrt(3),
        SetupStockKind.Prism => Math.Max(s.Width, s.Depth),
        _ => s.Diameter,
    };

    private static void ChuckFit(SetupStock stock, SetupFixture chuck, string what, List<SetupCheck> list)
    {
        double size = GripSize(stock), opening = chuck.JawOpening;
        string sizeText = stock.Kind == SetupStockKind.Prism ? Mm(size) : "Ø" + Mm(size);
        if (size > chuck.Width)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Problem, $"{what} {sizeText} maior que a placa Ø{Mm(chuck.Width)}"));
        }
        else if (opening < size - FitTolerance)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Problem, $"Castanhas fechadas em Ø{Mm(opening)}: {what.ToLowerInvariant()} {sizeText} não entra"));
        }
        else if (opening > size + FitTolerance)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, $"Castanhas abertas em Ø{Mm(opening)}, maior que {what.ToLowerInvariant()} {sizeText}: não prendem"));
        }
        else
        {
            list.Add(new SetupCheck(SetupCheckLevel.Ok, $"{what} {sizeText} cabe na placa Ø{Mm(chuck.Width)}"));
        }
    }

    private static void Lathe(SetupStock stock, SetupFixture chuck, List<(Point3 P, int Line)> cuts, List<SetupCheck> list)
    {
        if (chuck.Kind != SetupFixtureKind.ThreeJawChuck)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, "Fixação do torno não é placa: nada a conferir"));
            return;
        }

        ChuckFit(stock, chuck, "Barra", list);
        if (cuts.Count == 0)
        {
            return;
        }

        // a barra vai de Z (lado da placa) até Top (face); a castanha cobre de Z até Z + preso
        double length = stock.Top - stock.Z;
        double jawFront = stock.Z + LatheGrip(chuck, length);
        (Point3 low, int line) = cuts.MinBy(c => c.P.Z);
        double gap = low.Z - jawFront;
        string at = $"Corte em Z{Mm(low.Z)}";
        list.Add(gap >= JawClearance
            ? new SetupCheck(SetupCheckLevel.Ok, $"{at}: {Mm(gap)} mm da castanha")
            : gap >= 0
                ? new SetupCheck(SetupCheckLevel.Warning, $"{at}: só {Mm(gap)} mm da castanha (mínimo {Mm(JawClearance)}, linha {line})")
                : new SetupCheck(SetupCheckLevel.Problem, $"{at}: entra {Mm(-gap)} mm na castanha (linha {line})"));
    }

    private static void Vise(SetupStock stock, SetupFixture vise, List<(Point3 P, int Line)> cuts, List<SetupCheck> list)
    {
        // mesmas medidas do desenho da simulação: mordentes ao longo de X, abertura em Y centrada na morsa
        double jaw = Math.Min(vise.JawThickness, vise.Depth / 4);
        double jawTop = vise.Z + vise.Height + jaw;
        Bounds3 extent = stock.Extent;
        bool straight = Math.Abs(vise.Rotation % 180) < 1e-6;
        if (straight)
        {
            double sizeY = extent.SizeY, opening = vise.JawOpening;
            list.Add(opening < sizeY - FitTolerance
                ? new SetupCheck(SetupCheckLevel.Problem, $"Bruto (Y {Mm(sizeY)}) maior que a abertura {Mm(opening)}")
                : opening > sizeY + FitTolerance
                    ? new SetupCheck(SetupCheckLevel.Warning, $"Abertura {Mm(opening)} maior que o bruto (Y {Mm(sizeY)}): não prende")
                    : new SetupCheck(SetupCheckLevel.Ok, $"Bruto cabe na morsa (abertura {Mm(opening)})"));
        }
        else
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, "Morsa girada: a abertura não é conferida"));
        }

        double above = extent.Max.Z - jawTop;
        list.Add(above > 0
            ? new SetupCheck(SetupCheckLevel.Ok, $"Bruto {Mm(above)} mm acima do mordente")
            : new SetupCheck(SetupCheckLevel.Warning, $"Bruto não passa do mordente ({Mm(above)} mm)"));
        // fora da abertura (em Y) e abaixo do topo dos mordentes = bate no mordente
        double cy = vise.Y + vise.Depth / 2, half = vise.JawOpening / 2;
        CutAboveJaws(cuts, jawTop, straight ? p => Math.Abs(p.Y - cy) > half : null, list);
    }

    private static void MillChuck(SetupStock stock, SetupFixture chuck, List<(Point3 P, int Line)> cuts, List<SetupCheck> list)
    {
        ChuckFit(stock, chuck, "Bruto", list);
        Bounds3 extent = stock.Extent;
        double jawTop = stock.Z + Math.Min(chuck.JawThickness, stock.Height);
        double above = extent.Max.Z - jawTop;
        list.Add(above > 0
            ? new SetupCheck(SetupCheckLevel.Ok, $"Bruto {Mm(above)} mm acima das castanhas")
            : new SetupCheck(SetupCheckLevel.Warning, $"Bruto não passa das castanhas ({Mm(above)} mm)"));
        double cx = chuck.X + chuck.Width / 2, cy = chuck.Y + chuck.Depth / 2, r = chuck.JawOpening / 2;
        CutAboveJaws(cuts, jawTop, p => Math.Sqrt(((p.X - cx) * (p.X - cx)) + ((p.Y - cy) * (p.Y - cy))) > r, list);
    }

    /// <summary>
    /// Corte abaixo do topo dos mordentes: problema quando está fora da abertura ("outside"); dentro dela é a peça presa, normal.
    /// Sem "outside" (fixação girada) só diz o corte mais fundo.
    /// </summary>
    private static void CutAboveJaws(List<(Point3 P, int Line)> cuts, double jawTop, Func<Point3, bool>? outside, List<SetupCheck> list)
    {
        if (cuts.Count == 0)
        {
            return;
        }

        (Point3 low, int _) = cuts.MinBy(c => c.P.Z);
        if (low.Z >= jawTop)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Ok, $"Corte em Z{Mm(low.Z)}: {Mm(low.Z - jawTop)} mm acima do mordente"));
            return;
        }

        if (outside is null)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Warning, $"Corte em Z{Mm(low.Z)}: {Mm(jawTop - low.Z)} mm abaixo do topo do mordente"));
            return;
        }

        var hits = cuts.Where(c => c.P.Z < jawTop && outside(c.P)).ToList();
        if (hits.Count == 0)
        {
            list.Add(new SetupCheck(SetupCheckLevel.Ok, "Abaixo do mordente, o corte fica entre os mordentes"));
            return;
        }

        (Point3 hit, int line) = hits.MinBy(c => c.P.Z);
        list.Add(new SetupCheck(SetupCheckLevel.Problem, $"Corte em Z{Mm(hit.Z)} fora da abertura, {Mm(jawTop - hit.Z)} mm abaixo do mordente (linha {line})"));
    }

    private static string Mm(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));
}
