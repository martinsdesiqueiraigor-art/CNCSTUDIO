using System.Globalization;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam;

/// <summary>
/// CONFERIDOR-01: o conferidor único de percurso. Olha o movimento inteiro já calculado e responde às perguntas de
/// <see cref="PathQuestion"/>. É a segunda barreira: os geradores continuam recusando o que sabem que não serve.
/// </summary>
public static partial class PathCheck
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => Math.Round(v, 3).ToString("0.###", Br);

    /// <summary>Milímetro com uma casa; abaixo de 1 mm, duas.</summary>
    private static string Mm(double v) => v.ToString(v < 0.995 ? "0.##" : "0.#", Br);

    internal static string At(Point3 p) => $"X{N(p.X)} Y{N(p.Y)} Z{N(p.Z)}";

    /// <summary>
    /// Rápido no material. <paramref name="states"/>: o bruto por operação. <paramref name="lines"/>: linhas dos G00 no material na simulação
    /// do programa inteiro (null = não simulado). <paramref name="operationOf"/>: de que operação é a linha.
    /// </summary>
    public static PathAnswer Rapid(IReadOnlyList<CamStockState>? states, IReadOnlyList<int>? lines, Func<int, int?>? operationOf = null)
    {
        var found = new List<PathFinding>();
        foreach (CamStockState s in (states ?? []).Where(s => s.RapidHits > 0))
        {
            int? line = lines?.Where(l => operationOf?.Invoke(l) == s.Index).Select(l => (int?)l).FirstOrDefault();
            string where = s.RapidPoint is { } p ? "ex.: " + At(p) + (line is { } at ? $", linha {at}" : "") : "";
            found.Add(new PathFinding($"{(s.RapidHits == 1 ? "G00 entra" : $"{s.RapidHits} G00 entram")} no material: confira a ordem das operações ou as alturas", s.Index)
            {
                Line = line, Point = s.RapidPoint, Detail = where.Length > 0 ? where : null,
            });
        }

        // só a simulação do programa inteiro acusou (ex.: entre uma operação e outra)
        if (lines is { Count: > 0 } && found.Count == 0)
        {
            found.AddRange(lines.GroupBy(l => operationOf?.Invoke(l)).Select(g => new PathFinding(
                $"G00 no material: {g.Count()} (linha{(g.Count() > 1 ? "s" : "")} {string.Join(", ", g.Take(5))}{(g.Count() > 5 ? "…" : "")})", g.Key) { Line = g.First() }));
        }

        return new PathAnswer(PathQuestion.Rapid) { Findings = found, Unchecked = lines is null ? "G00 no material: não conferido" : null };
    }

    /// <summary>CAM-SUPORTE-01: o porta contra o material (<see cref="CamStockTimeline.CheckHolder"/>); sem dado nunca vira ✓.</summary>
    /// <param name="complete">Falso = falta completar alguma operação: as que ficaram sem material simulado são dessa falta.</param>
    public static PathAnswer Holder(IReadOnlyList<CamHolderResult>? results, bool complete = true)
    {
        if (results is null)
        {
            return new PathAnswer(PathQuestion.Holder) { Unchecked = "Porta-ferramenta não conferido" };
        }

        PathFinding[] hit = [.. results.Where(r => r.State == CamHolderState.Hit).Select(r => new PathFinding("Porta-ferramenta encosta no material", r.Index))];
        // uma linha só para o que falta, com os F (a lista por operação encheria o painel)
        CamHolderResult[] unknown = [.. results.Where(r => r.State == CamHolderState.NoData && r.Missing!.StartsWith('F'))];
        int[] blind = [.. results.Where(r => complete && r.State == CamHolderState.NoState).Select(r => r.Index + 1)];
        string? data = unknown.Length == 0 ? null
            : "falta " + string.Join("; ", unknown.Select(r => r.Missing!.Split(": ")).GroupBy(m => m[1]).Select(g => $"{g.Key} ({Range([.. g.Select(m => m[0]).Distinct()])})"));
        string? why = blind.Length == 0 ? data
            : $"{(data is null ? "" : data + "; ")}sem material simulado na op. {string.Join(", ", blind)}";
        why ??= results.Any(r => r.State == CamHolderState.NoState) ? "complete o trabalho" : null;
        return new PathAnswer(PathQuestion.Holder) { Findings = hit, Unchecked = why is null ? null : "Porta não conferido: " + why, ToolData = data is not null };
    }

    /// <summary>"F1 a F6" quando seguidos (três ou mais); senão "F1, F3 e F6".</summary>
    private static string Range(string[] names)
    {
        int[] n = [.. names.Select(x => int.TryParse(x.AsSpan(1), out int v) ? v : -1).Order()];
        string letter = names[0][..1];
        return n.Length == 1 ? letter + n[0]
            : n.Length > 2 && n[^1] - n[0] == n.Length - 1 ? $"{letter}{n[0]} a {letter}{n[^1]}"
            : string.Join(", ", n.SkipLast(1).Select(v => letter + v)) + $" e {letter}{n[^1]}";
    }

    /// <summary>
    /// Confere o trabalho inteiro. <paramref name="part"/>: a peça 3D na posição (null = sem ela). Demora: chamar fora da tela, com uma cópia
    /// do trabalho. Prende <paramref name="timeline"/> enquanto usa o material dele.
    /// </summary>
    public static PathReport Run(CamJob job, JobBuild build, MachineProfile? machine, ToolBank? bank, CamStockTimeline? timeline, TriangleMesh? part,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(build);
        IReadOnlyList<CamHolderResult>? holder = null;
        if (timeline is not null)
        {
            lock (timeline)
            {
                holder = timeline.CheckHolder(job, bank, cancel);
            }
        }

        if (build.Program.Length == 0)
        {
            return new PathReport([Rapid(timeline?.States, null), Holder(holder, build.Ok), .. NotYet(job)]);
        }

        CamHandoff handoff = CamHandoff.Create(job, build.Program, machine, bank);
        PathProgram program = PathProgram.Read(job, build, handoff);
        (IReadOnlyList<int>? lines, PathAnswer plunge) = Simulated(job, build.Program, program, handoff, cancel);
        PathAnswer rapid = Rapid(timeline?.States, lines, program.OperationOf);
        if (program.Analysis.Rotary.Doubt is { } doubt)
        {
            rapid = rapid with { Unchecked = $"G00 no material: não conferido ({doubt})" };
        }

        return new PathReport([rapid, Cut(job, program, handoff, part, cancel), SameAsProgram(job, program), plunge, Holder(holder, build.Ok), .. NotYet(job)]);
    }

    /// <summary>Fixação e giro da peça: a primeira versão diz que não confere, com o motivo.</summary>
    private static IEnumerable<PathAnswer> NotYet(CamJob job)
    {
        // sem fixação escolhida a lista já pede para escolher
        if (job.Fixture is { } fixture)
        {
            yield return new PathAnswer(PathQuestion.Fixture) { Unchecked = $"{JobFixture.NameOf(fixture.Kind) ?? "Fixação"}: não conferido (o trabalho não tem as medidas dela)" };
        }

        if (job.Operations.Any(o => o.Enabled && Turned(o)))
        {
            yield return new PathAnswer(PathQuestion.Rotary) { Unchecked = "Giro do 4º eixo: não conferido (mesa, fixação, porta e cabeçote não entram na simulação; confira o giro livre e rode primeiro no ar)" };
        }
    }

    /// <summary>A operação trabalha com a peça girada.</summary>
    private static bool Turned(CamOperationSpec s) => s.Face is not null || s.Kind == JobOpKind.WrapText;

    /// <summary>"op. 9" ou "op. 2, 5 e 9".</summary>
    private static string Ops(IEnumerable<int> indexes)
    {
        int[] n = [.. indexes.Distinct().Order().Select(i => i + 1)];
        return "op. " + (n.Length == 1 ? $"{n[0]}" : string.Join(", ", n.SkipLast(1)) + $" e {n[^1]}");
    }
}
