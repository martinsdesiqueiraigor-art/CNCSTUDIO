using System.Text.RegularExpressions;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Cam;

/// <summary>
/// CONFERIDOR-01: o programa gerado lido de volta pelo mesmo leitor do Code, casado movimento por movimento com a trajetória calculada.
/// O casamento diz de que operação é cada linha e onde o texto deixa de ser a trajetória.
/// </summary>
internal sealed partial class PathProgram
{
    /// <summary>Diferença aceita na ponta de um movimento (mm): a terceira casa do programa, nos três eixos.</summary>
    private const double EndTolerance = 0.002;

    /// <summary>Diferença aceita no meio do arco (mm): I e J arredondados e o arco minúsculo que sai como reta.</summary>
    private const double MiddleTolerance = 0.01;

    private readonly List<(int Line, int Operation)> _starts = [];
    private int _end = int.MaxValue;

    /// <summary>O programa como o simulador anda nele (compensação de raio já aplicada).</summary>
    public required ProgramAnalysis Analysis { get; init; }

    /// <summary>Primeira diferença entre o texto e a trajetória; null = iguais.</summary>
    public PathFinding? Difference { get; private set; }

    /// <summary>Operação (índice no trabalho) da linha do programa; null antes da primeira ou depois de uma diferença.</summary>
    public int? OperationOf(int line)
    {
        int found = _starts.FindLastIndex(s => s.Line <= line);
        return found >= 0 && line < _end ? _starts[found].Operation : null;
    }

    public static PathProgram Read(CamJob job, JobBuild build, CamHandoff handoff)
    {
        Dialect dialect = job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc;
        MachineSettings settings = MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true };
        var program = new PathProgram { Analysis = ProgramAnalyzer.AnalyzeTurned(build.Program, dialect, CamHandoffCode.ApplyDiameters(settings, handoff), null) };
        bool comp = build.Operations.Any(o => o.Moves.Any(m => m.Comp is not null));
        // com G41/G42 a trajetória calculada é o contorno programado: lê de novo sem compensar, com as mesmas linhas
        ToolPath path = comp ? ProgramAnalyzer.Analyze(CompWord().Replace(build.Program, "G40"), dialect, settings).ToolPath : program.Analysis.ToolPath;
        int[] indexes = [.. build.Items.Where(x => !x.Skipped && x.Ok).Select(x => x.Index)];
        program.Match([.. path.Moves.Where(m => m.IsRapid || Walks(m))], CamJobZero.Translate(build.Operations, CamJobZero.Position(job) ?? default), indexes);
        if (comp && program.Difference is null)
        {
            program.MatchComp(build);
        }

