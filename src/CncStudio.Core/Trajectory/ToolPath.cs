using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Parsing;

namespace CncStudio.Core.Trajectory;

/// <summary>Trajetória completa da ferramenta, pronta para backplot e simulação.</summary>
public sealed class ToolPath
{
    private int[]? _lineOrder; // índices dos movimentos ordenados por linha (montado sob demanda)
    private double? _totalLength;
    private IReadOnlyList<ToolChange>? _toolChanges;

    public ToolPath(IReadOnlyList<Move> moves, IReadOnlyList<ParseDiagnostic> diagnostics,
        IReadOnlyList<ProgramMessage>? messages = null, IReadOnlyList<ProgramDwell>? dwells = null,
        MachineKind machine = MachineKind.Mill, IReadOnlyList<MachineModal>? modals = null, Scene.RotaryPartFrame? partFrame = null)
        : this(moves, diagnostics, messages, dwells, machine, modals, partFrame, [])
    {
    }

    internal ToolPath(IReadOnlyList<Move> moves, IReadOnlyList<ParseDiagnostic> diagnostics,
        IReadOnlyList<ProgramMessage>? messages, IReadOnlyList<ProgramDwell>? dwells,
        MachineKind machine, IReadOnlyList<MachineModal>? modals, Scene.RotaryPartFrame? partFrame, IReadOnlyList<ProgramStop> stops)
    {
        PartFrame = partFrame;
        Machine = machine;
        Modals = modals ?? [];
        Moves = moves;
        Diagnostics = diagnostics;
        Messages = messages ?? [];
        Dwells = dwells ?? [];
        Fixtures = ProgramFixtures.Build(Moves, Modals, stops);
        HasPoses = Fixtures.Any(f => f.Pose is not null);

        var all = Bounds3.Empty;
        var cutting = Bounds3.Empty;
        var tools = new SortedSet<int>();
        for (int i = 0; i < moves.Count; i++)
        {
            Move move = InPartFrame(i, moves[i]);
            all = move.IncludeIn(all);
            if (!move.IsRapid)
            {
                cutting = move.IncludeIn(cutting);
            }

            if (move.Tool != 0)
            {
                tools.Add(move.Tool);
            }
        }

        Bounds = all;
        CuttingBounds = cutting;
        Tools = tools.ToArray();
    }

    /// <summary>Giro da mesa a desfazer no desenho (null = coordenadas da máquina).</summary>
    public Scene.RotaryPartFrame? PartFrame { get; }

    /// <summary>Ângulos dos eixos rotativos ao fim do movimento (os do estado modal dele).</summary>
    public RotaryAngles RotaryAt(int moveIndex) =>
        moveIndex >= 0 && moveIndex < Moves.Count && Moves[moveIndex].ModalId is var id && id >= 0 && id < Modals.Count ? Modals[id].Rotary : default;

    /// <summary>Ângulos no começo do movimento: os do fim do anterior (zero no primeiro).</summary>
    public RotaryAngles RotaryAtStart(int moveIndex) => moveIndex > 0 ? RotaryAt(moveIndex - 1) : default;

    /// <summary>CODE-FIXACOES-01: os trechos entre os M00, em ordem; vazio = o programa não para no meio da usinagem.</summary>
    public IReadOnlyList<ProgramFixture> Fixtures { get; }

    /// <summary>Alguma fixação muda a peça de posição?</summary>
    public bool HasPoses { get; }

    /// <summary>A fixação deste movimento (null = programa sem M00). Depois do último vale a última.</summary>
    public ProgramFixture? FixtureAt(int moveIndex)
    {
        for (int i = Fixtures.Count - 1; i > 0; i--)
        {
            if (moveIndex >= Fixtures[i].FirstMove)
            {
                return Fixtures[i];
            }
        }

        return Fixtures.Count > 0 ? Fixtures[0] : null;
    }

    /// <summary>
    /// A fixação que o M00 vai abrir, com a simulação parada nele: chegou ao primeiro movimento do trecho e ainda não andou. Null = não está num M00.
    /// </summary>
    public ProgramFixture? StopAt(int moveIndex, Point3 toolPosition) =>
        moveIndex > 0 && moveIndex < Moves.Count && FixtureAt(moveIndex) is { StopLine: > 0 } f && f.FirstMove == moveIndex
        && toolPosition.DistanceTo(Moves[moveIndex - 1].End) < 1e-9 ? f : null;

    /// <summary>Posição da peça neste movimento, em relação à primeira fixação (null = a mesma).</summary>
    public PartPose? PoseAt(int moveIndex) => HasPoses ? FixtureAt(moveIndex)?.Pose : null;

