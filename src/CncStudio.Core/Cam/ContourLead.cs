namespace CncStudio.Core.Cam;

/// <summary>Parede que a entrada e a saída não podem cortar. <see cref="Inside"/>: a fresa trabalha por dentro dela.</summary>
internal readonly record struct LeadWall(Contour Contour, bool Inside);

/// <summary>
/// CAM-CRITICOS-02 (A2): confere o arco de entrada e de saída do contorno contra a peça. O arco parte do meio do trecho mais longo e,
/// num rasgo estreito ou num furo pouco maior que a fresa, chegava à parede oposta sem ninguém ver. Aqui o caminho do centro da
/// fresa é medido até as paredes; quem não cabe é recusado com o raio que cabe.
/// </summary>
internal sealed class ContourLead
{
    /// <summary>Invasão aceita (mm): erro da amostra e da casa decimal do desenho.</summary>
    private const double Tolerance = 0.01;

    /// <summary>Menor raio que vale a pena sugerir (mm).</summary>
    private const double Smallest = 0.1;

    private readonly Point2 _p0;
    private readonly Point2 _toCenter;
    private readonly bool _ccw;
    private readonly double _r;
    private readonly bool _comp;
    private readonly bool _exitOnly;
    private readonly List<(Contour Contour, bool Inside, List<Point2> Polygon)> _walls;

    /// <param name="path">Percurso, começando onde a fresa entra.</param>
    /// <param name="toolRadius">Distância do centro à parede: o raio da fresa (no chanfro, a do eixo até a aresta).</param>
    /// <param name="comp">Compensação no controle: o percurso é a peça, e o centro anda a um raio dela.</param>
    /// <param name="exitOnly">Entrada em rampa: só a saída é em arco.</param>
    public ContourLead(Contour path, bool toolLeft, double toolRadius, bool comp, bool exitOnly, IEnumerable<LeadWall> walls)
    {
        _p0 = path.Segments[0].Start;
        Point2 t = path.Segments[0].StartTangent;
        _toCenter = toolLeft ? new Point2(-t.Y, t.X) : new Point2(t.Y, -t.X);
        _ccw = toolLeft;
        _r = toolRadius;
        _comp = comp;
        _exitOnly = exitOnly;
        _walls = [.. walls.Select(w => (w.Contour, w.Inside, w.Contour.Sample(0.002)))];
    }

    /// <summary>Por que a entrada de raio <paramref name="lead"/> não serve (null = serve).</summary>
    public string? Refusal(double lead)
    {
        double deep = Invasion(lead);
        if (deep <= Tolerance)
        {
            return null;
        }

        string what = _exitOnly ? "o arco de saída" : "o arco de entrada ou de saída";
        return $"O raio de entrada de {lead:0.##} mm não cabe aqui: {what} entraria {Math.Max(deep, 0.01):0.##} mm na peça. "
            + (Largest(lead) is { } fits ? $"Use até {fits:0.##} mm." : _comp ? "Com compensação no controle nenhum raio cabe: use o percurso já deslocado ou uma ferramenta menor." : "Nenhum raio cabe: use uma ferramenta menor.");
    }

    /// <summary>Maior raio que cabe, até <paramref name="wanted"/> (duas casas, para baixo); null = nenhum.</summary>
    public double? Largest(double wanted)
    {
        if (Invasion(wanted) <= Tolerance)
        {
            return wanted;
        }

        double least = _comp ? _r + 0.01 : Smallest; // com compensação, o arco tem de ser maior que a fresa
        double coarse = Math.Max(0.1, wanted / 100);
        for (double x = wanted - coarse; x > least - coarse; x -= coarse)
        {
            double low = Math.Max(x, least);
            if (Invasion(low) > Tolerance)
            {
                continue;
            }

            // entre o que cabe e o passo de cima, que não cabe
            double high = low + coarse;
            while (high - low > 0.001)
            {
                double middle = (low + high) / 2;
                (low, high) = Invasion(middle) <= Tolerance ? (middle, high) : (low, middle);
            }

            double rounded = Math.Floor((low * 100) + 1e-6) / 100;
            // a folga da conferência não entra no raio sugerido: 2,01 num vão de 2 vira 2
            double clean = Math.Floor((low - Tolerance) * 10 + 0.05) / 10;
            return clean >= least && low - clean <= 0.03 && Invasion(clean) <= Tolerance ? clean : rounded >= least ? rounded : low;
        }

        return null;
    }

    /// <summary>Quanto a fresa entra na peça com este raio (mm; negativo ou zero = não entra).</summary>
    private double Invasion(double lead)
    {
        double worst = double.NegativeInfinity;
        foreach (Point2 p in Centers(lead))
        {
            foreach ((Contour contour, bool inside, List<Point2> polygon) in _walls)
            {
                double d = contour.ClosestPoint(p).Point.DistanceTo(p);
                worst = Math.Max(worst, CamOperations.PointInside(polygon, p) == inside ? _r - d : d <= Tolerance ? _r : _r + d);
            }
        }

        return worst;
    }

    /// <summary>Por onde passa o centro da fresa na entrada e na saída.</summary>
    private IEnumerable<Point2> Centers(double lead)
    {
        Point2 center = _p0 + (_toCenter * lead);
        Point2 arm = _toCenter * -(_comp ? lead - _r : lead);
        int steps = Math.Clamp((int)Math.Ceiling(lead * Math.PI / 2 / 0.1), 16, 256);
        for (int i = _exitOnly ? 0 : -steps; i <= steps; i++)
        {
            double a = Math.PI / 2 * i / steps * (_ccw ? 1 : -1);
            (double sin, double cos) = Math.SinCos(a);
            yield return center + new Point2((arm.X * cos) - (arm.Y * sin), (arm.X * sin) + (arm.Y * cos));
        }

        if (!_comp)
        {
            yield break;
        }

        // retas em que o controle liga e desliga a compensação: o centro vai do ponto programado até o começo do arco, e o contrário
        Point2 along = _ccw ? new Point2(_toCenter.Y, -_toCenter.X) : new Point2(-_toCenter.Y, _toCenter.X);
        foreach (int side in new[] { -1, 1 })
        {
            Point2 onArc = center + (along * (side * (lead - _r)));
            Point2 programmed = center + (along * (side * lead)) + (_toCenter * (_r + 1));
            for (int i = 0; i <= 64; i++)
            {
                yield return onArc + ((programmed - onArc) * (i / 64.0));
            }
        }
    }
}
