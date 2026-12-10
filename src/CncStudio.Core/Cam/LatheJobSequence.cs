using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>Estado da linha da Sequência: pronta, incompleta (campo vazio), erro do gerador ou desligada.</summary>
public enum LatheSequenceState { Ready, Incomplete, Error, Off }

/// <summary>
/// Uma linha da aba Sequência (TORNO-PERFIL-02). Velocidade: <see cref="SpeedIsRpm"/> diz se é rotação fixa (rpm) ou Vc (m/min);
/// null = campo vazio (amarelo). Avanço: um, ou dois no torneamento (desbaste e acabamento); na rosca o passo só para leitura.
/// </summary>
public sealed record LatheSequenceRow(
    int Index, string Operation, string Tool, double? Speed, bool SpeedIsRpm, double? Feed, double? FinishFeed, bool HasFinishFeed,
    double? Pitch, LatheSequenceState State, string StateText)
{
    /// <summary>O sangramento fica sempre por último (não arrasta para cima).</summary>
    public bool IsParting { get; init; }
}

/// <summary>Linhas, edição e resumo da aba Sequência do torno (TORNO-PERFIL-02). A edição devolve a operação nova; a tela guarda e desfaz.</summary>
public static class LatheJobSequence
{
    /// <summary>Campo da rotação da rosca (como na tela).</summary>
    public const string ThreadRpmField = "Rotação (fixa)";

    /// <summary>Campos de avanço por tipo (como na tela).</summary>
    public const string FeedField = "Avanço";
    public const string RoughFeedField = "Avanço do desbaste";
    public const string FinishFeedField = "Avanço do acabamento";

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<LatheSequenceRow> Rows(LatheJob job, double? maxRpm = null)
    {
        IReadOnlyList<LatheOpResult> items = LatheJobBuilder.BuildOperations(job, maxRpm);
        return [.. job.Operations.Select((s, i) => Row(i, s, items[i]))];
    }

    private static LatheSequenceRow Row(int i, LatheOperationSpec s, LatheOpResult r)
    {
        double? V(string field, double value) => s.MissingFields.Contains(field) ? null : value;
        bool noT = s.MissingFields.Contains(LatheJobInfo.ToolNumberField);
        string tool = noT ? "T?" : $"T{s.Tool.Number.ToString(CultureInfo.InvariantCulture)}" + (s.Tool.Name.Length > 0 ? " · " + s.Tool.Name : "");
        (double? speed, bool rpm) = Speed(s);
        (double? feed, double? finish, bool two) = s.Kind switch
        {
            LatheOpKind.Turning when s.Turning is { } t => (V(RoughFeedField, t.RoughFeed), V(FinishFeedField, t.FinishFeed), true),
            LatheOpKind.Facing when s.Facing is { } f => (V(FeedField, f.Feed), null, false),
            LatheOpKind.Drilling when s.Drill is { } d => (V(FeedField, d.Feed), null, false),
            LatheOpKind.Grooving when s.Groove is { } g => (V(FeedField, g.Feed), null, false),
            LatheOpKind.FaceGrooving when s.FaceGroove is { } fg => (V(FeedField, fg.Feed), null, false),
            LatheOpKind.Parting when s.Parting is { } p => (V(FeedField, p.Feed), null, false),
            _ => ((double?)null, (double?)null, false),
        };
        double? pitch = s.Kind == LatheOpKind.Threading && s.Thread is { } th ? V("Passo", th.Pitch) : null;
        (LatheSequenceState state, string text) = !s.Enabled ? (LatheSequenceState.Off, "Desligada")
            : LatheJobInfo.MissingError(s) is { } missing ? (LatheSequenceState.Incomplete, "Incompleta: " + missing)
            : r.Result is { Ok: false } bad ? (LatheSequenceState.Error, "Erro: " + (bad.Error ?? "não foi possível gerar"))
            : (LatheSequenceState.Ready, s.Kind == LatheOpKind.Parting ? "Pronta · sempre a última" : "Pronta");
        string name = s.Label.Length > 0 ? s.Label : LatheJobInfo.KindName(s);
        return new LatheSequenceRow(i, name, tool, speed, rpm, feed, finish, two, pitch, state, text) { IsParting = s.Kind == LatheOpKind.Parting };
    }

    /// <summary>Velocidade da operação: rotação da rosca, rotação fixa da ferramenta ou Vc (G96). Null = vazio.</summary>
    private static (double? Value, bool Rpm) Speed(LatheOperationSpec s)
    {
        if (s.Kind == LatheOpKind.Threading && s.Thread is { } th)
        {
            return (s.MissingFields.Contains(ThreadRpmField) ? null : th.Rpm, true);
        }

        bool rpm = s.Tool.Rpm > 0 && !s.MissingFields.Contains(LatheJobInfo.FixedRpmField);
        string field = rpm ? LatheJobInfo.FixedRpmField : LatheJobInfo.SurfaceSpeedField;
        return (s.MissingFields.Contains(field) ? null : rpm ? s.Tool.Rpm : s.Tool.SurfaceSpeed, rpm);
    }

