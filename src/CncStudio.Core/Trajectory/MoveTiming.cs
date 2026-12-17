using CncStudio.Core.Execution;

namespace CncStudio.Core.Trajectory;

/// <summary>Onde a ferramenta está num instante do programa: movimento em andamento e quanto dele já foi feito (0 a 1).</summary>
public readonly record struct TimedPose(int MoveIndex, double Fraction);

/// <summary>
/// SIM-FLUIDO-01: relógio da simulação pelo tempo de máquina. Cada movimento dura o que a máquina levaria
/// (mesma regra do tempo estimado: rápido pela velocidade de rápido, corte pelo avanço, G04 conta), então um
/// movimento de 0,5 mm passa muito mais depressa que um de 200 mm.
/// </summary>
public sealed class MoveTiming
{
    /// <summary>
    /// Avanço usado só para dar tempo a um corte sem F (mm/min). O tempo estimado não conta esses movimentos
    /// (o executor já avisou); aqui eles precisam de alguma duração para aparecer no play.
    /// </summary>
    public const double FeedWithoutF = 1000;

    private readonly double[] _start;
    private readonly double[] _duration;

    private MoveTiming(double[] start, double[] duration, double total)
    {
        _start = start;
        _duration = duration;
        Total = total;
    }

    /// <summary>Tempo total do programa (s), esperas incluídas.</summary>
    public double Total { get; }

    /// <summary>Quantidade de movimentos.</summary>
    public int Count => _duration.Length;

    /// <param name="rapidRate">Velocidade de rápido (mm/min), a mesma do tempo estimado.</param>
    public static MoveTiming Build(ToolPath path, double rapidRate)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(rapidRate > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(rapidRate), "A velocidade de rápido deve ser maior que zero.");
        }

        IReadOnlyList<Move> moves = path.Moves;
        var dwellBefore = new double[moves.Count + 1];
        foreach (ProgramDwell dwell in path.Dwells)
        {
            dwellBefore[Math.Clamp(dwell.MoveIndex, 0, moves.Count)] += Math.Max(0, dwell.Seconds);
        }

        var start = new double[moves.Count];
        var duration = new double[moves.Count];
        double t = 0;
        for (int i = 0; i < moves.Count; i++)
        {
            t += dwellBefore[i];
            Move move = moves[i];
            double rate = move.IsRapid ? rapidRate : move.Feed > 0 ? move.Feed : FeedWithoutF;
            start[i] = t;
            duration[i] = move.Length / rate * 60;
            t += duration[i];
        }

        t += dwellBefore[moves.Count];
        return new MoveTiming(start, duration, t);
    }

    /// <summary>Instante (s) em que o movimento começa; <see cref="Count"/> ou mais = fim do programa.</summary>
    public double StartOf(int moveIndex) =>
        moveIndex <= 0 ? 0 : moveIndex >= Count ? Total : _start[moveIndex];

    /// <summary>Instante (s) em que o movimento termina.</summary>
    public double EndOf(int moveIndex) =>
        moveIndex < 0 ? 0 : moveIndex >= Count ? Total : _start[moveIndex] + _duration[moveIndex];

    /// <summary>
    /// Movimento em andamento no instante "seconds" e quanto dele já foi feito. Numa espera (G04) a ferramenta
    /// fica no fim do movimento anterior. Do fim em diante: último movimento, completo.
    /// </summary>
    public TimedPose At(double seconds)
    {
        if (Count == 0)
        {
            return new TimedPose(0, 1);
        }

        if (seconds >= Total)
        {
            return new TimedPose(Count - 1, 1);
        }

        // Último movimento que começou até "seconds"
        int lo = 0, hi = Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (_start[mid] <= seconds)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        double d = _duration[lo];
        double fraction = d > 0 ? Math.Clamp((seconds - _start[lo]) / d, 0, 1) : 1;
        return new TimedPose(lo, fraction);
    }
}
