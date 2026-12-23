using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Scene;

/// <summary>
/// Trajetória de uma operação do Trabalho separada por papel (x, y, z em pares de pontos, como em <see cref="SceneLines"/>):
/// corte, entrada (descida em avanço) e rápido.
/// </summary>
public sealed record CamOperationPath(int Operation, float[] Cut, float[] Entry, float[] Rapid);

/// <summary>
/// CAM-VISTA3D-01: separa a trajetória do programa gerado por operação e por papel, para a vista 3D mostrar só a operação escolhida.
/// Só exibição: não mexe no programa.
/// </summary>
public static class CamOperationPaths
{
    /// <summary>Queda em Z menor que isto (mm) não conta como descida.</summary>
    private const double DescentTolerance = 1e-6;

    /// <summary>
    /// Linha (1 = primeira) onde começa cada operação: o comentário com o nome que o pós escreve, procurado em ordem. Operação cujo
    /// comentário não for achado fica de fora.
    /// </summary>
    public static IReadOnlyList<(int Index, int Line)> Starts(string program, IReadOnlyList<(int Index, string Name)> operations, bool siemens)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(operations);
        string[] lines = program.Split('\n');
        var starts = new List<(int Index, int Line)>();
        int from = 0;
        foreach ((int index, string name) in operations)
        {
            string clean = Clean(name);
            string target = siemens ? "; " + clean : "(" + clean + ")";
            int found = Array.FindIndex(lines, from, l => l.Trim() == target);
            if (found < 0)
            {
                continue;
            }

            starts.Add((index, found + 1));
            from = found + 1;
        }

        return starts;
    }

    /// <summary>Posição, em <paramref name="starts"/>, da operação dona da linha; -1 = antes da primeira.</summary>
    public static int SlotOf(IReadOnlyList<(int Index, int Line)> starts, int line)
    {
        ArgumentNullException.ThrowIfNull(starts);
        for (int s = starts.Count - 1; s >= 0; s--)
        {
            if (line >= starts[s].Line)
            {
                return s;
            }
        }

        return -1;
    }

    /// <summary>
    /// Trajetória de cada operação de <paramref name="starts"/>. Entrada é a descida em avanço (rampa, hélice, mergulho e a furação
    /// inteira). Nas operações de <paramref name="surfaces"/> (3D, texto no cilindro) o corte também sobe e desce: só a primeira
    /// descida depois de um rápido é entrada.
    /// </summary>
    public static IReadOnlyList<CamOperationPath> Split(ToolPath path, IReadOnlyList<(int Index, int Line)> starts, IReadOnlySet<int>? surfaces = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(starts);
        var slot = new int[path.Moves.Count];
        var entry = new bool[path.Moves.Count];
        int previous = -1;
        bool arriving = false;
        for (int i = 0; i < path.Moves.Count; i++)
        {
            Move move = path.Moves[i];
            int s = slot[i] = SlotOf(starts, move.LineNumber);
            if (move.IsRapid || s != previous)
            {
                arriving = true;
            }

            previous = s;
            if (move.IsRapid || s < 0)
            {
                continue;
            }

            bool descends = move.End.Z < move.Start.Z - DescentTolerance;
            entry[i] = descends && (arriving || surfaces?.Contains(starts[s].Index) != true);
            arriving &= descends;
        }

        (SceneLines feed, SceneLines rapid, _) = SceneLines.FromToolPath(path, partFrame: path.PartFrame);
        var cut = new List<float>[starts.Count];
        var down = new List<float>[starts.Count];
        var fast = new List<float>[starts.Count];
        for (int s = 0; s < starts.Count; s++)
        {
            (cut[s], down[s], fast[s]) = ([], [], []);
        }

        Share(feed, m => entry[m] ? down : cut);
        Share(rapid, _ => fast);
        return [.. starts.Select((st, s) => new CamOperationPath(st.Index, [.. cut[s]], [.. down[s]], [.. fast[s]]))];

        void Share(SceneLines lines, Func<int, List<float>[]> target)
        {
            float[] positions = lines.PositionArray;
            for (int k = 0; k < lines.SegmentCount; k++)
            {
                int move = lines.MoveOfSegment[k];
                if (slot[move] >= 0)
                {
                    target(move)[slot[move]].AddRange(positions.AsSpan(k * 6, 6));
                }
            }
        }
    }

    /// <summary>
    /// Corta os segmentos em traços de <paramref name="dash"/> mm com vão de <paramref name="gap"/> mm. O tracejado continua de um segmento
    /// para o seguinte quando eles se emendam.
    /// </summary>
    public static float[] Dashed(float[] positions, double dash, double gap)
    {
        ArgumentNullException.ThrowIfNull(positions);
        if (!(dash > 0) || !(gap > 0))
        {
            return positions;
        }

        double period = dash + gap, phase = 0;
        var result = new List<float>();
        for (int i = 0; i + 5 < positions.Length; i += 6)
        {
            if (i == 0 || positions[i] != positions[i - 3] || positions[i + 1] != positions[i - 2] || positions[i + 2] != positions[i - 1])
            {
                phase = 0;
            }

            double dx = positions[i + 3] - positions[i], dy = positions[i + 4] - positions[i + 1], dz = positions[i + 5] - positions[i + 2];
            double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length <= 0)
            {
                continue;
            }

            for (double at = -phase; at < length; at += period)
            {
                double a = Math.Max(at, 0), b = Math.Min(at + dash, length);
                if (b > a)
                {
                    Add(a / length);
                    Add(b / length);
                }
            }

            phase = (phase + length) % period;

            void Add(double t)
            {
                result.Add((float)(positions[i] + dx * t));
                result.Add((float)(positions[i + 1] + dy * t));
                result.Add((float)(positions[i + 2] + dz * t));
            }
        }

        return [.. result];
    }

    /// <summary>Mesma limpeza do comentário que os pós fazem com o nome da operação.</summary>
    private static string Clean(string text) => text.Replace('(', '[').Replace(')', ']').Replace(';', ',').Trim();
}
