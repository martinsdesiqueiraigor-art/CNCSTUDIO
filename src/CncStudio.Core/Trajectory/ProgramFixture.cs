using CncStudio.Core.Geometry;

namespace CncStudio.Core.Trajectory;

/// <summary>
/// CODE-FIXACOES-01: onde a peça está numa fixação, em relação à primeira. A simulação deixa a peça parada na posição da primeira e leva a
/// ferramenta até ela; a tela faz o contrário e mostra a peça virada.
/// </summary>
public sealed class PartPose
{
    private readonly Point3 _x, _y, _z, _shift;

    private PartPose(Point3 x, Point3 y, Point3 z, Point3 shift) => (_x, _y, _z, _shift) = (x, y, z, shift);

    /// <summary>
    /// Um passo: a peça girou (<paramref name="turned"/> diz para onde vai cada direção) e o ponto <paramref name="before"/>, visto na posição
    /// anterior, ficou em <paramref name="now"/>. <paramref name="previous"/>: a posição anterior (null = a primeira).
    /// </summary>
    public static PartPose Step(Func<Point3, Point3> turned, Point3 before, Point3 now, PartPose? previous)
    {
        ArgumentNullException.ThrowIfNull(turned);
        Point3 ex = turned(new Point3(1, 0, 0)), ey = turned(new Point3(0, 1, 0)), ez = turned(new Point3(0, 0, 1));
        // o contrário do giro: linhas e colunas trocadas
        var step = new PartPose(new Point3(ex.X, ey.X, ez.X), new Point3(ex.Y, ey.Y, ez.Y), new Point3(ex.Z, ey.Z, ez.Z), Point3.Origin);
        Point3 shift = before - step.Direction(now);
        return previous is null ? new PartPose(step._x, step._y, step._z, shift)
            : new PartPose(previous.Direction(step._x), previous.Direction(step._y), previous.Direction(step._z), previous.ToFirst(shift));
    }

    /// <summary>Leva um ponto desta fixação para a posição da primeira.</summary>
    public Point3 ToFirst(Point3 p) => Direction(p) + _shift;

    /// <summary>O mesmo, só a direção.</summary>
    public Point3 Direction(Point3 d) => new(
        (d.X * _x.X) + (d.Y * _y.X) + (d.Z * _z.X), (d.X * _x.Y) + (d.Y * _y.Y) + (d.Z * _z.Y), (d.X * _x.Z) + (d.Y * _y.Z) + (d.Z * _z.Z));

    /// <summary>Leva um ponto da primeira fixação para esta.</summary>
    public Point3 FromFirst(Point3 p)
    {
        Point3 d = p - _shift;
        return new Point3(Dot(d, _x), Dot(d, _y), Dot(d, _z));
    }

    /// <summary>A caixa da primeira fixação vista nesta (os giros são de 90°, então continua sendo uma caixa).</summary>
    public Bounds3 FromFirst(Bounds3 box) => box.IsEmpty ? box : Bounds3.Empty.Include(FromFirst(box.Min)).Include(FromFirst(box.Max));

    /// <summary>Matriz 4x4, coluna por coluna, que leva a peça parada à posição desta fixação.</summary>
    public double[] ToMachineMatrix() =>
        [_x.X, _y.X, _z.X, 0, _x.Y, _y.Y, _z.Y, 0, _x.Z, _y.Z, _z.Z, 0, -Dot(_shift, _x), -Dot(_shift, _y), -Dot(_shift, _z), 1];

    private static double Dot(Point3 a, Point3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}

/// <summary>Um trecho do programa entre dois M00: a peça fica na mesma posição nele inteiro.</summary>
/// <param name="FirstMove">Primeiro movimento do trecho.</param>
/// <param name="EndMove">Movimento depois do último.</param>
/// <param name="StopLine">Linha do M00 que abre o trecho (0 = começo do programa).</param>
/// <param name="WorkOffset">G5x do primeiro movimento do trecho.</param>
public sealed record ProgramFixture(int Number, int FirstMove, int EndMove, int StopLine, int WorkOffset)
{
    /// <summary>A troca escrita no programa; null na primeira ou quando ela não vale.</summary>
    public FixtureStep? Step { get; init; }

