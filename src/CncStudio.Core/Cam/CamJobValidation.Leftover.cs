namespace CncStudio.Core.Cam;

/// <summary>Sobra no fim do programa para o Validar: o resultado, ou por que não deu para conferir (<paramref name="Problem"/>).
/// <paramref name="TopOnly"/>: eixo rotativo, só a vista de cima foi comparada.</summary>
public sealed record CamLeftoverCheck(CamLeftoverResult? End, string? Problem = null, bool TopOnly = false);

/// <summary>CAM-SOBRA-01: as linhas de sobra de material do Validar da fresa.</summary>
public static partial class CamJobValidation
{
    /// <summary><see cref="LatheCheckItem.Target"/> da linha que "Ver no 3D" mostra.</summary>
    public const string LeftoverTarget = "leftover";

    private const string LeftoverNote = "leftoverNote";

    /// <summary>A linha é da parte de sobra (vem antes das outras).</summary>
    public static bool IsLeftover(LatheCheckItem item) => item.Target?.StartsWith(LeftoverTarget, StringComparison.Ordinal) == true;

    /// <summary><see cref="LatheCheckItem.Target"/> da linha que pede o mínimo.</summary>
    public const string LeftoverMinTarget = "leftoverMin";

    /// <summary>As linhas de sobra: vêm antes das outras.</summary>
    private static List<LatheCheckItem> Leftover(CamJob job, CamLeftoverCheck check)
    {
        if (check.End is not { } end)
        {
            return [new LatheCheckItem(LatheCheckState.Warning, $"Sobra: não conferida{(check.Problem is { Length: > 0 } why ? $" ({char.ToLowerInvariant(why[0])}{why[1..].TrimEnd('.')})" : "")}", LeftoverNote)];
        }

        var list = new List<LatheCheckItem>();
        double? min = job.LeftoverMin;
        if (min is null && end.Operations.Count > 0)
        {
            list.Add(new LatheCheckItem(LatheCheckState.Warning, "Sobra: digite a altura mínima para avisar", LeftoverMinTarget));
        }
        else if (min < end.CellSize)
        {
            list.Add(new LatheCheckItem(LatheCheckState.Warning, $"Sobra: a simulação mede a partir de {end.CellSize.ToString("0.00", Br)} mm; mais fina que isso não aparece", LeftoverMinTarget));
        }

        foreach (LeftoverRegion o in end.Operations)
        {
            string text = $"Op. {o.Operation + 1} · {Name(job.Operations[o.Operation])}: {(o.Volume < 1.5 ? "sobra" : "sobram")} {Volume(o.Volume)}, até {Mm(o.Height)} mm de altura "
                + $"(X {Mm(o.MinX)} a {Mm(o.MaxX)} · Y {Mm(o.MinY)} a {Mm(o.MaxY)})";
            list.Add(new LatheCheckItem(min is { } m && o.Height > m ? LatheCheckState.Warning : LatheCheckState.Info, text, LeftoverTarget, o.Operation));
        }

        if (end.Clean.Count > 0)
        {
            string which = end.Clean.Count == 1
                ? $"{end.Clean[0] + 1} · {Name(job.Operations[end.Clean[0]])}"
                : string.Join(", ", end.Clean.SkipLast(1).Select(i => i + 1)) + $" e {end.Clean[^1] + 1}";
            list.Add(new LatheCheckItem(LatheCheckState.Ok, $"Op. {which}: sem sobra medida", LeftoverNote));
        }

        if (check.TopOnly)
        {
            list.Add(new LatheCheckItem(LatheCheckState.Info, "Eixo rotativo: a sobra foi conferida só na vista de cima.", LeftoverNote));
        }

        if (end.OutsideVolume >= 1)
        {
            list.Add(new LatheCheckItem(LatheCheckState.Info, $"{Volume(end.OutsideVolume)} acima da peça 3D ficam fora das operações deste trabalho. Só informação.", LeftoverNote));
        }

        return list;
    }

    private static string Name(CamOperationSpec s) => s.Label.Length > 0 ? s.Label : CamJobInfo.KindName(s);

    private static string Mm(double v) => Math.Round(v, 1).ToString("0.#", Br);

    private static string Volume(double mm3) => mm3 >= 1000 ? (mm3 / 1000).ToString("0.0", Br) + " cm³" : mm3.ToString("0", Br) + " mm³";
}
