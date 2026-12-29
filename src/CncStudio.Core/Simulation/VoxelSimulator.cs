using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Remoção de material em voxels para programas com eixo rotativo: a ferramenta anda em coordenadas
/// da máquina e cada ponto é levado para a peça parada (A/B desfeitos por <see cref="RotaryPartFrame"/>),
/// onde o <see cref="VoxelStock"/> é cortado com o eixo da ferramenta na direção certa.
/// SIM-UNICA-01: vale a regra do <see cref="MaterialSimulator"/>: G00 que tira material é batida, também quando só a mesa gira.
/// Mesma interface e mesmo andar por distância/linha/movimento do <see cref="MaterialSimulator"/>.
/// </summary>
public sealed class VoxelSimulator : IMaterialSimulation
{
    /// <summary>
    /// A ferramenta tira material no comprimento todo (mm; maior que qualquer bruto), como na grade de alturas. Com só a ponta cortando,
    /// num furo fundo sobrava material em volta do cabo e a volta em G00 parecia bater.
    /// </summary>
    private const double ToolLength = 10_000;

    private readonly VoxelStock _stock;
    private readonly ToolPath _path;
    private readonly IReadOnlyList<Move> _moves;
    private readonly Func<int, ToolProfile> _profileOf;
    private readonly RotaryPartFrame? _frame;
    private ToolProfile _profile = ToolProfile.Flat(10);
    private readonly List<Point3> _polyline = [];
    private readonly List<double> _cumulative = [];
    private int _moveIndex;
    private int _pieceIndex;
    private double _distanceInPiece;

    public VoxelSimulator(VoxelStock stock, ToolPath path, Func<int, ToolProfile> profileOf)
    {
        _stock = stock;
        _path = path;
        _moves = path.Moves;
        _profileOf = profileOf;
        _frame = path.PartFrame;
        Reset();
    }

    public VoxelStock Stock => _stock;

    private sealed record Checkpoint(ulong[] Material, double Travelled, int[] RapidCollisions, Point3 ToolPosition);

    // SIM-FLUIDO-01: quantos pontos de retorno cabem em {CheckpointBudgetBytes} (pelo menos 12, como antes; até 128
    // quando cada cópia é pequena). Mais pontos = voltar e saltar refazem menos movimentos.
    private const int MinCheckpoints = 12;
    private const int MaxCheckpointsCap = 128;
    private const long CheckpointBudgetBytes = 24L * 1024 * 1024;
    private int? _maxCheckpoints;

    private int MaxCheckpoints => _maxCheckpoints ??=
        (int)Math.Clamp(CheckpointBudgetBytes / Math.Max(1, _stock.SnapshotBytes), MinCheckpoints, MaxCheckpointsCap);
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

        _stock.Restore(best.Material);
        _moveIndex = bestIndex;
        Travelled = best.Travelled;
        _rapidCollisions.Clear();
        _rapidCollisions.AddRange(best.RapidCollisions);
        ToolPosition = best.ToolPosition;
        LoadCurrentMove();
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