    /// <summary>Texto do M00, como está no programa.</summary>
    public string StopText { get; init; } = "";

    /// <summary>Posição da peça; null = a da primeira fixação.</summary>
    public PartPose? Pose { get; init; }

    /// <summary>Por que não se sabe como a peça está; null = sabe.</summary>
    public string? Doubt { get; init; }

    /// <summary>Linha do M00 em que a dúvida começou.</summary>
    public int DoubtLine { get; init; }
}

/// <summary>Uma parada (M00) como a execução a encontrou.</summary>
/// <param name="Base">Zero que estava ativo, e onde ele fica no desenho.</param>
/// <param name="Offset">Onde fica no desenho o zero da linha da fixação.</param>
internal sealed record ProgramStop(int Line, FixtureNote? Note, int Base, Point3 BaseOffset, Point3 Offset);

internal static class ProgramFixtures
{
    internal const string NoNote = "o programa não diz como a peça foi virada";

    /// <summary>Os trechos do programa; vazio = nenhum M00 no meio da usinagem.</summary>
    internal static IReadOnlyList<ProgramFixture> Build(IReadOnlyList<Move> moves, IReadOnlyList<Execution.MachineModal> modals, IReadOnlyList<ProgramStop> stops)
    {
        if (stops.Count == 0 || moves.Count == 0)
        {
            return [];
        }

        int StageOf(int move) => moves[move].ModalId is var id && id >= 0 && id < modals.Count ? modals[id].Stage : 0;
        int lastCut = moves.Count - 1;
        while (lastCut >= 0 && moves[lastCut].IsRapid)
        {
            lastCut--;
        }

        var list = new List<ProgramFixture>();
        bool cut = false;
        int stage = StageOf(0);
        for (int i = 0; i < moves.Count; i++)
        {
            int now = StageOf(i);
            // parada antes do primeiro corte ou depois do último não muda nada, a não ser que o programa diga que mudou
            if (now != stage)
            {
                ProgramStop stop = stops[now - 1];
                if ((cut && i <= lastCut) || stop.Note?.Step is not null)
                {
                    if (list.Count == 0)
                    {
                        list.Add(new ProgramFixture(1, 0, i, 0, modals[moves[0].ModalId].WorkOffsetCode));
                    }

                    list[^1] = list[^1] with { EndMove = i };
                    list.Add(Next(list[^1], stop, i, moves, modals, StageOf));
                }

                stage = now;
            }

            cut |= !moves[i].IsRapid;
        }

        return list;
    }

    private static ProgramFixture Next(ProgramFixture before, ProgramStop stop, int first, IReadOnlyList<Move> moves,
        IReadOnlyList<Execution.MachineModal> modals, Func<int, int> stageOf)
    {
        int stage = stageOf(first);
        HashSet<int> codes = [];
        for (int i = first; i < moves.Count && stageOf(i) == stage; i++)
        {
            codes.Add(modals[moves[i].ModalId].WorkOffsetCode);
        }

        FixtureStep? step = stop.Note?.Step;
        string? doubt = before.Doubt ?? (step is null ? NoNote
            : step.Base != stop.Base ? $"a linha da fixação fala do G{step.Base}, e o zero de antes era o G{stop.Base}"
            : codes.FirstOrDefault(c => c != step.Code) is > 0 and var other ? $"a linha da fixação fala do G{step.Code}, e o programa usa o G{other}" : null);
        return new ProgramFixture(before.Number + 1, first, moves.Count, stop.Line, modals[moves[first].ModalId].WorkOffsetCode)
        {
            StopText = stop.Note?.Text ?? "",
            Step = doubt is null ? step : null,
            Doubt = doubt,
            DoubtLine = before.Doubt is null ? stop.Line : before.DoubtLine,
            Pose = doubt is not null ? before.Pose : PartPose.Step(p => FixtureHeader.Turned(p, step!.Turns), stop.BaseOffset + step!.Origin, stop.Offset, before.Pose),
        };
    }
}
