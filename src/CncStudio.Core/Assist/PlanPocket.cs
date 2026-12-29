using CncStudio.Core.Cam;

namespace CncStudio.Core.Assist;

/// <summary>Um passo do bolsão adaptativo: a ferramenta do armário, os níveis e os parâmetros já testados no gerador do CAM.</summary>
internal sealed record PocketStep(BankTool Tool, CamLevels Levels, PocketParams Params);

/// <summary>
/// ASSIST-STEP-01 S3: bolsão que o caminho em anéis não faz (canto de raio pequeno, canal). Usa o desbaste adaptativo do CAM com uma ou
/// duas fresas: a maior que cabe desbasta e a maior que entra nos cantos limpa só o resto (Igor, 22/12). Cada passo é gerado aqui antes
/// de entrar no plano; o resto é gerado sobre a simulação do desbaste, como o CAM faz.
/// </summary>
internal static class PlanPocket
{
    /// <summary>Largura de corte sugerida, em parte do Ø (Igor, 22/12). Aparece no plano e o usuário troca no Trabalho.</summary>
    public const double LoadFactor = 0.15;

    /// <summary>Resto mais fino que isto (mm) não justifica a segunda fresa. O mesmo valor do trabalho da peça-teste F1.</summary>
    public const double RestThin = 0.2;

    /// <summary>Folga (mm) na comparação do raio da fresa com o do canto: o raio vem da malha.</summary>
    public const double CornerSlack = 0.05;

    /// <summary>Acima disto o plano não sugere fresa para bolsão (o mesmo limite dos anéis).</summary>
    public const double MaxDiameter = 20;

    /// <summary>Quina com giro maior que isto é canto vivo: nenhuma fresa faz, então não limita a escolha.</summary>
    private const double SharpTurn = Math.PI / 4;

    /// <summary>Começo da mensagem do CAM quando o desbaste já limpou tudo: a segunda fresa não entra.</summary>
    private const string NothingLeft = "Desbaste de resto: nada a cortar";

    public static PocketParams Params(double diameter, bool rest) => new(60, 0, Math.Min(2, diameter / 2))
    {
        Strategy = PocketStrategy.Adaptive, Entry = PocketEntry.Helix, HelixDiameter = Math.Round(diameter * 1.25, 2), HelixPitch = Math.Round(diameter * 0.1, 2),
        OptimalLoad = Math.Round(diameter * LoadFactor, 2), Rest = rest, RestThin = rest ? RestThin : 0,
    };

    /// <summary>
    /// Menor raio de canto que a fresa encontra por dentro do bolsão (e nas reentrâncias das ilhas); null sem canto arredondado. O contorno
    /// do STEP vem em facetas: o raio é o do círculo por três vértices seguidos.
    /// </summary>
    public static double? CornerRadius(Contour boundary, IReadOnlyList<Contour> islands)
    {
        double best = double.PositiveInfinity;
        // no sentido em que o material a cortar fica à esquerda, canto apertado para a fresa é o que vira à esquerda
        foreach (Contour c in islands.Select(i => i.IsCounterClockwise ? i.Reversed() : i).Prepend(boundary.IsCounterClockwise ? boundary : boundary.Reversed()))
        {
            IReadOnlyList<Segment2> s = c.Segments;
            for (int i = 0; i < s.Count; i++)
            {
                if (s[i].IsArc)
                {
                    if (s[i].Ccw)
                    {
                        best = Math.Min(best, s[i].Radius);
                    }

                    continue;
                }

                Segment2 next = s[(i + 1) % s.Count];
                if (next.IsArc)
                {
                    continue;
                }

                Point2 a = s[i].End - s[i].Start, b = next.End - next.Start;
                double cross = a.Cross(b);
                double turn = Math.Atan2(cross, a.Dot(b));
                if (turn > 1e-4 && turn < SharpTurn)
                {
                    best = Math.Min(best, a.Length * b.Length * s[i].Start.DistanceTo(next.End) / (2 * cross));
                }
            }
        }

        return double.IsPositiveInfinity(best) ? null : best;
    }

