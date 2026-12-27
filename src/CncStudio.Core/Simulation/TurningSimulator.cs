using CncStudio.Core.Scene;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Percorre a trajetória do torno removendo material da <see cref="TurningStock"/>.
/// Mesmo funcionamento da simulação da fresa (por distância, por linha ou até um movimento).
/// </summary>
public sealed class TurningSimulator : IMaterialSimulation
{
    private readonly TurningStock _stock;
    private readonly IReadOnlyList<Move> _moves;
    private readonly Func<int, double> _diameterOf;
    private readonly Func<int, LatheToolShape.CutSpec>? _cutOf;
    private readonly Func<int, IReadOnlyList<(double X, double Z)>?>? _insertOf;
    private readonly List<Point3> _polyline = [];
    private readonly List<int> _rapidCollisions = [];
    private int _moveIndex;
    private int _pieceIndex;
    private double _distanceInPiece;

    public TurningSimulator(TurningStock stock, IReadOnlyList<Move> moves, Func<int, double> diameterOfTool,
        Func<int, LatheToolShape.CutSpec>? cutOfTool = null, Func<int, IReadOnlyList<(double X, double Z)>?>? insertOfTool = null)
    {
        _cutOf = cutOfTool;
        _insertOf = insertOfTool;
        _stock = stock;
        _moves = moves;
        _diameterOf = diameterOfTool;
        Reset();
    }

    // Pontos de retorno (ver MaterialSimulator): o perfil no início de alguns movimentos
    private sealed record Checkpoint(TurningStock.Snapshot Profile, double Travelled, int[] RapidCollisions, Point3 ToolPosition);

    // SIM-FLUIDO-01: quantos pontos de retorno cabem em {CheckpointBudgetBytes} (pelo menos 16, como antes; até 128
    // quando cada cópia é pequena). Mais pontos = voltar e saltar refazem menos movimentos.
    private const int MinCheckpoints = 16;
    private const int MaxCheckpointsCap = 128;
    private const long CheckpointBudgetBytes = 24L * 1024 * 1024;
    private int? _maxCheckpoints;

    private int MaxCheckpoints => _maxCheckpoints ??=
        (int)Math.Clamp(CheckpointBudgetBytes / Math.Max(1, (long)_stock.Slices * 48), MinCheckpoints, MaxCheckpointsCap);
    private readonly SortedList<int, Checkpoint> _checkpoints = [];

    private int CheckpointStride => Math.Max(1, (_moves.Count + MaxCheckpoints - 1) / MaxCheckpoints);

    private void TakeCheckpoint()
    {
        if (_moveIndex > 0 && (_moveIndex % CheckpointStride == 0 || _moveIndex == _moves.Count) && !_checkpoints.ContainsKey(_moveIndex))
        {
            _checkpoints[_moveIndex] = new Checkpoint(_stock.TakeSnapshot(), Travelled, [.. _rapidCollisions], ToolPosition);
        }
    }

    /// <summary>
    /// SIM-FLUIDO-01: indo para a frente, pula para o ponto de retorno mais adiantado que não passa do alvo
    /// (o fim do programa também é um). Assim "ir ao fim" depois da primeira vez é só copiar o material.
    /// </summary>
    private void JumpForward(int moveIndex)
    {
        Checkpoint? best = null;
        int bestIndex = 0;
        foreach ((int index, Checkpoint checkpoint) in _checkpoints)
        {
            if (index > _moveIndex && index <= moveIndex)
            {
                best = checkpoint;
                bestIndex = index;
            }
        }

        if (best is null)
        {
            return;
        }

        _stock.Restore(best.Profile);
        _moveIndex = bestIndex;
        Travelled = best.Travelled;
        _rapidCollisions.Clear();
        _rapidCollisions.AddRange(best.RapidCollisions);
        ToolPosition = best.ToolPosition;
        Load();
    }

