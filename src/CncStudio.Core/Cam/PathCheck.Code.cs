using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>
/// CONFERIDOR-01, PR 2: as mesmas perguntas para um programa aberto no Code. Ele não traz a peça pronta nem as medidas do porta e da
/// fixação: essas ficam "não conferido".
/// </summary>
public static partial class PathCheck
{
    /// <summary>
    /// Confere o programa inteiro na simulação dada (<paramref name="parts"/>, no começo; null = não deu para simular o material).
    /// <paramref name="toolOf"/>: a ferramenta do T no Setup ou no cabeçalho do programa; sem ela a descida a prumo não é conferida, porque
    /// não dá para saber se é uma broca. <paramref name="stockGiven"/> falso = a posição do bruto foi deduzida (<see cref="StockGiven"/>):
    /// o G00 no material só é grave se também andar abaixo de Z0; senão é aviso para conferir o bruto, e a descida a prumo fica sem conferir (ela pode ser fora da peça). Demora em programa grande: chamar fora da tela.
    /// <paramref name="rotary"/>: o centro do 4º eixo usado (<see cref="ProgramAnalysis.Rotary"/>). Com dúvida nele o G00 nunca sai "conferido"; com o
    /// centro suposto, o que bate depois do primeiro giro é aviso, porque a peça pode girar em outro lugar.
    /// </summary>
    public static PathReport Program(ToolPath path, MaterialSimulationParts? parts, Func<int, SetupTool?> toolOf, bool stockGiven = true, RotaryCenter? rotary = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(toolOf);
        bool lathe = path.Machine == MachineKind.Lathe;
        int firstTurn = lathe ? path.Moves.Count : Enumerable.Range(0, path.Moves.Count).FirstOrDefault(k => TurnedAt(path, k), path.Moves.Count);
        bool turned = firstTurn < path.Moves.Count;
        string? doubt = !turned ? null : rotary?.Doubt ?? (path.PartFrame is null ? "ninguém disse onde fica o centro do 4º eixo" : null);
        ProgramFixture? unsure = path.Fixtures.FirstOrDefault(f => f.Doubt is not null);
        if (unsure is not null)
        {
            string stop = $"depois do M00 da linha {unsure.StopLine}: {unsure.Doubt}";
            doubt = doubt is null ? stop : $"{doubt}; {stop}";
        }

        var answers = new List<PathAnswer>();
        PathAnswer? plunge = lathe ? null : new PathAnswer(PathQuestion.Plunge) { Unchecked = "Descida a prumo: não conferida (sem material simulado)" };
        if (parts is null || path.Moves.Count == 0)
        {
            answers.Add(new PathAnswer(PathQuestion.Rapid) { Unchecked = "G00 no material: não conferido (sem material simulado)" });
        }
        else
        {
            if (!lathe && TopOf(parts) is { } top)
            {
                plunge = stockGiven
                    ? PlungesOf(path, parts.Simulation, top, toolOf, cancel)
                    : new PathAnswer(PathQuestion.Plunge) { Unchecked = "Descida a prumo: não conferida (o programa não diz onde o bruto está; informe no Setup)" };
            }

            const int slice = 2000; // para poder cancelar no meio
            for (int k = parts.Simulation.CurrentMoveIndex; k < path.Moves.Count; k += slice)
            {
                cancel.ThrowIfCancellationRequested();
                parts.Simulation.RunToMove(k);
            }

            cancel.ThrowIfCancellationRequested();
            parts.Simulation.RunToEnd();
            // no torno Z0 é a face, e com a peça girada o topo é outro: abaixo dele não diz nada sobre o material
            HashSet<int> low = lathe ? [] : [.. path.Moves.Where((m, k) => m.IsRapid && Math.Min(m.Start.Z, m.End.Z) < -1e-6 && !MovedAt(path, k)).Select(m => m.LineNumber)];
            IMaterialSimulation done = parts.Simulation;
            int supposedFrom = rotary?.Source == RotaryCenterSource.Supposed ? firstTurn : int.MaxValue;
            // CODE-FIXACOES-01: depois de um M00 em que não se sabe como a peça ficou, a batida é só aviso
            int stopFrom = unsure?.FirstMove ?? int.MaxValue;
            HashSet<int> sure = [.. done.RapidCollisions.Where(m => m < supposedFrom && m < stopFrom).Select(done.RapidCollisionLine)];
            answers.Add(new PathAnswer(PathQuestion.Rapid)
            {
                Findings = [.. CamJobValidation.RapidLines(done).Order().Select(line =>
                    !sure.Contains(line) ? new PathFinding(unsure is not null ? CodeRapidStop : CodeRapidSupposed) { Line = line, Grave = false }
                    : stockGiven || low.Contains(line) ? new PathFinding(CodeRapid) { Line = line }
                    : new PathFinding(CodeRapidDeduced) { Line = line, Grave = false })],
                Unchecked = doubt is null ? null : $"G00 no material: não conferido ({doubt})",
            });
        }

        answers.Add(new PathAnswer(PathQuestion.Cut) { Unchecked = "Corte na peça pronta: não conferido (o programa não traz a peça)" });
        if (plunge is not null)
        {
            answers.Add(plunge);
            // no torno, suporte e aresta de trás têm conferência própria (CODE-TORNO-01)
            answers.Add(new PathAnswer(PathQuestion.Holder) { Unchecked = "Porta não conferido: o programa não traz as medidas dele" });
        }

        answers.Add(new PathAnswer(PathQuestion.Fixture) { Unchecked = "Fixação: não conferida (o programa não traz as medidas dela)" });
        if (turned)
        {
            answers.Add(new PathAnswer(PathQuestion.Rotary) { Unchecked = "Giro da peça: não conferido (mesa, fixação, porta e cabeçote não entram na simulação)" });
        }

        if (path.Fixtures.Count > 1)
        {
            answers.Add(new PathAnswer(PathQuestion.Rotary) { Unchecked = "Troca de fixação no M00: não conferida (morsa, calços, batente e o giro na mão)" });
        }

        return new PathReport(answers);
    }

