namespace CncStudio.Core.Cam;

/// <summary>Operação que a escolha permite criar.</summary>
public sealed record LatheGeoChoice(LatheOpKind Kind, bool Internal, string Label);

/// <summary>
/// CAM-GEOM-01: da geometria escolhida para os campos da operação. Só entra o que o desenho diz; ferramenta, passo da rosca, avanço e o resto
/// continuam vazios para o usuário.
/// </summary>
public static class LatheFromGeometry
{
    private const double Near = 0.005;

    /// <summary>Preenche os campos da operação com a geometria. Devolve a operação nova ou o motivo de não servir.</summary>
    /// <remarks>O torneamento marca trechos seguidos: use <see cref="Turning"/>. <paramref name="partBackZ"/>: Z de trás da peça; com ele, o furo que
    /// chega lá é passante e a ponta da broca escolhida soma no Z do fundo.</remarks>
    public static (LatheOperationSpec? Spec, string? Why) Fill(LatheOperationSpec s, LatheGeoItem item, double? partBackZ = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(item);
        if (item.Group == LatheGeoGroup.NotTurned)
        {
            return (null, NotTurned);
        }

        bool cylinder = item.Shape == LatheGeoShape.Cylinder && item.Contour == (s.IsInternal ? LatheContourKind.Bore : LatheContourKind.Outside);
        string where = s.IsInternal ? "do furo" : "de fora";
        switch (s.Kind)
        {
            case LatheOpKind.Facing when s.Facing is { } f:
                return item.IsFront ? (Set(s with { Facing = f with { FinalFaceZ = item.ZFront } }, "Z da face pronta"), null)
                    : (null, "Faceamento: clique na face da frente.");
            case LatheOpKind.Drilling when s.Drill is { } d:
                return item.Contour == LatheContourKind.Bore ? (Set(s with { Drill = d with { BottomZ = DrillBottom(s.Tool, item.ZBack, partBackZ) } }, "Z do fundo"), null)
                    : (null, "Furação: clique no furo do centro.");
            case LatheOpKind.Parting when s.Parting is { } p:
                return item.IsBack ? (Set(s with { Parting = p with { CutZ = item.ZBack } }, "Z do corte"), null)
                    : (null, "Sangramento: clique na face de trás.");
            case LatheOpKind.Grooving when s.Groove is { } g:
                return cylinder ? (Set(s with { Groove = g with { BottomDiameter = R(item.Diameter), ZStart = item.ZFront, Width = R(item.ZFront - item.ZBack) } },
                    "Ø do fundo do canal", "Z da parede de cima", "Largura do canal"), null) : (null, $"Canal: clique no diâmetro do fundo, {where}.");
            case LatheOpKind.Threading when s.Thread is { } t:
                if (!cylinder)
                {
                    return (null, $"Rosca: clique num diâmetro {where}.");
                }

                // rosca interna: o desenho mostra o furo, que não é o Ø nominal; ele continua para o usuário digitar
                return s.IsInternal ? (Set(s with { Thread = t with { StartZ = item.ZFront, EndZ = item.ZBack } }, "Z do início", "Z do fim"), null)
                    : (Set(s with { Thread = t with { MajorDiameter = R(item.Diameter), StartZ = item.ZFront, EndZ = item.ZBack } }, "Ø nominal (crista)", "Z do início", "Z do fim"), null);
            case LatheOpKind.FaceGrooving:
                return (null, "Canal de face: digite as medidas nos campos.");
            default:
                return (null, "Esta operação não usa a geometria do desenho.");
        }
    }

    /// <summary>Comprimento da ponta (mm) da broca escolhida; 0 sem broca ou sem o Ø ou o ângulo no banco (nada suposto).</summary>
    public static double TipLength(LatheTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        return tool is { Type: BankToolType.Drill, Diameter: { } d, TipAngle: > 0 and < 180 and { } a } ? d / 2 / Math.Tan(a * Math.PI / 360) : 0;
    }

    private static double DrillBottom(LatheTool tool, double holeBackZ, double? partBackZ) =>
        partBackZ is { } back && Math.Abs(holeBackZ - back) < Near ? R(holeBackZ - TipLength(tool)) : holeBackZ;

    /// <summary>
    /// Broca trocada: se o Z do fundo era o de trás da peça (com ou sem a ponta da broca anterior), o furo é passante e o Z passa a somar a
    /// ponta da nova. Outro Z, digitado, fica como está.
    /// </summary>
    public static LatheOperationSpec WithDrillTip(LatheOperationSpec before, LatheOperationSpec after, double? partBackZ)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (after.Kind != LatheOpKind.Drilling || after.Drill is not { } d || partBackZ is not { } back || after.MissingFields.Contains("Z do fundo")
            || (Math.Abs(d.BottomZ - back) >= Near && Math.Abs(d.BottomZ - (back - TipLength(before.Tool))) >= Near))
        {
            return after;
        }