    private void RewindFor(int moveIndex)
    {
        Checkpoint? best = null;
        int bestIndex = 0;
        foreach ((int index, Checkpoint checkpoint) in _checkpoints)
        {
            if (index <= moveIndex)
            {
                best = checkpoint;
                bestIndex = index;
            }
        }

        if (best is null)
        {
            Reset();
            return;
        }

        _stock.Restore(best.Profile);
        _moveIndex = bestIndex;
        Travelled = best.Travelled;
        _rapidCollisions.Clear();
        _rapidCollisions.AddRange(best.RapidCollisions);
        ToolPosition = best.ToolPosition;
        Load();
    }

    public TurningStock Stock => _stock;
    public int CurrentMoveIndex => _moveIndex;
    public bool IsFinished => _moveIndex >= _moves.Count;
    public Point3 ToolPosition { get; private set; }
    public Move? CurrentMove => _moves.Count == 0 ? null : _moves[Math.Min(_moveIndex, _moves.Count - 1)];
    public int CurrentTool => CurrentMove?.Tool ?? 0;
    public double CurrentToolDiameter => _diameterOf(CurrentTool);
    public int CurrentLineNumber => CurrentMove?.LineNumber ?? 0;
    public double Travelled { get; private set; }
    public IReadOnlyList<int> RapidCollisions => _rapidCollisions;

    // Descidas que chegaram dentro do material. Não é limpa ao voltar: o mesmo programa no mesmo bruto bate sempre no mesmo lugar
    private readonly HashSet<int> _arrivalHits = [];

    /// <inheritdoc/>
    public int RapidCollisionLine(int move) => _arrivalHits.Contains(move) ? _moves[move].ArrivalLine : _moves[move].LineNumber;
    public int Version => _stock.Version;

    public void Reset()
    {
        _stock.Reset();
        _moveIndex = 0;
        Travelled = 0;
        _rapidCollisions.Clear();
        ToolPosition = _moves.Count > 0 ? _moves[0].Start : Point3.Origin;
        Load();
    }

    public void Advance(double distance)
    {
        while (distance > 0 && !IsFinished)
        {
            distance -= Step(distance);
        }
    }

    public void AdvanceLine()
    {
        if (IsFinished)
        {
            return;
        }

        int line = _moves[_moveIndex].LineNumber;
        while (!IsFinished && _moves[_moveIndex].LineNumber == line)
        {
            Step(double.PositiveInfinity);
        }
    }

    public void RunToMove(int moveIndex)
    {
        moveIndex = Math.Clamp(moveIndex, 0, _moves.Count);
        if (moveIndex < _moveIndex || (moveIndex == _moveIndex && (_pieceIndex > 0 || _distanceInPiece > 0)))
        {
            RewindFor(moveIndex);
        }

        while (_moveIndex < moveIndex)
        {
            Step(double.PositiveInfinity);
        }
    }

    /// <inheritdoc cref="IMaterialSimulation.AdvanceToward"/>
    public bool AdvanceToward(int moveIndex, double maxDistance)
    {
        moveIndex = Math.Clamp(moveIndex, 0, _moves.Count);
        if (moveIndex < _moveIndex || (moveIndex == _moveIndex && (_pieceIndex > 0 || _distanceInPiece > 0)))
        {
            RewindFor(moveIndex);
        }
        else if (moveIndex > _moveIndex)
        {
            JumpForward(moveIndex);
        }

        while (_moveIndex < moveIndex && maxDistance > 0)
        {
            maxDistance -= Step(maxDistance);
        }

        return _moveIndex >= moveIndex;
    }

    public void RunToEnd()
    {
        while (!IsFinished)
        {
            Step(double.PositiveInfinity);
        }
    }

