using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Conferência do torno pela forma da ferramenta (CODE-TORNO-01). Linhas do programa (número da linha), sem repetir:
/// <see cref="Rapids"/> G00 que tira material; <see cref="BackEdge"/> a pastilha passou de uma superfície que a ponta já tinha usinado
/// (aresta de trás ou lado da pastilha); <see cref="Holder"/> o suporte encosta no material; <see cref="NoShape"/> ferramentas que
/// cortam fora do eixo sem forma cadastrada (cortam só pela ponta, sem estas conferências).
/// </summary>
public sealed record TurningCheckResult(IReadOnlyList<int> Rapids, IReadOnlyList<int> BackEdge, IReadOnlyList<int> Holder, IReadOnlyList<int> NoShape)
{
    public static readonly TurningCheckResult Empty = new([], [], [], []);

    /// <summary>Texto curto das linhas: "linhas 12, 40, 41…" (até 5).</summary>
    public static string Lines(IReadOnlyList<int> lines) =>
        (lines.Count == 1 ? "linha " : "linhas ") + string.Join(", ", lines.Take(5)) + (lines.Count > 5 ? "…" : "");

    /// <summary>Avisos para o console, na ordem: G00, aresta de trás, suporte, forma não conferida. Vazio = nada a avisar.</summary>
    public IReadOnlyList<string> Notes()
    {
        var list = new List<string>();
        if (Rapids.Count > 0)
        {
            list.Add($"G00 no material: {Rapids.Count} ({Lines(Rapids)})");
        }

        if (BackEdge.Count > 0)
        {
            list.Add($"Pastilha corta além do caminho da ponta (aresta de trás): {Lines(BackEdge)}");
        }

        if (Holder.Count > 0)
        {
            list.Add($"Suporte encosta no material: {Lines(Holder)}");
        }

        if (NoShape.Count > 0)
        {
            list.Add($"Forma não conferida (sem cadastro da ferramenta): T{string.Join(", T", NoShape)}");
        }

        return list;
    }
}

public static class TurningChecks
{
    /// <summary>Quanto a pastilha pode passar da superfície que a ponta deixou antes de avisar (mm).</summary>
    public const double BackEdgeTolerance = 0.1;

    /// <summary>Passo ao longo do movimento para conferir o suporte (mm).</summary>
    public const double HolderStep = 1;

    /// <summary>
    /// Simula duas vezes: só pela ponta (referência) e pela pastilha, movimento a movimento, conferindo o suporte no caminho.
    /// <paramref name="bar"/> cria uma barra nova (a mesma do simulador da tela).
    /// </summary>
    public static TurningCheckResult Run(IReadOnlyList<Move> moves, Func<TurningStock> bar, Func<int, double> diameterOf, Func<int, SetupTool?> toolOf)
    {
        Func<int, LatheToolShape.CutSpec> cutOf = t => LatheToolShape.CutOf(toolOf(t));
        TurningStock reference = bar();
        // CODE-BEDAME-RAIO-01: o bedame com raio corta pela pastilha também na referência (aresta de trás não vale para bedame)
        new TurningSimulator(reference, moves, diameterOf, cutOf,
            t => toolOf(t) is { Kind: ToolKind.PartExternal or ToolKind.PartInternal } p ? LatheToolShape.CuttingInsert(p) : null).RunToEnd();
        float[] refOuter = reference.Outer.ToArray(), refInner = reference.Inner.ToArray();

        TurningStock stock = bar();
        var sim = new TurningSimulator(stock, moves, diameterOf, cutOf, t => LatheToolShape.CuttingInsert(toolOf(t)));
        var flagged = new bool[stock.Slices];
        var backEdge = new SortedSet<int>();
        var holder = new SortedSet<int>();
        var noShape = new SortedSet<int>();
        var holders = new Dictionary<int, IReadOnlyList<LatheToolShape.HolderPart>?>();
        for (int m = 0; m < moves.Count; m++)
        {
            Move move = moves[m];
            SetupTool? tool = toolOf(move.Tool);
            if (!holders.TryGetValue(move.Tool, out IReadOnlyList<LatheToolShape.HolderPart>? parts))
            {
                // só no torneamento (suportes ISO); o corpo do bedame e do suporte de rosca é ilustrativo e daria aviso falso
                parts = tool is { Kind: ToolKind.TurnExternal or ToolKind.TurnInternal } && LatheToolShape.CuttingInsert(tool) is not null
                    ? LatheToolShape.Of(tool).Holders : null;
                holders[move.Tool] = parts;
            }

            if (tool is not { IsLathe: true } && !move.IsRapid && move.Tool > 0 && (Math.Abs(move.Start.X) > 1e-6 || Math.Abs(move.End.X) > 1e-6))
            {
                noShape.Add(move.Tool);
            }

            // suporte: anda o movimento aos pedaços de HolderStep mm (a pastilha corta primeiro) e confere o suporte na ponta
            bool hit = false, done = false;
            while (!done)
            {
                done = sim.AdvanceToward(m + 1, HolderStep);
                if (parts is not null && !hit && parts.Any(part => stock.Touches(sim.ToolPosition.Z, sim.ToolPosition.X, part)))
                {
                    hit = true;
                    holder.Add(move.LineNumber);
                }
            }

            for (int i = 0; i < stock.Slices; i++)
            {
                if (flagged[i])
                {
                    continue;
                }

                bool outerMachined = refOuter[i] < stock.InitialOuter - BackEdgeTolerance;
                bool innerMachined = refInner[i] > stock.InitialInner + BackEdgeTolerance;
                if ((outerMachined && stock.Outer[i] < refOuter[i] - BackEdgeTolerance && stock.Outer[i] > stock.Inner[i])
                    || (innerMachined && stock.Inner[i] > refInner[i] + BackEdgeTolerance && stock.Outer[i] > stock.Inner[i]))
                {
                    flagged[i] = true;
                    backEdge.Add(move.LineNumber);
                }
            }
        }

        return new TurningCheckResult([.. sim.RapidCollisions.Select(i => moves[i].LineNumber).Distinct()], [.. backEdge], [.. holder], [.. noShape]);
    }
}
