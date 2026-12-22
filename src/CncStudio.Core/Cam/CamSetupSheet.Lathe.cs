using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>Folha de setup do torno (CAM-FOLHA-01), com a mesma página da fresa.</summary>
public static partial class CamSetupSheet
{
    /// <summary>Folha do torno. As ferramentas vêm da cópia guardada em cada operação (a mesma que o programa leva).</summary>
    public static string Lathe(LatheJob job, string? machineName, IReadOnlyDictionary<int, TimeSpan?> times,
        IReadOnlyList<LatheCheckItem> checks, DateTime generated)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(checks);
        var on = job.Operations.Select((s, i) => (Spec: s, Index: i)).Where(o => o.Spec.Enabled).ToList();
        IReadOnlyList<LatheOpResult> built = LatheJobBuilder.BuildOperations(job);
        double shift = LatheZero.Shift(job);

        HandoffStock? bar = CamHandoff.LatheStockInProgram(job);
        string? stock = CamHandoffProgram.LatheStockNote(bar) is { } note
            ? note["BRUTO ".Length..].Replace("D", "Ø").Replace(" X ", " × ").Replace(" EM Z", " mm · face em Z") : null;
        var part = new List<(string, string?)>
        {
            ("Bruto", stock),
            ("Material", null),
            ("Máquina", machineName),
            ("Fixação", job.Fixation is { } f ? LatheFixation.Title(f)["Fixação: ".Length..] : null),
            ("Zero", LatheJobInfo.OriginTitle(job)),
            ("Tempo", Total(on.Select(o => times.GetValueOrDefault(o.Index)))),
        };

        var tools = on.Select(o => o.Spec.Tool).DistinctBy(t => (t.Number, t.F, t.Name)).OrderBy(t => t.Number).Select(t => new string?[]
        {
            "T" + t.Number, t.F is { } a ? "F" + a : null, Some(t.Name), Some(t.IsoCode ?? ""), Opt(t.NoseRadius), Some(t.HolderCode ?? ""),
            (t.Offset ?? t.Number).ToString(CultureInfo.InvariantCulture), Opt(t.Diameter),
        }).ToList();

        var ops = on.Select((o, n) =>
        {
            LatheOperationSpec s = o.Spec;
            LatheOperation? op = built[o.Index].Result?.Operation is { } made ? LatheZero.Apply(made, shift) : null;
            return new string?[]
            {
                (n + 1).ToString(Br), s.Label.Length > 0 ? s.Label : LatheJobInfo.KindName(s), "T" + s.Tool.Number,
                Speed(s), Feed(s), op is null ? null : LowestZ(op), Time(times.GetValueOrDefault(o.Index)),
            };
        }).ToList();

        string subtitle = $"Torno · {job.Dialect} · programa {job.ProgramNumber?.ToString(CultureInfo.InvariantCulture) ?? NotInformed} · {LatheJobInfo.WorkOffsetName(job.WorkOffset)}";
        return Page(job.Name, subtitle, part, LatheDrawing(job, -shift),
            ["T", "F", "Ferramenta", "Pastilha", "Raio", "Suporte", "Corretor", "Ø"], tools,
            ["#", "Operação", "T", "Velocidade", "Avanço (mm/rot)", "Menor Z", "Tempo"], ops, checks, generated);
    }

    private static string? Speed(LatheOperationSpec s) =>
        s.Kind == LatheOpKind.Threading && s.Thread is { } th ? $"{N(th.Rpm)} rpm"
        : s.Tool.Rpm > 0 ? $"{N(s.Tool.Rpm)} rpm"
        : s.Tool.SurfaceSpeed > 0 ? $"{N(s.Tool.SurfaceSpeed)} m/min (máx {N(s.Tool.MaxRpm)} rpm)" : null;

    private static string? Feed(LatheOperationSpec s) => s.Kind switch
    {
        LatheOpKind.Turning => s.Turning is { } t ? string.Join(" / ", new[] { t.Rough ? "desb. " + N(t.RoughFeed) : null, t.Finish ? "acab. " + N(t.FinishFeed) : null }.OfType<string>()) : null,
        LatheOpKind.Facing => Opt(s.Facing?.Feed),
        LatheOpKind.Drilling => Opt(s.Drill?.Feed),
        LatheOpKind.Threading => s.Thread is { } th ? "passo " + N(th.Pitch) : null,
        LatheOpKind.Grooving => Opt(s.Groove?.Feed),
        LatheOpKind.FaceGrooving => Opt(s.FaceGroove?.Feed),
        _ => Opt(s.Parting?.Feed),
    };

    /// <summary>Menor Z que o programa corta nesta operação, já com o zero escolhido.</summary>
    private static string? LowestZ(LatheOperation op)
    {
        var z = op.Moves.Where(m => m.Kind != MoveKind.Rapid).Select(m => m.Z).ToList();
        if (op.Cycle is { } c)
        {
            z.AddRange(c.Profile.Segments.SelectMany(s => s.Sample(0.05)).Select(p => p.X));
        }

        if (op.Thread is { } t)
        {
            z.Add(t.EndZ);
        }

        return z.Count == 0 ? null : N(z.Min());
    }

    /// <summary>Meia seção e o espelho dela (Z na horizontal), com o zero do programa no eixo.</summary>
    private static string LatheDrawing(LatheJob job, double zeroZ)
    {
        var lines = new List<List<(double X, double Y)>>();
        foreach (LatheProfile p in new[] { job.Profile, job.Bore, job.FaceProfile }.OfType<LatheProfile>())
        {
            var half = p.Segments.SelectMany(s => s.Sample(0.05)).Select(q => (q.X, q.Y)).ToList();
            lines.Add(half);
            lines.Add(half.Select(q => (q.X, -q.Y)).ToList());
        }

        return lines.Count == 0 ? "" : Drawing(lines, (zeroZ, 0), LatheJobInfo.WorkOffsetName(job.WorkOffset));
    }
}