    // Movimento com a peça girada: pontos levados para a peça parada (só para limites; arcos viram a corda)
    private Move InPartFrame(int index, Move move)
    {
        Move turned = InRotaryFrame(index, move);
        return PoseAt(index) is not { } pose ? turned
            : new Move(pose.ToFirst(turned.Start), pose.ToFirst(turned.End), move.IsRapid ? MotionMode.Rapid : MotionMode.Linear, move.LineNumber, move.Feed, move.Tool);
    }

    private Move InRotaryFrame(int index, Move move)
    {
        if (PartFrame is null)
        {
            return move;
        }

        RotaryAngles end = RotaryAt(index), start = RotaryAtStart(index);
        if (!end.IsRotated && !start.IsRotated)
        {
            return move;
        }

        Point3 offset = Modals[move.ModalId].TurnOffset;
        return new Move(PartFrame.ToPart(move.Start, offset, start), PartFrame.ToPart(move.End, offset, end),
            move.IsRapid ? MotionMode.Rapid : MotionMode.Linear, move.LineNumber, move.Feed, move.Tool);
    }

    /// <summary>Estados modais da máquina (cada <c>Move.ModalId</c> aponta para um); ver <c>ControlPanel</c>.</summary>
    public IReadOnlyList<MachineModal> Modals { get; }

    /// <summary>Movimentos em ordem de execução.</summary>
    public IReadOnlyList<Move> Moves { get; }

    /// <summary>Avisos e erros de execução (comandos não suportados, raio de arco inconsistente...).</summary>
    public IReadOnlyList<ParseDiagnostic> Diagnostics { get; }

    /// <summary>Envelope de todos os movimentos, inclusive rápidos.</summary>
    public Bounds3 Bounds { get; }

    /// <summary>Envelope só dos movimentos de corte (G01/G02/G03).</summary>
    public Bounds3 CuttingBounds { get; }

    /// <summary>Ferramentas usadas, em ordem crescente.</summary>
    public IReadOnlyList<int> Tools { get; }

    /// <summary>Comprimento total de todos os movimentos (mm): o "total" da distância percorrida.</summary>
    public double TotalLength => _totalLength ??= PathMarks.TotalLength(Moves);

    /// <summary>Trocas de ferramenta em ordem de execução (marcas da barra de progresso).</summary>
    public IReadOnlyList<ToolChange> ToolChanges => _toolChanges ??= PathMarks.ToolChanges(Moves);

    /// <summary>Fresa ou torno. No torno, X é o raio (Y = 0) e o desenho é no plano ZX.</summary>
    public MachineKind Machine { get; }

    /// <summary>Tempos de espera (G04, G82...), em ordem de execução.</summary>
    public IReadOnlyList<ProgramDwell> Dwells { get; }

    /// <summary>Mensagens do programa (MSG), em ordem de execução.</summary>
    public IReadOnlyList<ProgramMessage> Messages { get; }

    /// <summary>Última mensagem válida no movimento informado (null se nenhuma).</summary>
    public string? MessageAt(int moveIndex)
    {
        string? text = null;
        foreach (ProgramMessage message in Messages)
        {
            if (message.MoveIndex > moveIndex)
            {
                break;
            }

            text = message.Text;
        }

        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    /// Índices dos movimentos gerados por uma linha do arquivo (vazio se a linha não gerou movimento).
    /// Uma linha pode gerar vários movimentos (ciclo de furação) e, dentro de laços ou
    /// subprogramas, aparecer várias vezes fora de ordem — todos são devolvidos, em ordem de execução.
    /// </summary>
    public IReadOnlyList<int> MovesForLine(int lineNumber)
    {
        int[] order = _lineOrder ??= BuildLineOrder();
        int first = LowerBound(order, lineNumber);
        int last = LowerBound(order, lineNumber + 1);
        if (first >= last)
        {
            return [];
        }

        return order[first..last];
    }

    private int[] BuildLineOrder()
    {
        var order = new int[Moves.Count];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        // Ordenação estável por linha: dentro da mesma linha, mantém a ordem de execução
        int[] keys = new int[order.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = Moves[i].LineNumber;
        }

        Array.Sort(keys, order);
        for (int start = 0; start < order.Length;)
        {
            int end = start;
            while (end < order.Length && keys[end] == keys[start]) end++;
            Array.Sort(order, start, end - start);
            start = end;
        }

        return order;
    }

    /// <summary>Primeira posição em "order" cuja linha é maior ou igual à informada.</summary>
    private int LowerBound(int[] order, int lineNumber)
    {
        int low = 0;
        int high = order.Length;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (Moves[order[mid]].LineNumber < lineNumber)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }
}