        return program;
    }

    [GeneratedRegex(@"\bG4[12]\b(?: D\d+)?")]
    private static partial Regex CompWord();

    private static Point3 Rounded(ToolMove m) => new(Math.Round(m.X, 3), Math.Round(m.Y, 3), Math.Round(m.Z, 3));

    private static bool Near(Point3 a, Point3 b, double tolerance = EndTolerance) => a.DistanceTo(b) <= tolerance;

    /// <summary>O movimento sai do lugar (girar a peça com a ferramenta parada não sai).</summary>
    private static bool Walks(Move m) => m.IsArc || m.Start != m.End;

    private static bool SameXY(Point3 a, Point3 b) => Math.Abs(a.X - b.X) <= EndTolerance && Math.Abs(a.Y - b.Y) <= EndTolerance;

    private void Match(IReadOnlyList<Move> read, IReadOnlyList<CamOperation> operations, int[] indexes)
    {
        int next = 0;
        for (int k = 0; k < operations.Count; k++)
        {
            int first = next;
            string? why = operations[k].Drill is { } drill ? Drilling(read, ref next, drill) : Moves(read, ref next, operations[k].Moves);
            if (first < read.Count)
            {
                Move m = read[first];
                _starts.Add((m.ArrivalLine > 0 ? Math.Min(m.ArrivalLine, m.LineNumber) : m.LineNumber, indexes[k]));
            }

            if (why is not null)
            {
                Differs(why, indexes[k], read, next);
                return;
            }
        }

        for (; next < read.Count; next++)
        {
            if (!read[next].IsRapid)
            {
                Differs("o programa tem um corte a mais", null, read, next);
                return;
            }
        }
    }

    private void Differs(string why, int? operation, IReadOnlyList<Move> read, int at)
    {
        at = Math.Min(at, read.Count - 1); // faltou o fim: aponta o último movimento que saiu
        int? line = at >= 0 ? read[at].LineNumber : null;
        Difference = new PathFinding($"O programa não é a trajetória calculada: {why}", operation)
        {
            Line = line, Point = at >= 0 ? read[at].End : null, Detail = line is { } l ? $"linha {l}, {PathCheck.At(read[at].End)}" : null,
        };
        _end = line ?? int.MaxValue;
    }

    /// <summary>Movimentos de uma operação sem ciclo. Devolve o que difere; null = iguais.</summary>
    private static string? Moves(IReadOnlyList<Move> read, ref int next, IReadOnlyList<ToolMove> moves)
    {
        Point3? at = null; // onde a trajetória calculada está, arredondada como no texto
        Point2 exact = default;
        foreach (ToolMove m in moves)
        {
            Point3 to = Rounded(m);
            Point3 from = at ?? to;
            Segment2? arc = m.IsArc && at is not null ? Segment2.Arc(exact, m.XY, m.Center, m.Kind == MoveKind.ArcCcw) : null;
            exact = m.XY;
            bool lap = arc is { } a && (a.Start.DistanceTo(a.End) < 1e-9 || Math.Abs(a.Sweep) > Math.PI);
            if (at is not null && from == to && !lap)
            {
                continue; // não anda: não sai no programa
            }

            at = to;
            if (m.Kind == MoveKind.Rapid)
            {
                if (!Rapid(read, ref next, to))
                {
                    return "falta um rápido ou ele vai a outro ponto";
                }

                continue;
            }

            if (next >= read.Count)
            {
                return "falta o fim do percurso";
            }

            while (read[next].IsRapid && !Walks(read[next]) && next + 1 < read.Count)
            {
                next++; // só girou a peça, no mesmo ponto
            }

            Move r = read[next];
            if (r.IsRapid)
            {
                return "um corte saiu como rápido";
            }

            if (!Near(r.End, to) || !Near(r.Start, from))
            {
                return "o corte vai a outro ponto";
            }

            Point3 middle = Point3.Lerp(from, to, 0.5);
            if (arc is { } curve)
            {
                double angle = Math.Atan2(curve.Start.Y - curve.Center.Y, curve.Start.X - curve.Center.X) + ((lap && curve.Start.DistanceTo(curve.End) < 1e-9 ? (curve.Ccw ? 2 : -2) * Math.PI : curve.Sweep) / 2);
                middle = new Point3(curve.Center.X + (curve.Radius * Math.Cos(angle)), curve.Center.Y + (curve.Radius * Math.Sin(angle)), middle.Z);
            }

            if (!Near(r.PointAt(0.5), middle, MiddleTolerance))
            {
                return "o arco faz outro caminho";
            }

            if (Math.Abs(r.Feed - m.Feed) > 0.001)
            {
                return $"o avanço é outro (F{r.Feed:0.###} no lugar de F{m.Feed:0.###})";
            }

            next++;
        }

        return null;
    }

    /// <summary>
    /// Rápido até <paramref name="to"/>. O pós pode acrescentar uma subida reta ou andar na altura em que está; o primeiro depois da troca
    /// parte de um ponto que o leitor não conhece e não vira movimento: basta o próximo começar ali.
    /// </summary>
    private static bool Rapid(IReadOnlyList<Move> read, ref int next, Point3 to)
    {
        int keep = next;
        if (next < read.Count && !Near(read[next].End, to) && Near(read[next].Start, to))
        {
            return true; // o rápido até aqui não virou movimento, e o próximo já parte dali: não pode ser pulado
        }

        for (; next < read.Count && read[next].IsRapid; next++)
        {
            Move r = read[next];
            if (Near(r.End, to))
            {
                next++;
                return true;
            }

            bool up = SameXY(r.Start, r.End) && r.End.Z >= r.Start.Z, level = Math.Abs(r.End.Z - r.Start.Z) <= EndTolerance;
            if (!up && !level)
            {
                break;
            }
        }

        if (next >= read.Count || Near(read[next].Start, to))
        {
            return true;
        }

        next = keep;
        return false;
    }

    /// <summary>Ciclo de furação: em cada ponto, na ordem, o corte é reto, começa na aproximação e chega ao fundo.</summary>
    private static string? Drilling(IReadOnlyList<Move> read, ref int next, DrillCycle cycle)
    {
        Point3? last = null;
        foreach (Point2 p in cycle.Points)
        {
            var hole = new Point3(Math.Round(p.X, 3), Math.Round(p.Y, 3), Math.Round(cycle.BottomZ, 3));
            if (last == hole)
            {
                continue;
            }

            last = hole;
            int? line = null;
            double bottom = double.PositiveInfinity, top = double.NegativeInfinity;
            for (; next < read.Count; next++)
            {
                Move r = read[next];
                if (r.IsRapid)
                {
                    bool up = SameXY(r.Start, r.End) && r.End.Z >= r.Start.Z;
                    if ((line is not null && r.LineNumber != line) || (!up && !SameXY(r.End, hole)))
                    {
                        break;
                    }

                    continue;
                }

                if (line is { } same && r.LineNumber != same)
                {
                    break;
                }

                if (!SameXY(r.Start, hole) || !SameXY(r.End, hole))
                {
                    return "um furo saiu em outro ponto";
                }

                line = r.LineNumber;
                if (r.End.Z < r.Start.Z && Math.Abs(r.Feed - Math.Round(cycle.Feed, 3)) > 0.001)
                {
                    return "o avanço do furo é outro";
                }

                bottom = Math.Min(bottom, Math.Min(r.Start.Z, r.End.Z));
                top = Math.Max(top, Math.Max(r.Start.Z, r.End.Z));
            }

            if (line is null)
            {
                return "falta um furo";
            }

            if (Math.Abs(bottom - hole.Z) > EndTolerance || Math.Abs(top - cycle.RetractZ) > EndTolerance)
            {
                return "o furo tem outra altura";
            }
        }

        return null;
    }

    /// <summary>G41, G42 e G40 na mesma ordem da trajetória: lado trocado corta a peça.</summary>
    private void MatchComp(JobBuild build)
    {
        List<string> wanted = [.. build.Operations.SelectMany(o => o.Moves).Where(m => m.Comp is not null)
            .Select(m => m.Comp switch { CutterComp.Left => "G41", CutterComp.Right => "G42", _ => "G40" })];
        string[] lines = build.Program.Split('\n');
        int next = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!MoveComp().IsMatch(lines[i]))
            {
                continue;
            }

            if (next >= wanted.Count || !lines[i].Contains(wanted[next], StringComparison.Ordinal))
            {
                Difference = new PathFinding("O programa não é a trajetória calculada: a compensação de raio está do outro lado", OperationOf(i + 1)) { Line = i + 1, Detail = $"linha {i + 1}" };
                return;
            }

            next++;
        }

        if (next < wanted.Count)
        {
            Difference = new PathFinding("O programa não é a trajetória calculada: falta ligar ou desligar a compensação de raio");
        }
    }

    // G40, G41 ou G42 junto com movimento; a linha de segurança do cabeçalho (G21 G17 G40…) não conta
    [GeneratedRegex(@"^(?!.*\bG17\b).*\bG4[012]\b")]
    private static partial Regex MoveComp();
}
