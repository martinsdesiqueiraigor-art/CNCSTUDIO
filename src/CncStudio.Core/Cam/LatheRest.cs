namespace CncStudio.Core.Cam;

/// <summary>
/// TORNO-RESTO-01: faixa que a operação "Só o resto" corta. <see cref="Region"/> = limites de Z do resto; <see cref="StockDiameter"/> = Ø de
/// onde o ciclo entra (o ponto mais alto do perfil na faixa, por fora; o mais baixo, por dentro). <see cref="Angle"/>: o maior alcance
/// entre as operações anteriores. Com <see cref="Error"/>, não há o que cortar.
/// </summary>
public sealed record LatheRestPlan(LatheRegion? Region, double StockDiameter, IReadOnlyList<LatheRestArea> Rest, double Angle, IReadOnlyList<int> From, string? Error);

/// <summary>
/// TORNO-RESTO-01: alcance de uma operação de torneamento: o ângulo da pastilha (null = não conferido), o resto que ela deixa no pedaço
/// dela (<see cref="Left"/>) e, na "Só o resto", a faixa que ela corta (<see cref="Plan"/>). <see cref="HasUndercut"/>: o pedaço tem
/// rebaixo (algum trecho descendo rumo à placa).
/// </summary>
public sealed record LatheOpReach(LatheReachAngle? Angle, IReadOnlyList<LatheRestArea> Left, LatheRestPlan? Plan, bool HasUndercut);

public static class LatheRest
{
    public const string NoPrevious = "Só o resto: não há operação de torneamento ligada antes, do mesmo lado (externo ou interno).";

    public const string NothingLeft = "Só o resto: as operações anteriores já alcançam todo o perfil. Não há resto para cortar.";

    /// <summary>
    /// Resto deixado pelas operações de torneamento ligadas antes de <paramref name="index"/>, do mesmo lado e que não são "só o resto".
    /// Basta uma delas mergulhar (ou não ter o alcance conferido) para não sobrar resto. Os trechos e limites delas não entram: o resto
    /// é calculado no contorno inteiro.
    /// </summary>
    public static LatheRestPlan Of(LatheJob job, int index, LatheProfile contour)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(contour);
        bool inside = job.Operations[index].IsInternal;
        var prev = new List<(int Index, LatheReachAngle? Angle, LatheUndercut Mode)>();
        for (int i = 0; i < index; i++)
        {
            LatheOperationSpec o = job.Operations[i];
            if (o is { Enabled: true, Kind: LatheOpKind.Turning, Turning: { RestOnly: false } t } && o.IsInternal == inside)
            {
                prev.Add((i, LatheReach.MaxAngle(o.Tool), t.Undercut));
            }
        }

        if (prev.Count == 0)
        {
            return new LatheRestPlan(null, 0, [], 0, [], NoPrevious);
        }

        if (prev.Any(x => x.Mode == LatheUndercut.Plunge || x.Angle is null))
        {
            return new LatheRestPlan(null, 0, [], 0, [.. prev.Select(x => x.Index)], NothingLeft);
        }

        double best = prev.Max(x => x.Angle!.Degrees);
        LatheReachResult rr = LatheReach.Envelope(contour, best, inside);
        if (!rr.HasRest)
        {
            return new LatheRestPlan(null, 0, [], best, [.. prev.Select(x => x.Index)], NothingLeft);
        }

        double zf = rr.Rest.Max(r => r.ZFront), zb = rr.Rest.Min(r => r.ZBack);
        var radii = contour.Segments.SelectMany(g => g.Sample(0.01)).Where(q => q.X <= zf + 1e-6 && q.X >= zb - 1e-6).Select(q => q.Y).ToList();
        double r = inside ? radii.Min() : radii.Max();
        return new LatheRestPlan(new LatheRegion(ZFront: zf, ZBack: zb), 2 * r, rr.Rest, best, [.. prev.Select(x => x.Index)], null);
    }

    /// <summary>Alcance da operação <paramref name="index"/> (só torneamento com contorno); null nas outras.</summary>
    public static LatheOpReach? ForOperation(LatheJob job, int index)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (index < 0 || index >= job.Operations.Count || job.Operations[index] is not { Kind: LatheOpKind.Turning, Turning: { } t } s
            || job.ContourFor(s) is not { } contour)
        {
            return null;
        }

        LatheRestPlan? plan = t.RestOnly ? Of(job, index, contour) : null;
        LatheRegion? region = plan is { Error: null } ? plan.Region : t.Region;
        (double zf, double zb) = Range(contour, region, s.IsInternal);
        bool undercut = LatheReach.Within(LatheReach.Envelope(contour, 0, s.IsInternal).Rest, zf, zb).Count > 0;
        LatheReachAngle? angle = LatheReach.MaxAngle(s.Tool);
        IReadOnlyList<LatheRestArea> left = angle is null || !undercut ? [] : LatheReach.Within(LatheReach.Envelope(contour, angle.Degrees, s.IsInternal).Rest, zf, zb);
        return new LatheOpReach(angle, left, plan, undercut);
    }

    /// <summary>Z da frente e de trás do pedaço da operação (o contorno inteiro sem trechos nem limites).</summary>
    public static (double ZFront, double ZBack) Range(LatheProfile contour, LatheRegion? region, bool isInternal)
    {
        ArgumentNullException.ThrowIfNull(contour);
        if (region is { IsFull: false } r && LatheRegions.Cut(contour, r, isInternal, out _) is { } piece)
        {
            return (piece.Piece.Start.X, piece.Piece.End.X);
        }

        return (contour.Start.X, contour.End.X);
    }
}