        return after with { Drill = d with { BottomZ = DrillBottom(after.Tool, back, back) } };
    }

    public const string NotTurned = "Fora do centro de giro: o torno não faz.";

    /// <summary>Torneamento com os trechos dados (seguidos e do contorno dele).</summary>
    public static (LatheOperationSpec? Spec, string? Why) Turning(LatheOperationSpec s, IReadOnlyList<LatheGeoItem> items)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(items);
        LatheContourKind kind = s.IsInternal ? LatheContourKind.Bore : LatheContourKind.Outside;
        if (s.Turning is not { } t || items.Count == 0 || items.Any(i => i.Contour != kind))
        {
            return (null, s.IsInternal ? "Escolha trechos do furo." : "Escolha trechos do contorno de fora.");
        }

        return LatheRegions.FromChecked([.. items.Select(i => i.Number)], out string? error) is { } range
            ? (s with { Turning = t with { Region = (t.Region ?? new LatheRegion()) with { From = range.From, To = range.To } } }, null) : (null, error);
    }

    /// <summary>Operações que a escolha permite, a mais comum primeiro.</summary>
    public static IReadOnlyList<LatheGeoChoice> Choices(IReadOnlyList<LatheGeoItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0 || items.Any(i => i.Group == LatheGeoGroup.NotTurned))
        {
            return [];
        }

        if (items.Count == 1 && items[0].IsFront)
        {
            return [new(LatheOpKind.Facing, false, "Faceamento")];
        }

        if (items.Count == 1 && items[0].IsBack)
        {
            return [new(LatheOpKind.Parting, false, "Sangramento")];
        }

        bool bore = items.All(i => i.Contour == LatheContourKind.Bore);
        if ((!bore && items.Any(i => i.Contour != LatheContourKind.Outside)) || LatheRegions.FromChecked([.. items.Select(i => i.Number)], out _) is null)
        {
            return [];
        }

        var list = new List<LatheGeoChoice> { new(LatheOpKind.Turning, bore, bore ? "Torneamento interno" : "Torneamento externo") };
        if (items.Count == 1)
        {
            if (bore)
            {
                list.Add(new(LatheOpKind.Drilling, false, "Furação"));
            }

            if (items[0].Shape == LatheGeoShape.Cylinder)
            {
                list.Add(new(LatheOpKind.Grooving, bore, bore ? "Canal interno" : "Canal radial"));
                list.Add(new(LatheOpKind.Threading, bore, bore ? "Rosca interna" : "Rosca externa"));
            }
        }

        return list;
    }

    /// <summary>Operação nova com a geometria já marcada e o resto vazio (nem a ferramenta da operação anterior vem junto).</summary>
    public static (LatheOperationSpec? Spec, string? Why) Create(LatheGeoChoice choice, IReadOnlyList<LatheGeoItem> items, LatheJobStock? stock, double? partBackZ = null)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(items);
        LatheOperationSpec blank = LatheJobInfo.NewBlank(choice.Kind, choice.Internal, null, stock);
        return choice.Kind == LatheOpKind.Turning ? Turning(blank, items) : items.Count == 1 ? Fill(blank, items[0], partBackZ) : (null, "Escolha um trecho só.");
    }

    /// <summary>A operação usa esta geometria (o trecho marcado, ou os campos iguais às medidas dela).</summary>
    public static bool Uses(LatheJob job, LatheOperationSpec s, LatheGeoItem item)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(item);
        bool Has(string field) => !s.MissingFields.Contains(field);
        static bool Same(double a, double b) => Math.Abs(a - b) < Near;
        bool cylinder = item.Shape == LatheGeoShape.Cylinder && item.Contour == (s.IsInternal ? LatheContourKind.Bore : LatheContourKind.Outside);
        switch (s.Kind)
        {
            case LatheOpKind.Turning when s.Turning is { } t:
                LatheProfile? contour = job.ContourFor(s);
                LatheContourKind kind = s.IsInternal && job.Bore is not null ? LatheContourKind.Bore : LatheContourKind.Outside;
                return contour is not null && item.Contour == kind && item.Number >= (t.Region?.From ?? 1) && item.Number <= (t.Region?.To ?? contour.Segments.Count)
                    && !(item.ZBack >= (t.Region?.ZFront ?? double.MaxValue) - Near) && !(item.ZFront <= (t.Region?.ZBack ?? double.MinValue) + Near);
            case LatheOpKind.Facing when s.Facing is { } f:
                return item.IsFront && Has("Z da face pronta") && Same(f.FinalFaceZ, item.ZFront);
            case LatheOpKind.Drilling when s.Drill is { } d:
                return item.Contour == LatheContourKind.Bore && Has("Z do fundo") && d.BottomZ <= item.ZBack + Near;
            case LatheOpKind.Parting when s.Parting is { } p:
                return item.IsBack && Has("Z do corte") && Same(p.CutZ, item.ZBack);
            case LatheOpKind.Grooving when s.Groove is { } g:
                return cylinder && Has("Ø do fundo do canal") && Has("Z da parede de cima") && Same(g.BottomDiameter, item.Diameter) && Same(g.ZStart, item.ZFront);
            case LatheOpKind.Threading when s.Thread is { } th:
                return cylinder && Has("Z do início") && Has("Z do fim") && Same(th.StartZ, item.ZFront) && Same(th.EndZ, item.ZBack)
                    && (s.IsInternal || (Has("Ø nominal (crista)") && Same(th.MajorDiameter, item.Diameter)));
            default:
                return false;
        }
    }

    /// <summary>Números (de 1 em diante) das operações que usam a geometria.</summary>
    public static IReadOnlyList<int> UsedIn(LatheJob job, LatheGeoItem item)
    {
        ArgumentNullException.ThrowIfNull(job);
        return [.. job.Operations.Index().Where(o => Uses(job, o.Item, item)).Select(o => o.Index + 1)];
    }

    private static double R(double v) => Math.Round(v, 4);

    private static LatheOperationSpec Set(LatheOperationSpec s, params string[] fields) => fields.Aggregate(s, (x, f) => LatheJobInfo.SetMissing(x, f, false));
}
