using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>CONFERIDOR-01: o programa lido de volta, os rápidos e as descidas a prumo na mesma simulação do programa inteiro.</summary>
public static partial class PathCheck
{
    /// <summary>Altura (mm) de material acima da ponta que conta como cheio: abaixo disso é raspa ou o passo da grade.</summary>
    private const double PlungeMinimum = 0.2;

    /// <summary>Quanto do disco da fresa precisa estar cheio.</summary>
    private const double PlungeFull = 0.9;

    /// <summary>O texto do programa é a trajetória calculada? Fora o eixo rotativo, que a primeira versão não compara.</summary>
    private static PathAnswer SameAsProgram(CamJob job, PathProgram program) => new(PathQuestion.Program)
    {
        Findings = program.Difference is { } difference ? [difference] : [],
        Unchecked = program.Difference is null && job.Operations.Any(o => o.Enabled && Turned(o)) ? "Programa igual à trajetória: não conferido (o ângulo da peça girada)" : null,
    };

    /// <summary>
    /// Simula o programa inteiro uma vez: as linhas dos G00 no material (null = não deu para simular) e as descidas a prumo em material
    /// cheio. Descida de furação não conta: a broca é feita para isso.
    /// </summary>
    private static (IReadOnlyList<int>? RapidLines, PathAnswer Plunge) Simulated(CamJob job, string text, PathProgram program, CamHandoff handoff, CancellationToken cancel)
    {
        var plunge = new PathAnswer(PathQuestion.Plunge);
        if (CamJobValidation.Simulate(text, program.Analysis) is not { Map: { } map } parts)
        {
            return (null, plunge with { Unchecked = "Descida a prumo: não conferida (sem material simulado)" });
        }

        Dictionary<int, HandoffTool> tools = handoff.Tools.GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First());
        var shapes = new Dictionary<int, ToolProfile>();
        var open = new List<int>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            CamOperationSpec s = job.Operations[i];
            if (!s.Enabled || s.Kind == JobOpKind.Drilling)
            {
                continue;
            }

            if (KnownShape(s, tools.GetValueOrDefault(s.Tool.Number)) is { } shape)
            {
                shapes[i] = shape;
            }
            else
            {
                open.Add(i);
            }
        }

        IReadOnlyList<Move> moves = program.Analysis.ToolPath.Moves;
        var worst = new Dictionary<int, (double Depth, int Count, Move Move)>();
        for (int k = 0; k < moves.Count; k++)
        {
            Move m = moves[k];
            if (m.IsRapid || m.End.Z >= m.Start.Z - 1e-6 || Math.Abs(m.End.X - m.Start.X) > 1e-6 || Math.Abs(m.End.Y - m.Start.Y) > 1e-6
                || program.OperationOf(m.LineNumber) is not { } op || !shapes.TryGetValue(op, out ToolProfile? profile))
            {
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            parts.Simulation.RunToMove(k); // o material como está antes desta descida
            if (FullBelow(map, m, profile) is { } depth)
            {
                worst[op] = worst.TryGetValue(op, out (double Depth, int Count, Move Move) w)
                    ? (Math.Max(depth, w.Depth), w.Count + 1, depth > w.Depth ? m : w.Move) : (depth, 1, m);
            }
        }

        parts.Simulation.RunToEnd();
        return (CamJobValidation.RapidLines(parts.Simulation), plunge with
        {
            Findings = [.. worst.OrderBy(w => w.Key).Select(w => FoundAt($"Desce {Mm(w.Value.Depth)} mm a prumo em material cheio{(w.Value.Count > 1 ? $" ({w.Value.Count} vezes)" : "")}",
                w.Key, w.Value.Move, w.Value.Move.End) with { Grave = false })],
            Unchecked = open.Count == 0 ? null : $"Descida a prumo: não conferida ({Ops(open)}: o armário não diz a forma da ferramenta)",
        });
    }

    /// <summary>Altura de material que a ponta atravessa nesta descida quando quase todo o disco dela está cheio; null = há por onde descer.</summary>
    private static double? FullBelow(HeightMap map, Move move, ToolProfile profile)
    {
        double lowest = double.PositiveInfinity;
        int full = 0, total = 0;
        double step = profile.Radius / 8;
        for (int a = -8; a <= 8; a++)
        {
            for (int b = -8; b <= 8; b++)
            {
                double dx = a * step, dy = b * step, d = Math.Sqrt((dx * dx) + (dy * dy));
                if (d > profile.Radius * 0.95)
                {
                    continue; // a borda cai em célula já cortada pela metade
                }

                total++;
                int c = (int)Math.Floor((move.End.X + dx - map.OriginX) / map.CellSize), r = (int)Math.Floor((move.End.Y + dy - map.OriginY) / map.CellSize);
                if (c < 0 || r < 0 || c >= map.Columns || r >= map.Rows || map.IsEmptyCell(c, r))
                {
                    continue; // fora do bruto
                }

                double above = Math.Min(map[c, r], move.Start.Z + profile.HeightAt(d)) - (move.End.Z + profile.HeightAt(d));
                if (above > PlungeMinimum)
                {
                    full++;
                    lowest = Math.Min(lowest, above);
                }
            }
        }

        return full >= total * PlungeFull ? lowest : null;
    }
}
