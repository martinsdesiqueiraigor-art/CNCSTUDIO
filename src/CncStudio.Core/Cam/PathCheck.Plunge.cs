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
        if (CamJobValidation.Simulate(text, program.Analysis) is not { } parts || TopOf(parts) is not { } top)
        {
            return (null, plunge with { Unchecked = "Descida a prumo: não conferida (sem material simulado)" });
        }

        Dictionary<int, HandoffTool> tools = handoff.Tools.GroupBy(t => t.Number).ToDictionary(g => g.Key, g => g.First());
        var shapes = new Dictionary<int, ToolProfile>();
        var open = new List<int>();
        var turned = new List<int>();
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

            if (TurnedAt(program.Analysis.ToolPath, k))
            {
                turned.Add(op); // a coluna de material é medida de cima, com a peça sem girar
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            parts.Simulation.RunToMove(k); // o material como está antes desta descida
            // CAM-DESBASTE-ENTRADAS-01: até o limite digitado na operação, descer a prumo é uma escolha
            if (FullBelow(top, m, profile) is { } depth && !(PlungeLimit(job, op) is { } limit && depth <= limit + 0.01))
            {
                worst[op] = worst.TryGetValue(op, out (double Depth, int Count, Move Move) w)
                    ? (Math.Max(depth, w.Depth), w.Count + 1, depth > w.Depth ? m : w.Move) : (depth, 1, m);
            }
        }

        parts.Simulation.RunToEnd();
        return (program.Analysis.Rotary.Doubt is null ? CamJobValidation.RapidLines(parts.Simulation) : null, plunge with
        {
            Findings = [.. worst.OrderBy(w => w.Key).Select(w => FoundAt(PlungeText(w.Value.Depth, w.Value.Count), w.Key, w.Value.Move, w.Value.Move.End) with { Grave = false, Detail = OverLimit(job, w.Key) })],
            Unchecked = PlungeUnchecked(open.Count == 0 ? null : Ops(open) + ": o armário não diz a forma da ferramenta", turned.Count == 0 ? null : Ops(turned) + ": peça girada"),
        });
    }

    private static string? PlungeUnchecked(params string?[] reasons) =>
        reasons.All(r => r is null) ? null : $"Descida a prumo: não conferida ({string.Join("; ", reasons.OfType<string>())})";

    /// <summary>O movimento começa ou termina com a peça girada.</summary>
    private static bool TurnedAt(ToolPath path, int move) => path.RotaryAt(move).IsRotated || path.RotaryAtStart(move).IsRotated;

    /// <summary>A peça está em outra posição que a do começo: girada na mesa ou virada num M00.</summary>
    private static bool MovedAt(ToolPath path, int move) => TurnedAt(path, move) || path.PoseAt(move) is not null;

    /// <summary>O material visto de cima agora, na grade de alturas ou em voxels: célula, folga da medida e topo em X, Y (null = sem material).</summary>
    private sealed record MaterialTop(double Minimum, Func<double, double, double?> At);

    private static MaterialTop? TopOf(MaterialSimulationParts parts)
    {
        if (parts.Map is { } map)
        {
            return new MaterialTop(PlungeMinimum, (x, y) =>
            {
                int c = (int)Math.Floor((x - map.OriginX) / map.CellSize), r = (int)Math.Floor((y - map.OriginY) / map.CellSize);
                return c < 0 || r < 0 || c >= map.Columns || r >= map.Rows || map.IsEmptyCell(c, r) ? null : map[c, r];
            });
        }

        // em voxels o fundo já cortado pode ficar até uma célula acima do real: menos que isso não conta como material
        return parts.Voxels is not { } v ? null : new MaterialTop(Math.Max(PlungeMinimum, v.VoxelSize), (x, y) =>
        {
            int c = (int)Math.Floor((x - v.OriginX) / v.VoxelSize), r = (int)Math.Floor((y - v.OriginY) / v.VoxelSize);
            return c < 0 || r < 0 || c >= v.Nx || r >= v.Ny ? null : v.TopOf(c, r);
        });
    }

    private static double? PlungeLimit(CamJob job, int operation) => job.Operations[operation].Surface3D is { PlungeLimit: > 0 and var limit, Rest: null } ? limit : null;

    private static string? OverLimit(CamJob job, int operation) =>
        PlungeLimit(job, operation) is { } limit ? $"passa do limite de {Mm(limit)} mm da operação: faça outro desbaste antes" : null;

    /// <summary>Altura de material que a ponta atravessa nesta descida quando quase todo o disco dela está cheio; null = há por onde descer.</summary>
    private static double? FullBelow(MaterialTop material, Move move, ToolProfile profile)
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
                if (material.At(move.End.X + dx, move.End.Y + dy) is not { } top)
                {
                    continue; // fora do bruto ou já vazado
                }

                double above = Math.Min(top, move.Start.Z + profile.HeightAt(d)) - (move.End.Z + profile.HeightAt(d));
                if (above > material.Minimum)
                {
                    full++;
                    lowest = Math.Min(lowest, above);
                }
            }
        }

        return full >= total * PlungeFull ? lowest : null;
    }
}