    private double Step(double maxDistance)
    {
        Point3 a = _polyline[_pieceIndex];
        Point3 b = _polyline[_pieceIndex + 1];
        double length = a.DistanceTo(b);
        double step = Math.Min(maxDistance, length - _distanceInPiece);
        double from = _distanceInPiece;
        _distanceInPiece += step;
        Travelled += step;
        bool done = _distanceInPiece >= length - 1e-9;
        Point3 to = done ? b : Point3.Lerp(a, b, _distanceInPiece / length);

        // CAM-CRITICOS-01: chegada em rápido de uma posição desconhecida: confere o ponto antes de andar o movimento
        Move move = _moves[_moveIndex];
        bool arrivalHit = move.ArrivalLine > 0 && _pieceIndex == 0 && from <= 0 && CutPiece(a, a, 0, 0, 0);
        if (arrivalHit)
        {
            _arrivalHits.Add(_moveIndex);
        }

        bool removed = CutPiece(a, b, length, from, done ? length : _distanceInPiece);
        ToolPosition = to;
        if ((arrivalHit || (removed && (_moveIndex > 0 || move.ArrivalLine > 0) && move.IsRapid)) && (_rapidCollisions.Count == 0 || _rapidCollisions[^1] != _moveIndex))
        {
            _rapidCollisions.Add(_moveIndex);
        }

        if (done)
        {
            _pieceIndex++;
            _distanceInPiece = 0;
            if (_pieceIndex >= _polyline.Count - 1)
            {
                _moveIndex++;
                Load();
                TakeCheckpoint();
            }
        }

        return step;
    }

    private void Load()
    {
        _polyline.Clear();
        _pieceIndex = 0;
        _distanceInPiece = 0;
        if (IsFinished)
        {
            return;
        }

        Move move = _moves[_moveIndex];
        _polyline.Add(move.Start);
        move.AppendPolyline(_polyline, Math.Max(0.002, _stock.SliceLength * 0.25));
    }