    /// <summary>O contorno tem canto vivo por dentro: nenhuma fresa faz, e sobra o raio dela.</summary>
    public static bool HasSharpCorner(Contour boundary)
    {
        IReadOnlyList<Segment2> s = (boundary.IsCounterClockwise ? boundary : boundary.Reversed()).Segments;
        return Enumerable.Range(0, s.Count).Any(i => s[i].EndTangent is var a && s[(i + 1) % s.Count].StartTangent is var b && Math.Atan2(a.Cross(b), a.Dot(b)) >= SharpTurn);
    }

    /// <summary>
    /// Passos do bolsão (um ou dois), ou vazio se nenhuma fresa serve. <paramref name="mills"/>: só as que alcançam o fundo.
    /// </summary>
    public static IReadOnlyList<PocketStep> Choose(PlanInput input, CamOperationSpec pocket, IReadOnlyList<Contour> islands, IReadOnlyList<BankTool> mills,
        Func<BankTool, CamTool> toolOf, Func<double, CamTool, CamLevels> levelsFor)
    {
        Contour boundary = input.Contours[pocket.ContourIndex];
        double depth = -pocket.Levels.BottomZ;
        double? corner = CornerRadius(boundary, islands);
        List<BankTool> bySize = [.. mills.Where(t => t.Diameter <= MaxDiameter + 1e-9).OrderByDescending(t => t.Diameter).ThenBy(t => t.Number).DistinctBy(t => t.Diameter)];

        PocketStep Step(BankTool t, bool rest) => new(t, levelsFor(depth, toolOf(t)), Params(t.Diameter!.Value, rest));
        CamOperationSpec Spec(PocketStep s, int number) => pocket with { Tool = toolOf(s.Tool) with { Number = number, F = s.Tool.Number }, Levels = s.Levels, PocketParams = s.Params };
        var tried = new Dictionary<int, bool>();
        bool Clears(BankTool t)
        {
            if (!tried.TryGetValue(t.Number, out bool ok))
            {
                PocketStep s = Step(t, rest: false);
                tried[t.Number] = ok = (islands.Count > 0 ? CamOperations.PocketWithIslands(boundary, islands, toolOf(t), s.Levels, s.Params)
                    : CamOperations.Pocket(boundary, toolOf(t), s.Levels, s.Params)).Ok;
            }

            return ok;
        }

        foreach (BankTool finisher in bySize.Where(t => corner is not { } r || t.Diameter / 2 <= r + CornerSlack))
        {
            if (bySize.Where(t => t.Diameter > finisher.Diameter + 1e-9).FirstOrDefault(Clears) is { } rougher)
            {
                PocketStep rough = Step(rougher, rest: false), rest = Step(finisher, rest: true);
                OperationResult? cleaned = RestResult(input, boundary, Spec(rough, 1), Spec(rest, 2));
                if (cleaned is { Ok: true })
                {
                    return [rough, rest];
                }

                if (cleaned?.Error?.StartsWith(NothingLeft, StringComparison.Ordinal) == true)
                {
                    return [rough];
                }
            }

            if (Clears(finisher))
            {
                return [Step(finisher, rest: false)];
            }
        }

        return [];
    }

    /// <summary>Gera o resto sobre o bruto (um bloco em volta do bolsão) já desbastado, como o CAM gera em ordem.</summary>
    private static OperationResult? RestResult(PlanInput input, Contour boundary, CamOperationSpec rough, CamOperationSpec rest)
    {
        (double x0, double y0, double x1, double y1) = boundary.BoundsXY();
        const double margin = 2;
        var job = new CamJob
        {
            ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy,
            Stock = new JobStock(x0 - margin, y0 - margin, x1 - x0 + (2 * margin), y1 - y0 + (2 * margin), Math.Max(input.Thickness, -rough.Levels.BottomZ)),
        };
        job.Contours.AddRange(input.Contours);
        job.Operations.AddRange([rough, rest]);
        var bank = new ToolBank("assist", "Assist", ToolBankMachine.Mill) { Tools = [.. input.Tools] };
        IReadOnlyList<JobOpResult> items = CamJobBuilder.Build(job, null, bank).Items;
        return items.Count == 2 ? items[1].Result : null;
    }
}