    /// <summary>Velocidade nova (null = esvaziar: a operação fica Incompleta). Valor precisa ser maior que zero.</summary>
    public static LatheOperationSpec WithSpeed(LatheOperationSpec s, double? value)
    {
        if (value is { } v && !(double.IsFinite(v) && v > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A velocidade precisa ser maior que zero.");
        }

        if (s.Kind == LatheOpKind.Threading && s.Thread is { } th)
        {
            return LatheJobInfo.SetMissing(value is { } r ? s with { Thread = th with { Rpm = r } } : s, ThreadRpmField, value is null);
        }

        (_, bool rpm) = Speed(s);
        string field = rpm ? LatheJobInfo.FixedRpmField : LatheJobInfo.SurfaceSpeedField;
        LatheOperationSpec next = value is not { } x ? s : rpm ? s with { Tool = s.Tool with { Rpm = x } } : s with { Tool = s.Tool with { SurfaceSpeed = x } };
        return LatheJobInfo.SetMissing(next, field, value is null);
    }

    /// <summary>Avanço novo (null = esvaziar). <paramref name="finish"/>: o do acabamento (só no torneamento). Rosca: não muda.</summary>
    public static LatheOperationSpec WithFeed(LatheOperationSpec s, double? value, bool finish = false)
    {
        if (value is { } v && !(double.IsFinite(v) && v > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "O avanço precisa ser maior que zero.");
        }

        double x = value ?? 0;
        bool keep = value is null;
        (LatheOperationSpec next, string field) = s.Kind switch
        {
            LatheOpKind.Turning when s.Turning is { } t => finish
                ? (keep ? s : s with { Turning = t with { FinishFeed = x } }, FinishFeedField)
                : (keep ? s : s with { Turning = t with { RoughFeed = x } }, RoughFeedField),
            LatheOpKind.Facing when s.Facing is { } f => (keep ? s : s with { Facing = f with { Feed = x } }, FeedField),
            LatheOpKind.Drilling when s.Drill is { } d => (keep ? s : s with { Drill = d with { Feed = x } }, FeedField),
            LatheOpKind.Grooving when s.Groove is { } g => (keep ? s : s with { Groove = g with { Feed = x } }, FeedField),
            LatheOpKind.FaceGrooving when s.FaceGroove is { } fg => (keep ? s : s with { FaceGroove = fg with { Feed = x } }, FeedField),
            LatheOpKind.Parting when s.Parting is { } p => (keep ? s : s with { Parting = p with { Feed = x } }, FeedField),
            _ => (s, ""),
        };
        return field.Length == 0 ? s : LatheJobInfo.SetMissing(next, field, keep);
    }

    /// <summary>Rodapé: "10 operações · 9 prontas · 1 incompleta" (desligadas e erros só quando há).</summary>
    public static string Summary(IReadOnlyList<LatheSequenceRow> rows)
    {
        int Count(LatheSequenceState st) => rows.Count(r => r.State == st);
        var parts = new List<string> { rows.Count == 1 ? "1 operação" : $"{rows.Count} operações" };
        int ready = Count(LatheSequenceState.Ready), inc = Count(LatheSequenceState.Incomplete), err = Count(LatheSequenceState.Error), off = Count(LatheSequenceState.Off);
        parts.Add(ready == 1 ? "1 pronta" : $"{ready} prontas");
        if (inc > 0)
        {
            parts.Add(inc == 1 ? "1 incompleta" : $"{inc} incompletas");
        }

        if (err > 0)
        {
            parts.Add(err == 1 ? "1 com erro" : $"{err} com erro");
        }

        if (off > 0)
        {
            parts.Add(off == 1 ? "1 desligada" : $"{off} desligadas");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Número para a célula ("0,25"); vazio = "".</summary>
    public static string Text(double? v) => v is { } x ? x.ToString("0.###", Br) : "";
}

/// <summary>Cotas do desenho do torno (TORNO-PERFIL-02): só as que vêm dos dados; nada inventado.</summary>
public sealed record LatheSetupDims(double? PartLength, double? StockLength, double? FaceExtra, double? MaxDiameter, double? StockDiameter)
{
    /// <summary>Comprimento da peça (perfil), do bruto e o "+1 na face", o maior Ø da peça e o Ø do bruto. Null onde falta o dado.</summary>
    public static LatheSetupDims Of(LatheJob job)
    {
        LatheProfile? p = job.Profile;
        double? partLength = p is null ? null : p.Start.X - p.Segments.Min(g => Math.Min(g.Start.X, g.End.X));
        double? maxD = p is null ? null : 2 * p.Segments.Max(g => Math.Max(g.Start.Y, g.End.Y));
        double? extra = p is not null && job.Stock?.FaceZ is { } face ? face - p.Start.X : null;
        return new LatheSetupDims(partLength, job.Stock?.Length, extra, maxD, job.Stock?.Diameter);
    }
}