        _stock.Restore(best.Material);
        _moveIndex = bestIndex;
        Travelled = best.Travelled;
        _rapidCollisions.Clear();
        _rapidCollisions.AddRange(best.RapidCollisions);
        ToolPosition = best.ToolPosition;
        LoadCurrentMove();
    }

    public int CurrentMoveIndex => _moveIndex;
    public bool IsFinished => _moveIndex >= _moves.Count;
    public Point3 ToolPosition { get; private set; }
    public Move? CurrentMove => _moves.Count == 0 ? null : _moves[Math.Min(_moveIndex, _moves.Count - 1)];
    public int CurrentTool => CurrentMove?.Tool ?? 0;
    public double CurrentToolDiameter => _profile.Diameter;
    public int CurrentLineNumber => CurrentMove?.LineNumber ?? 0;
    public double Travelled { get; private set; }
    private readonly List<int> _rapidCollisions = [];

    // Descidas que chegaram dentro do material. Não é limpa ao voltar: o mesmo programa no mesmo bruto bate sempre no mesmo lugar
    private readonly HashSet<int> _arrivalHits = [];

    public IReadOnlyList<int> RapidCollisions => _rapidCollisions;

    /// <inheritdoc/>
    public int RapidCollisionLine(int move) => _arrivalHits.Contains(move) ? _moves[move].ArrivalLine : _moves[move].LineNumber;
    public int Version => _stock.Version;

    public void Reset()
    {
        _stock.Reset();
        _rapidCollisions.Clear();
        _moveIndex = 0;
        Travelled = 0;
        ToolPosition = _moves.Count > 0 ? _moves[0].Start : Point3.Origin;
        LoadCurrentMove();
    }

    public void Advance(double distance)
    {
        while (distance > 0 && !IsFinished)
        {
            distance -= AdvanceWithinPiece(distance);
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
            AdvanceWithinPiece(double.PositiveInfinity);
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
            AdvanceWithinPiece(double.PositiveInfinity);
        }
    }

    public void RunToEnd()
    {
        while (!IsFinished)
        {
            AdvanceWithinPiece(double.PositiveInfinity);
        }
    }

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
            maxDistance -= AdvanceWithinPiece(maxDistance);
        }

        return _moveIndex >= moveIndex;
    }

    private double AdvanceWithinPiece(double maxDistance)
    {
        Point3 a = _polyline[_pieceIndex];
        Point3 b = _polyline[_pieceIndex + 1];
        double length = a.DistanceTo(b);
        double step = Math.Min(maxDistance, length - _distanceInPiece);
        double from = _distanceInPiece;

        _distanceInPiece += step;
        Travelled += step;
        bool pieceDone = _distanceInPiece >= length - 1e-9;
        Point3 to = pieceDone ? b : Point3.Lerp(a, b, _distanceInPiece / length);

        Move move = _moves[_moveIndex];
        // chegada em rápido de uma altura desconhecida: confere o ponto, com a peça no ângulo do começo, antes de andar o movimento
        bool arrivalHit = move.ArrivalLine > 0 && _pieceIndex == 0 && from <= 0 && !Skipped() && Arrives(move);
        if (arrivalHit)
        {
            _arrivalHits.Add(_moveIndex);
        }

        // girar a mesa com a ferramenta numa altura que o programa não diz (depois do G28) não tira nem acusa nada
        bool removed = !move.PositionUnknown && !Skipped() && CutPiece(move, a, b, length, from, pieceDone ? length : _distanceInPiece);
        ToolPosition = to;
        if ((arrivalHit || (removed && (_moveIndex > 0 || move.ArrivalLine > 0) && move.IsRapid)) && (_rapidCollisions.Count == 0 || _rapidCollisions[^1] != _moveIndex))
        {
            _rapidCollisions.Add(_moveIndex);
        }

        if (pieceDone)
        {
            _pieceIndex++;
            _distanceInPiece = 0;
            if (_pieceIndex >= _polyline.Count - 1)
            {
                _moveIndex++;
                LoadCurrentMove();
                TakeCheckpoint();
            }
        }

        return step;
    }

    private void LoadCurrentMove()
    {
        _polyline.Clear();
        _cumulative.Clear();
        _pieceIndex = 0;
        _distanceInPiece = 0;
        if (IsFinished)
        {
            return;
        }

        Move move = _moves[_moveIndex];
        _profile = _profileOf(move.Tool) ?? ToolProfile.Flat(10);
        _polyline.Add(move.Start);
        move.AppendPolyline(_polyline, Math.Max(0.001, _stock.VoxelSize * 0.25));
        double total = 0;
        _cumulative.Add(0);
        for (int i = 1; i < _polyline.Count; i++)
        {
            total += _polyline[i - 1].DistanceTo(_polyline[i]);
            _cumulative.Add(total);
        }
    }

    // Carimba a ferramenta em pontos do trecho espaçados de meio voxel (e de no máximo 1° do eixo rotativo);
    // só os pontos entre "from" e "to", para andar por fatias dar o mesmo material que andar de uma vez
    private bool CutPiece(Move move, Point3 a, Point3 b, double length, double from, double to)
    {
        RotaryAngles start = _path.RotaryAtStart(_moveIndex), end = _path.RotaryAt(_moveIndex);
        double turn = Math.Max(Math.Abs(end.A - start.A), Math.Max(Math.Abs(end.B - start.B), Math.Abs(end.C - start.C)));
        double total = _cumulative[^1];
        double pieceStart = _cumulative[_pieceIndex];
        if (total <= 1e-12 && turn <= 1e-9)
        {
            return false; // movimento parado e sem giro: nada a cortar
        }

        int count = Math.Max(1, (int)Math.Ceiling(length / (_stock.VoxelSize * 0.5)));
        if (total <= 1e-12)
        {
            count = Math.Max(1, (int)Math.Ceiling(turn)); // só giro: um carimbo por grau
        }
        else
        {
            count = Math.Max(count, (int)Math.Ceiling(turn * (length / total)));
        }

        Point3 offset = _path.Modals[move.ModalId].TurnOffset;
        if (turn <= 1e-9 && to > from && TrySweep(a, b, length, from, to, offset, start, out bool swept))
        {
            return swept; // VOXEL-LEVE-01: a mesa parada no trecho: o volume varrido sai de uma vez
        }

        (int first, int last) = MaterialSimulator.StampRange(count, length, from, to);
        bool removed = false;
        for (int k = first; k <= last; k++)
        {
            Point3 p = Point3.Lerp(a, b, (double)k / count);
            double fraction = total <= 1e-12 ? (double)k / count : Math.Clamp((pieceStart + (length * k / count)) / total, 0, 1);
            RotaryAngles angles = RotaryAngles.Lerp(start, end, fraction);
            removed |= Stamp(move, p, offset, angles);
        }

        return removed;
    }

    /// <summary>Tira o material da ferramenta parada em <paramref name="p"/> com a mesa em <paramref name="angles"/>.</summary>
    private bool Stamp(Move move, Point3 p, Point3 offset, RotaryAngles angles)
    {
        (Point3 tip, Point3 dir) = InPart(p, offset, angles);
        return _stock.Carve(tip, dir, _profile, ToolLength, move.Tool);
    }

    /// <summary>Peça girada sem ninguém dizer onde ela gira: não corta nem acusa, como na grade de alturas.</summary>
    private bool Skipped() => _frame is null && (_path.RotaryAt(_moveIndex).IsRotated || _path.RotaryAtStart(_moveIndex).IsRotated);

    private bool Arrives(Move move) => Stamp(move, move.Start, _path.Modals[move.ModalId].TurnOffset, _path.RotaryAtStart(_moveIndex));

    /// <summary>A ponta e a direção do cabo (unitária) na peça parada.</summary>
    private (Point3 Tip, Point3 Dir) InPart(Point3 p, Point3 offset, RotaryAngles angles)
    {
        (Point3 tip, Point3 dir) = OnTable(p, offset, angles);
        return _path.PoseAt(_moveIndex) is { } pose ? (pose.ToFirst(tip), pose.Direction(dir)) : (tip, dir); // CODE-FIXACOES-01
    }

    private (Point3 Tip, Point3 Dir) OnTable(Point3 p, Point3 offset, RotaryAngles angles)
    {
        if (_frame is null || !angles.IsRotated)
        {
            return (p, new Point3(0, 0, 1));
        }

        Point3 tip = _frame.ToPart(p, offset, angles), up = _frame.ToPart(new Point3(p.X, p.Y, p.Z + 1), offset, angles);
        Point3 dir = up - tip;
        double len = Math.Sqrt((dir.X * dir.X) + (dir.Y * dir.Y) + (dir.Z * dir.Z));
        return (tip, new Point3(dir.X / len, dir.Y / len, dir.Z / len));
    }

    /// <summary>
    /// VOXEL-LEVE-01: corta o pedaço [from, to] do trecho a → b pelo volume varrido (mesa parada em "angles").
    /// False quando a conta não é exata para a ponta e a direção (aí quem chamou carimba).
    /// </summary>
    private bool TrySweep(Point3 a, Point3 b, double length, double from, double to, Point3 offset, RotaryAngles angles, out bool removed)
    {
        (Point3 start, Point3 dir) = InPart(Point3.Lerp(a, b, from / length), offset, angles);
        (Point3 end, _) = InPart(Point3.Lerp(a, b, to / length), offset, angles);
        return _stock.TrySweep(start, end, dir, _profile, ToolLength, _moves[_moveIndex].Tool, out removed);
    }
}