    /// <summary>A ferramenta de cada T: a do Setup; sem ela, a do comentário do programa ("FERRAMENTA T1 TOPO D10", com ou sem o cabeçalho do Casillas). Null = tipo desconhecido.</summary>
    public static Func<int, SetupTool?> ToolsOf(MachiningSetup? setup, string programText)
    {
        var header = new Dictionary<int, SetupTool>();
        foreach (HandoffTool h in (programText ?? "").Split('\n').Select(l => CamHandoffProgram.ToolAt(l.Trim())).OfType<HandoffTool>())
        {
            if (h.Diameter > 0 && ProgramSetupHeader.FromHeader(h) is { } tool && tool.Validate() is null)
            {
                header.TryAdd(h.Number, tool);
            }
        }

        MachiningSetup? own = setup?.Clone(); // a conferência roda fora da tela
        return t => own?.ToolOf(t) ?? header.GetValueOrDefault(t);
    }

    /// <summary>A posição do bruto foi dada (pelo programa ou por quem preencheu o Setup), ou só deduzida do corte?</summary>
    public static bool StockGiven(MachiningSetup? own, MachineKind machine, string programText) =>
        ProgramStock.GivesPosition(programText, machine)
        || (own?.Stock is { } stock && stock.ToStock(machine) is not null && (stock.OverridesProgram == true || ProgramStock.Read(programText, machine, Bounds3.Empty) is null));

    internal const string CodeRapid = "G00 entra no material";
    internal const string PlungeWords = "a prumo em material cheio";
    internal const string CodeRapidDeduced = "G00 pode entrar no material: confira o bruto";
    internal const string CodeRapidSupposed = "G00 pode entrar no material: confira o centro do 4º eixo";

    internal const string CodeRapidStop = "G00 pode entrar no material: confira a posição da peça depois do M00";

    /// <summary>Descidas a prumo em material cheio, uma linha por uso da ferramenta (a mais funda, e quantas são). Broca e macho são feitos para isso.</summary>
    private static PathAnswer PlungesOf(ToolPath path, IMaterialSimulation simulation, MaterialTop top, Func<int, SetupTool?> toolOf, CancellationToken cancel)
    {
        IReadOnlyList<Move> moves = path.Moves;
        int[] changes = [.. path.ToolChanges.Select(c => c.MoveIndex).Order()];
        int use = 0;
        var worst = new SortedDictionary<int, (double Depth, int Count, Move Move)>();
        var unknown = new SortedSet<int>();
        bool rotated = false;
        for (int k = 0; k < moves.Count; k++)
        {
            while (use < changes.Length && changes[use] <= k)
            {
                use++;
            }

            Move m = moves[k];
            if (m.IsRapid || m.End.Z >= m.Start.Z - 1e-6 || Math.Abs(m.End.X - m.Start.X) > 1e-6 || Math.Abs(m.End.Y - m.Start.Y) > 1e-6)
            {
                continue;
            }

            if (toolOf(m.Tool) is not { } tool)
            {
                unknown.Add(m.Tool);
                continue;
            }

            if (tool.Kind is ToolKind.Drill or ToolKind.Tap)
            {
                continue;
            }

            if (MovedAt(path, k))
            {
                rotated = true; // a coluna de material é medida de cima, com a peça sem girar
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            simulation.RunToMove(k); // o material como está antes desta descida
            if (FullBelow(top, m, tool.ToProfile()) is { } depth)
            {
                worst[use] = worst.TryGetValue(use, out (double Depth, int Count, Move Move) w)
                    ? (Math.Max(depth, w.Depth), w.Count + 1, depth > w.Depth ? m : w.Move) : (depth, 1, m);
            }
        }

        return new PathAnswer(PathQuestion.Plunge)
        {
            Findings = [.. worst.Values.Select(w => new PathFinding(PlungeText(w.Depth, w.Count)) { Grave = false, Line = w.Move.LineNumber, Point = w.Move.End })],
            Unchecked = PlungeUnchecked(unknown.Count == 0 ? null : string.Join(", ", unknown.Select(t => "T" + t)) + ": o programa e o Setup não dizem o tipo da ferramenta", rotated ? path.HasPoses ? "da fixação 2 em diante" : "peça girada" : null),
        };
    }

    private static string PlungeText(double depth, int count) => $"Desce {Mm(depth)} mm {PlungeWords}{(count > 1 ? $" ({count} vezes)" : "")}";
}