    /// <summary>
    /// Corta em pontos fixos do trecho a→b, espaçados de meia fatia (em Z e em X), só os que caem
    /// entre as distâncias "from" e "to": em fatias ou de uma vez, o resultado é o mesmo.
    /// </summary>
    private bool CutPiece(Point3 a, Point3 b, double length, double from, double to)
    {
        // SIM-TORNO-01: a posição de partida é suposta (X0 Z0); o rápido que sai dela não corta (antes abria um furo falso na face)
        if (_moveIndex == 0 && _moves[0] is { IsRapid: true } start && Math.Abs(start.Start.X) < 1e-9 && Math.Abs(start.Start.Z) < 1e-9)
        {
            return false;
        }

        double spacing = _stock.SliceLength * 0.5;
        double span = Math.Max(Math.Abs(b.Z - a.Z), Math.Abs(b.X - a.X));
        int count = Math.Max(1, (int)Math.Ceiling(span / spacing));
        LatheToolShape.CutSpec cut = _cutOf?.Invoke(_moves[_moveIndex].Tool) ?? new LatheToolShape.CutSpec(LatheToolShape.NoseRadius, 0);
        IReadOnlyList<(double X, double Z)>? insert = _insertOf?.Invoke(_moves[_moveIndex].Tool); // CODE-TORNO-01
        double drillRadius = Math.Max(0.5, _diameterOf(_moves[_moveIndex].Tool) / 2);
        Move move = _moves[_moveIndex];
        if (move.Lead > 0 && cut.ThreadTooth > 0)
        {
            // CODE-ROSCA-02: passe de rosca com pastilha de rosca corta o dente de 60° (fase no início do movimento)
            Point3 q0 = length > 1e-12 ? Point3.Lerp(a, b, from / length) : a, q1 = length > 1e-12 ? Point3.Lerp(a, b, to / length) : b;
            if (_stock.CutThread(q0.Z, q0.X, q1.Z, q1.X, move.Start.Z, move.Lead, cut.ThreadTooth, !cut.ThreadInternal, move.Tool) is { } threaded)
            {
                return threaded;
            }
        }

        (int first, int last) = MaterialSimulator.StampRange(count, length, from, to);
        bool removed = false;
        Point3 p0 = length > 1e-12 ? Point3.Lerp(a, b, from / length) : a, p1 = length > 1e-12 ? Point3.Lerp(a, b, to / length) : b;
        bool external = insert is not null && insert.Sum(q => q.X) >= 0; // lado pela pastilha, não pela varredura
        // SIM-TORNO-01: a pastilha externa também varre o trecho que chega ao eixo ou passa dele (facear até X0 ou X-1.6); antes só a
        // ponta cortava e sobrava o sobremetal da face. O 1º movimento sai de uma posição desconhecida (X0 Z0 suposto) e a barra
        // interna no eixo ocupa o outro lado do furo: esses continuam sem varrer quando tocam o eixo.
        bool atAxis = Math.Abs(p0.X) <= 1e-6 || Math.Abs(p1.X) <= 1e-6;
        bool sweep = insert is not null && (!atAxis || (external && _moveIndex > 0));
        bool stamps = !(cut.InsertOnly && sweep); // CODE-BEDAME-RAIO-01: só a pastilha (no eixo, o retângulo)
        // TORNO-RAIO-PONTA-01: no torneamento a faixa é só a ponta teórica (meia fatia para +Z); antes ia ± raio e cortava além do ponto em Z
        double tip = Math.Min(cut.HalfWidth, spacing) / 2;
        double halfWidth = cut.TipOnly ? tip : cut.HalfWidth, offset = cut.TipOnly ? tip : cut.Offset;
        for (int k = stamps ? first : last + 1; k <= last; k++)
        {
            Point3 p = Point3.Lerp(a, b, (double)k / count);
            removed |= cut.RadialWidth > 0
                ? _stock.CutRing(p.Z + cut.Offset, p.X, cut.RadialWidth, cut.HalfWidth, _moves[_moveIndex].Tool) // TORNO-BEDAME-FACE-01
                : _stock.Cut(p.Z + offset, p.X, halfWidth, drillRadius, _moves[_moveIndex].Tool);
        }

        // CODE-TORNO-01: a pastilha inteira varre o trecho de uma vez (envoltória do começo e do fim: a pastilha é convexa)
        if (sweep)
        {
            // trecho que cruza o eixo (X-1.6): a pastilha é posta na ponta de maior raio e varre até o outro lado do centro
            bool crosses = external && p0.X * p1.X < 0;
            (Point3 q0, Point3 q1) = crosses && Math.Abs(p1.X) > Math.Abs(p0.X) ? (p1, p0) : (p0, p1);
            double r1 = crosses ? -Math.Abs(q1.X) : Math.Abs(q1.X);
            removed |= _stock.CutInsert(q0.Z, q0.X, LatheToolShape.Swept(insert!, r1 - Math.Abs(q0.X), q1.Z - q0.Z), _moves[_moveIndex].Tool,
                external: external) > 0;
        }

        // SIM-TORNO-01: avanço que chega ao centro vindo de fora separa o que está na frente: o sobremetal da face (ferramenta sem
        // cadastro, que corta só pela ponta) ou o conezinho entre a aresta inclinada e o eixo (com a pastilha) cai
        bool toCenter = Math.Abs(p0.X) > 1e-6 && (Math.Abs(p1.X) <= 1e-6 || p0.X * p1.X < 0);
        if (toCenter && cut.TipOnly && !move.IsRapid && (insert is null || external))
        {
            double zc = p0.Z + ((p1.Z - p0.Z) * (p0.X / (p0.X - p1.X)));
            removed |= _stock.DropFaced(zc, Math.Max(FacingReach, insert?.Max(q => q.Z) ?? 0), _moves[_moveIndex].Tool);
        }

        return removed;
    }

    /// <summary>SIM-TORNO-01: até quanto (mm) na frente do faceamento conta como sobremetal da face; mais que isso é peça (corte de separação).</summary>
    private const double FacingReach = 5;
}
