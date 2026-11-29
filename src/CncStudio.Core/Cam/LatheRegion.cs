using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>
/// TORNO-PERFIL-01: o pedaço do contorno que a operação de torneamento usina. Trechos numerados de 1 em diante, como na tela
/// (null = do primeiro / até o último); limites de Z opcionais (null = sem limite). Tudo null = perfil completo, como antes.
/// </summary>
public sealed record LatheRegion(int? From = null, int? To = null, double? ZFront = null, double? ZBack = null)
{
    public bool IsFull => From is null && To is null && ZFront is null && ZBack is null;
}

/// <summary>
/// Pedaço cortado: <see cref="Split"/> é o contorno com os pontos dos limites de Z já inseridos; <see cref="First"/> e
/// <see cref="Last"/> são índices (base 0) nele; <see cref="AtStart"/>/<see cref="AtEnd"/>: o pedaço encosta na ponta do contorno.
/// </summary>
public sealed record LatheRegionPiece(LatheProfile Split, int First, int Last, bool AtStart, bool AtEnd)
{
    public LatheProfile Piece => new([.. Split.Segments.Skip(First).Take(Last - First + 1)]);
}

public static class LatheRegions
{
    private const double Eps = 1e-6;
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public const string NotContiguous = "Os trechos escolhidos precisam ser seguidos.";
    public const string NoneInLimits = "Nenhum trecho dentro dos limites de Z.";
    public const string LimitsSwapped = "Z da frente precisa ser maior que o Z de trás.";
    public const string NoBore = "Modo interno sem furo no trabalho: abra um DXF com o furo.";
    public const string FrontGouge = "A entrada pela frente corta a peça: inclua os trechos anteriores.";

    /// <summary>Caixas marcadas na tela (números de 1 em diante) → primeiro e último; salteados = erro. Nenhuma marcada = null sem erro.</summary>
    public static (int From, int To)? FromChecked(IReadOnlyList<int> checkedNumbers, out string? error)
    {
        ArgumentNullException.ThrowIfNull(checkedNumbers);
        error = null;
        if (checkedNumbers.Count == 0)
        {
            return null;
        }

        var sorted = checkedNumbers.Distinct().Order().ToList();
        if (sorted[^1] - sorted[0] + 1 != sorted.Count)
        {
            error = NotContiguous;
            return null;
        }

        return (sorted[0], sorted[^1]);
    }

    /// <summary>Corta o contorno no pedaço escolhido; erro com motivo quando não dá.</summary>
    public static LatheRegionPiece? Cut(LatheProfile contour, LatheRegion region, bool isInternal, out string? error)
    {
        ArgumentNullException.ThrowIfNull(contour);
        ArgumentNullException.ThrowIfNull(region);
        error = null;
        int n = contour.Segments.Count;
        int from = region.From ?? 1, to = region.To ?? n;
        if (from > n || to > n)
        {
            error = $"Os trechos {Math.Max(from, n + 1)} a {Math.Max(to, from)} não existem no contorno ({n} trechos).";
            return null;
        }

        if (from < 1 || to < from)
        {
            error = NotContiguous;
            return null;
        }

        if (region.ZFront is { } zf && region.ZBack is { } zb && zf <= zb + Eps)
        {
            error = LimitsSwapped;
            return null;
        }

        // divide os trechos nos Z dos limites (o perfil anda sempre rumo à placa: cada trecho cruza um Z no máximo uma vez)
        var split = contour.Segments.Select((s, i) => (Seg: s, Index: i)).ToList();
        foreach (double z in new[] { region.ZFront, region.ZBack }.OfType<double>())
        {
            var next = new List<(Segment2 Seg, int Index)>();
            foreach ((Segment2 s, int i) in split)
            {
                if (SplitAt(s, z) is { } halves)
                {
                    next.Add((halves.A, i));
                    next.Add((halves.B, i));
                }
                else
                {
                    next.Add((s, i));
                }
            }

            split = next;
        }

        bool Inside((Segment2 Seg, int Index) x)
        {
            double mid = (x.Seg.Start.X + x.Seg.End.X) / 2;
            return x.Index >= from - 1 && x.Index <= to - 1
                && (region.ZFront is not { } f || mid <= f + Eps)
                && (region.ZBack is not { } b || mid >= b - Eps);
        }

        int first = split.FindIndex(x => Inside(x));
        int last = split.FindLastIndex(x => Inside(x));
        if (first < 0)
        {
            error = NoneInLimits;
            return null;
        }

        // a entrada vem pela frente no raio do começo do pedaço: nada da peça antes dele pode ficar no caminho
        double startR = split[first].Seg.Start.Y;
        foreach (Point2 q in split.Take(first).SelectMany(x => x.Seg.Sample(0.01)))
        {
            if (isInternal ? q.Y < startR - Eps : q.Y > startR + Eps)
            {
                error = FrontGouge;
                return null;
            }
        }

        var splitProfile = new LatheProfile([.. split.Select(x => x.Seg)]);
        return new LatheRegionPiece(splitProfile, first, last, first == 0, last == split.Count - 1);
    }

    /// <summary>Texto da linha Info: "trechos 2 a 5 (Z−1 a Z−45)" ou "perfil completo".</summary>
    public static string Describe(LatheProfile contour, LatheRegion? region, bool isInternal)
    {
        ArgumentNullException.ThrowIfNull(contour);
        if (region is null || region.IsFull)
        {
            return "perfil completo";
        }

        if (Cut(contour, region, isInternal, out _) is not { } piece)
        {
            return "trechos inválidos";
        }

        LatheProfile p = piece.Piece;
        int a = region.From ?? 1, b = region.To ?? contour.Segments.Count;
        string which = a == b ? $"trecho {a}" : $"trechos {a} a {b}";
        return $"{which} (Z{Z(p.Start.X)} a Z{Z(p.End.X)})";
    }

    private static string Z(double v) => (Math.Abs(v) < 5e-4 ? 0 : v).ToString("0.##", Br).Replace("-", "−", StringComparison.Ordinal);

    private static (Segment2 A, Segment2 B)? SplitAt(Segment2 s, double z)
    {
        double lo = Math.Min(s.Start.X, s.End.X), hi = Math.Max(s.Start.X, s.End.X);
        if (z <= lo + Eps || z >= hi - Eps)
        {
            return null;
        }

        if (!s.IsArc)
        {
            double t = (z - s.Start.X) / (s.End.X - s.Start.X);
            var p = new Point2(z, s.Start.Y + (t * (s.End.Y - s.Start.Y)));
            return (Segment2.Line(s.Start, p), Segment2.Line(p, s.End));
        }

        double r = s.Radius, dz = z - s.Center.X;
        double h = Math.Sqrt(Math.Max(0, (r * r) - (dz * dz)));
        foreach (double y in new[] { s.Center.Y + h, s.Center.Y - h })
        {
            var p = new Point2(z, y);
            if (OnArc(s, p))
            {
                return (Segment2.Arc(s.Start, p, s.Center, s.Ccw), Segment2.Arc(p, s.End, s.Center, s.Ccw));
            }
        }

        return null;
    }

    private static bool OnArc(Segment2 s, Point2 p)
    {
        double a0 = Math.Atan2(s.Start.Y - s.Center.Y, s.Start.X - s.Center.X);
        double a = Math.Atan2(p.Y - s.Center.Y, p.X - s.Center.X);
        double delta = s.Ccw ? a - a0 : a0 - a;
        delta = ((delta % (2 * Math.PI)) + (2 * Math.PI)) % (2 * Math.PI);
        return delta <= Math.Abs(s.Sweep) + 1e-9;
    }
}
