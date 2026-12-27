using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>Parâmetros da varredura: passo lateral, tolerância de linha e distância entre amostras (mm).</summary>
public sealed record SurfaceParams(double StepOver, double Tolerance = 0.02, double SampleStep = 0.5);

/// <summary>
/// Acabamento 3 eixos por varredura (raster ao longo de X, em zigue-zague) com fresa de ponta esférica
/// sobre o modelo (STL). Onde o modelo não existe, a ferramenta não corta. Só o corpo esférico é
/// conferido (haste e porta-ferramenta, não), e não há promessa de colisão: simule antes.
/// </summary>
public static class SurfaceFinish
{
    public static OperationResult Raster(TriangleMesh model, CamTool tool, CamLevels levels, SurfaceParams p) =>
        Raster(model, tool, levels, p, null);

    /// <summary>
    /// CAM-LIMITE3D-01: varredura só onde o centro da ferramenta fica dentro de <paramref name="region"/> (polígono em XY, já
    /// deslocado pela contenção e pela folga); null = caixa do modelo inteira, como antes.
    /// </summary>
    /// <param name="faces">
    /// CAM-FACE3D-01: um marcador por triângulo; com ele, corta só onde a esfera encosta nos marcados e acima do fundo das alturas. A
    /// altura vem da peça inteira, então as vizinhas não são invadidas. Null = sem escolha de faces, como antes.
    /// </param>
    public static OperationResult Raster(TriangleMesh model, CamTool tool, CamLevels levels, SurfaceParams p, IReadOnlyList<Point2>? region, IReadOnlyList<bool>? faces = null)
    {
        if (Refused(model, tool, levels, p) is { } refused)
        {
            return new OperationResult(null, refused);
        }

        double r = tool.Radius;
        List<string> warnings = Notes(model, tool, p.StepOver);
        var cutter = new DropCutter(model, r);
        Bounds3 mb = model.Bounds;
        (double MinX, double MinY, double MaxX, double MaxY) b = (mb.Min.X, mb.Min.Y, mb.Max.X, mb.Max.Y);
        if (region is not null)
        {
            b = (Math.Max(b.MinX, region.Min(q => q.X)), Math.Max(b.MinY, region.Min(q => q.Y)),
                Math.Min(b.MaxX, region.Max(q => q.X)), Math.Min(b.MaxY, region.Max(q => q.Y)));
            if (b.MinX > b.MaxX || b.MinY > b.MaxY)
            {
                return new OperationResult(null, "O limite não envolve nenhuma parte do modelo.");
            }
        }

        double floor = levels.BottomZ;
        DropCutter.ChosenFaces? chosen = faces is null ? null : cutter.Choose(faces);
        double? OnFaces(double x, double y) => cutter.Contact(x, y, chosen!) is { OnFaces: true } c && c.ContactZ >= floor - FloorTolerance ? c.Tip : null;
        if (faces is not null)
        {
            List<Point3> corners = [.. Enumerable.Range(0, model.TriangleCount).Where(t => faces[t]).SelectMany(t => { (Point3 q0, Point3 q1, Point3 q2) = model.Triangle(t); return new[] { q0, q1, q2 }; })];
            if (corners.Count == 0)
            {
                return new OperationResult(null, "Nenhuma face escolhida.");
            }

            b = (corners.Min(q => q.X) - r, corners.Min(q => q.Y) - r, corners.Max(q => q.X) + r, corners.Max(q => q.Y) + r);
        }

        int lines = (int)Math.Ceiling(((b.MaxY - b.MinY) / p.StepOver) - 1e-9) + 1;
        int samples = (int)Math.Ceiling(((b.MaxX - b.MinX) / p.SampleStep) - 1e-9) + 1;
        double SampleX(int i) => samples == 1 ? b.MinX : b.MinX + ((b.MaxX - b.MinX) * i / (samples - 1));
        List<double> rows = [.. Enumerable.Range(0, lines).Select(line => lines == 1 ? b.MinY : b.MinY + ((b.MaxY - b.MinY) * line / (lines - 1)))];
        if (faces is not null)
        {
            rows = WithNarrowParts(rows, p.StepOver, p.SampleStep, y => [.. Enumerable.Range(0, samples).Select(i => OnFaces(SampleX(i), y) is not null)]);
        }

        var moves = new List<ToolMove>();
        bool leftToRight = true;
        bool first = true;

        // altura em que a ponta encosta na peça, também entre as amostras (nas faces escolhidas o fundo não corta a altura)
        double? Limit(double x, double y) => cutter.TipHeight(x, y) is { } z ? (faces is null ? Math.Max(z, floor) : z) : null;

        // Amostras de cada linha (null = fora do modelo)
        var sampled = new List<(double X, double? Z)>[rows.Count];
        Cores.Each(rows.Count, line =>
        {
            double y = rows[line];
            List<(double X, double? Z)> pts = sampled[line] = new(samples);
            for (int i = 0; i < samples; i++)
            {
                double x = SampleX(i);
                if (faces is not null)
                {
                    double? on = OnFaces(x, y);
                    if (i > 0 && on is null != pts[^1].Z is null)
                    {
                        // a borda da face cai entre as duas amostras: o corte vai até ela
                        double at = Edge(pts[^1].X, x, pts[^1].Z is not null, q => OnFaces(q, y) is not null);
                        if (Math.Abs(at - pts[^1].X) > EdgeTolerance && Math.Abs(at - x) > EdgeTolerance)
                        {
                            pts.Add((at, OnFaces(at, y)));
                        }
                    }

                    pts.Add((x, on));
                    continue;
                }

                double? z = region is null || CamOperations.PointInside(region, new Point2(x, y)) ? cutter.TipHeight(x, y) : null;
                pts.Add((x, z is { } v ? Math.Max(v, floor) : null));
            }

            sampled[line] = Between(pts, x => Limit(x, y), p.Tolerance / 2);
        });

        for (int line = 0; line < rows.Count; line++)
        {
            double y = rows[line];
            List<(double X, double? Z)> pts = sampled[line];
            if (!leftToRight)
            {
                pts.Reverse();
            }

            // Trechos contínuos de amostras com modelo
            int start = 0;
            while (start < pts.Count)
            {
                if (pts[start].Z is null)
                {
                    start++;
                    continue;
                }

                int end = start;
                while (end + 1 < pts.Count && pts[end + 1].Z is not null)
                {
                    end++;
                }

                List<(double X, double Z)> run = Simplify([.. pts.Skip(start).Take(end - start + 1).Select(q => (q.X, q.Z!.Value))], p.Tolerance);
                if (!first)
                {
                    moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.ClearanceZ));
                }

                moves.Add(new ToolMove(MoveKind.Rapid, run[0].X, y, first ? levels.SafeZ : levels.ClearanceZ));
                moves.Add(new ToolMove(MoveKind.Rapid, run[0].X, y, levels.ClearanceZ));
                moves.Add(new ToolMove(MoveKind.Feed, run[0].X, y, run[0].Z, Feed: tool.FeedZ));
                foreach ((double x, double z) in run.Skip(1))
                {
                    moves.Add(new ToolMove(MoveKind.Feed, x, y, z, Feed: tool.FeedXY));
                }

                first = false;
                start = end + 1;
            }

            leftToRight = !leftToRight;
        }

        if (moves.Count == 0)
        {
            return new OperationResult(null, faces is not null ? "A ferramenta não encosta nas faces escolhidas acima do Z do fundo." : region is null ? "Nenhuma parte do modelo ficou ao alcance da ferramenta."
                : "Nenhuma parte do modelo ficou ao alcance da ferramenta dentro do limite.");
        }

        if (faces is not null && moves.Where(m => m.Kind == MoveKind.Feed).Min(m => m.Z) is var tip && tip < floor - 0.01)
        {
            // quem encosta é o lado da esfera: a ponta passa do ponto mais baixo da face
            warnings.Add(TipBelow(tip, floor));
        }

        moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.SafeZ));
        return new OperationResult(new CamOperation($"VARREDURA 3D BOLA D{tool.Diameter:0.##}", tool, moves, null, warnings), null);
    }

    /// <summary>
    /// CAM-NIVELZ-01: acabamento em nível Z (<see cref="SurfaceZLevels"/>). A área é a mesma da varredura: peça inteira, dentro de
    /// <paramref name="region"/> ou só nas <paramref name="faces"/>.
    /// </summary>
    public static OperationResult ZLevels(TriangleMesh model, CamTool tool, CamLevels levels, ZLevelParams p, IReadOnlyList<Point2>? region = null, IReadOnlyList<bool>? faces = null)
    {
        if (p.StepZ <= 0)
        {
            return new OperationResult(null, "O passo em Z precisa ser maior que zero.");
        }

        if (Refused(model, tool, levels, new SurfaceParams(p.StepOver, p.Tolerance)) is { } refused)
        {
            return new OperationResult(null, refused);
        }

        double r = tool.Radius, floor = levels.BottomZ;
        List<string> warnings = Notes(model, tool, p.StepOver);
        var cutter = new DropCutter(model, r);
        Bounds3 mb = model.Bounds;
        (double MinX, double MinY, double MaxX, double MaxY) area = (mb.Min.X - r, mb.Min.Y - r, mb.Max.X + r, mb.Max.Y + r);
        Func<double, double, double?> allowed;
        double[]? edges = null;
        if (faces is not null)
        {
            List<int> chosen = [.. Enumerable.Range(0, model.TriangleCount).Where(t => faces[t])];
            if (chosen.Count == 0)
            {
                return new OperationResult(null, "Nenhuma face escolhida.");
            }

            List<Point3> corners = [.. chosen.SelectMany(t => { (Point3 a, Point3 b, Point3 c) = model.Triangle(t); return new[] { a, b, c }; })];
            area = (corners.Min(q => q.X) - r, corners.Min(q => q.Y) - r, corners.Max(q => q.X) + r, corners.Max(q => q.Y) + r);
            edges = EdgeHeights(model, chosen, r);
            DropCutter.ChosenFaces on = cutter.Choose(faces);
            allowed = (x, y) => cutter.Contact(x, y, on) is { OnFaces: true } c && c.ContactZ >= floor - FloorTolerance ? c.Tip : null;
        }
        else if (region is not null)
        {
            area = (Math.Max(area.MinX, region.Min(q => q.X)), Math.Max(area.MinY, region.Min(q => q.Y)),
                Math.Min(area.MaxX, region.Max(q => q.X)), Math.Min(area.MaxY, region.Max(q => q.Y)));
            if (area.MinX > area.MaxX || area.MinY > area.MaxY)
            {
                return new OperationResult(null, "O limite não envolve nenhuma parte do modelo.");
            }

            allowed = (x, y) => CamOperations.PointInside(region, new Point2(x, y)) && cutter.TipHeight(x, y) is { } z ? Math.Max(z, floor) : null;
        }
        else
        {
            allowed = (x, y) => cutter.TipHeight(x, y) is { } z ? Math.Max(z, floor) : null;
        }

        (List<ToolMove> moves, List<string> notes, string? error) = SurfaceZLevels.Run(cutter, allowed, area, edges, tool, levels, p);
        if (moves.Count == 0)
        {
            return new OperationResult(null, error ?? (faces is not null ? "A ferramenta não encosta nas faces escolhidas acima do Z do fundo." : "Nível Z: nenhuma parte inclinada do modelo ficou ao alcance da ferramenta."));
        }

        warnings.AddRange(notes);
        if (faces is not null && moves.Where(m => m.Kind == MoveKind.Feed).Min(m => m.Z) is var tip && tip < floor - 0.01)
        {
            warnings.Add(TipBelow(tip, floor));
        }

        moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.SafeZ));
        return new OperationResult(new CamOperation($"NIVEL Z 3D BOLA D{tool.Diameter:0.##}", tool, moves, null, warnings), null);
    }

    /// <summary>
    /// Altura da ponta na borda de baixo e na de cima de cada grupo de triângulos escolhidos ligados entre si, um pouco para dentro: sem
    /// isso uma face mais baixa que o passo em Z (chanfro) poderia ficar entre dois níveis.
    /// </summary>
    private static double[] EdgeHeights(TriangleMesh model, List<int> chosen, double r)
    {
        const double inside = 0.05;
        var parent = Enumerable.Range(0, chosen.Count).ToArray();
        int Root(int i)
        {
            while (parent[i] != i)
            {
                i = parent[i] = parent[parent[i]];
            }

            return i;
        }

        var owner = new Dictionary<(long, long, long), int>();
        var range = new (double Low, double High)[chosen.Count];
        for (int i = 0; i < chosen.Count; i++)
        {
            (Point3 a, Point3 b, Point3 c) = model.Triangle(chosen[i]);
            Point3 u = b - a, v = c - a;
            var n = new Point3((u.Y * v.Z) - (u.Z * v.Y), (u.Z * v.X) - (u.X * v.Z), (u.X * v.Y) - (u.Y * v.X));
            double size = Math.Sqrt(n.Dot(n)), up = size < 1e-12 ? 0 : Math.Abs(n.Z) / size;
            range[i] = (double.PositiveInfinity, double.NegativeInfinity);
            foreach (Point3 q in new[] { a, b, c })
            {
                double tip = q.Z - (r * (1 - up));
                range[i] = (Math.Min(range[i].Low, tip), Math.Max(range[i].High, tip));
                var key = ((long)Math.Round(q.X * 1e4), (long)Math.Round(q.Y * 1e4), (long)Math.Round(q.Z * 1e4));
                if (!owner.TryAdd(key, i))
                {
                    parent[Root(i)] = Root(owner[key]);
                }
            }
        }

        return [.. Enumerable.Range(0, chosen.Count).GroupBy(Root).Select(g => (Low: g.Min(i => range[i].Low), High: g.Max(i => range[i].High)))
            .Where(g => g.High - g.Low > 2 * inside).SelectMany(g => new[] { g.Low + inside, g.High - inside })];
    }

    /// <summary>Por que os dados não servem, na varredura e no nível Z; null = servem.</summary>
    private static string? Refused(TriangleMesh model, CamTool tool, CamLevels levels, SurfaceParams p) =>
        tool.Validate() is { } error ? error
        : model.TriangleCount == 0 ? "O modelo não tem triângulos."
        : p.StepOver <= 0 || p.StepOver > tool.Diameter ? "O passo lateral precisa ser maior que zero e no máximo o diâmetro da ferramenta."
        : p.Tolerance <= 0 || p.SampleStep <= 0 ? "Tolerância e distância entre amostras precisam ser maiores que zero."
        : levels.ClearanceZ < model.Bounds.Max.Z - ModelZ.TopTolerance || levels.SafeZ < levels.ClearanceZ ? "As alturas de aproximação e segura precisam ficar acima do ponto mais alto do modelo."
        : null;

    private static List<string> Notes(TriangleMesh model, CamTool tool, double step)
    {
        double r = tool.Radius, cusp = r - Math.Sqrt((r * r) - (step * step / 4));
        var notes = new List<string> { $"Fresa esférica D{tool.Diameter:0.##}: cúspide teórica de {cusp:0.###} mm em superfície plana com passo de {step:0.##} mm." };
        if (!model.IsClosed)
        {
            notes.Add("O modelo tem malha aberta: confira o percurso na simulação.");
        }

        return notes;
    }

    private static string TipBelow(double tip, double floor) => string.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"),
        $"A ponta da esférica desce até Z {tip:0.##}, abaixo do fundo digitado (Z {floor:0.##}): confira o que há embaixo.");

    /// <summary>Folga do fundo (mm): o Z do fundo é arredondado na 3ª casa.</summary>
    private const double FloorTolerance = 2e-3;

    /// <summary>Precisão da borda da face (mm).</summary>
    private const double EdgeTolerance = 1e-3;

    /// <summary>
    /// Põe uma linha a mais onde a face passaria a mais de meio passo da linha mais perto: a parte mais estreita que o passo não some, e a
    /// faixa junto da borda não fica com mais sobra que o meio. Procura a cada <paramref name="pitch"/>.
    /// </summary>
    private static List<double> WithNarrowParts(List<double> rows, double step, double pitch, Func<double, bool[]> touched)
    {
        var extra = new List<double>[rows.Count]; // as linhas a mais antes de cada uma
        var known = new Lazy<bool[]>[rows.Count];
        for (int k = 0; k < rows.Count; k++)
        {
            double y = rows[k];
            known[k] = new Lazy<bool[]>(() => touched(y));
        }

        Cores.Each(rows.Count, k =>
        {
            extra[k] = [];
            if (k == 0)
            {
                return;
            }

            double from = rows[k - 1], to = rows[k];
            int parts = (int)Math.Ceiling(((to - from) / pitch) - 1e-9);
            if (parts > 1)
            {
                List<(double Y, bool[] On)> cut = [(from, known[k - 1].Value), (to, known[k].Value)];
                List<(double Y, bool[] On)> between = [.. Enumerable.Range(1, parts - 1).Select(i => from + ((to - from) * i / parts)).Select(y => (y, touched(y)))];
                int Missed((double Y, bool[] On) q) =>
                    Enumerable.Range(0, q.On.Length).Count(x => q.On[x] && !cut.Any(c => c.On[x] && Math.Abs(c.Y - q.Y) <= (step / 2) + 1e-9));
                while (between.Count > 0 && between.MaxBy(Missed) is var most && Missed(most) > 1)
                {
                    cut.Add(most);
                    between.Remove(most);
                }

                extra[k].AddRange(cut.Skip(2).Select(c => c.Y).Order());
            }
        });

        return [.. rows.SelectMany((y, k) => extra[k].Append(y))];
    }

    /// <summary>Último ponto que ainda serve entre um que serve e um que não.</summary>
    private static double Edge(double from, double to, bool fromServes, Func<double, bool> serves)
    {
        (double inside, double outside) = fromServes ? (from, to) : (to, from);
        while (Math.Abs(outside - inside) > EdgeTolerance)
        {
            double middle = (inside + outside) / 2;
            (inside, outside) = serves(middle) ? (middle, outside) : (inside, middle);
        }

        return inside;
    }

    /// <summary>Menor distância entre dois pontos do percurso (mm): dentro dela, o degrau vira subida ou descida a prumo.</summary>
    private const double MinSplit = 0.02;

    /// <summary>
    /// CAM-CRITICOS-02 (A3): confere a reta entre cada duas amostras. Procura dividindo onde ela se afasta da altura da peça mais que
    /// <paramref name="error"/>; se em algum ponto passar por baixo, o percurso sobe para a altura da peça ali, e ao lado de parede em pé a
    /// ponta sobe ou desce a prumo. Sem isto a ligação das amostras atravessava o pé da parede. Onde a reta passa por cima, nada muda.
    /// </summary>
    private static List<(double X, double? Z)> Between(List<(double X, double? Z)> pts, Func<double, double?> limit, double error)
    {
        var path = new List<(double X, double? Z)>(pts.Count);
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0 && pts[i - 1].Z is { } za && pts[i].Z is { } zb)
            {
                (double xa, double xb) = (pts[i - 1].X, pts[i].X);
                int before = path.Count;
                Add(xa, za, xb, zb);
                double Line(double x) => za + ((x - xa) / (xb - xa) * (zb - za));
                if (!path.Skip(before).Any(q => q.Z > Line(q.X) + error))
                {
                    path.RemoveRange(before, path.Count - before);
                }

                for (int k = before; k < path.Count; k++)
                {
                    path[k] = (path[k].X, Math.Max(path[k].Z!.Value, Line(path[k].X)));
                }
            }

            path.Add(pts[i]);
        }

        return path;

        // põe só o que fica entre os dois pontos
        void Add(double xa, double za, double xb, double zb)
        {
            double worst = 0, top = Math.Max(za, zb), zm = (za + zb) / 2;
            for (int k = 1; k <= 3; k++)
            {
                double t = k / 4.0, line = za + (t * (zb - za));
                if (limit(xa + (t * (xb - xa))) is not { } z)
                {
                    continue; // sem peça ao alcance: a reta serve
                }

                worst = Math.Max(worst, Math.Abs(z - line));
                top = Math.Max(top, z);
                zm = k == 2 ? z : zm;
            }

            if (worst <= error)
            {
                return;
            }

            if (xb - xa > MinSplit)
            {
                double xm = (xa + xb) / 2;
                Add(xa, za, xm, zm);
                path.Add((xm, zm));
                Add(xm, zm, xb, zb);
                return;
            }

            if (top > za + 1e-9)
            {
                path.Add((xa, top));
            }

            if (top > zb + 1e-9)
            {
                path.Add((xb, top));
            }
        }
    }

    /// <summary>Tira os pontos que a reta já cobre, sem mexer nas subidas e descidas a prumo (dois pontos no mesmo X).</summary>
    private static List<(double X, double Z)> Simplify(List<(double X, double Z)> pts, double tolerance)
    {
        var kept = new List<(double X, double Z)>(pts.Count);
        int start = 0;
        for (int i = 1; i <= pts.Count; i++)
        {
            if (i == pts.Count || Math.Abs(pts[i].X - pts[i - 1].X) < 1e-9)
            {
                kept.AddRange(SimplifySpan(pts.GetRange(start, i - start), tolerance));
                start = i;
            }
        }

        return kept;
    }

    /// <summary>Tira pontos que ficam a menos de <paramref name="tolerance"/> da reta entre os vizinhos mantidos (Douglas-Peucker no plano X–Z).</summary>
    private static List<(double X, double Z)> SimplifySpan(List<(double X, double Z)> pts, double tolerance)
    {
        if (pts.Count <= 2)
        {
            return pts;
        }

        var keep = new bool[pts.Count];
        keep[0] = keep[^1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, pts.Count - 1));
        while (stack.Count > 0)
        {
            (int lo, int hi) = stack.Pop();
            double worst = 0;
            int at = -1;
            for (int i = lo + 1; i < hi; i++)
            {
                double t = (pts[i].X - pts[lo].X) / (pts[hi].X - pts[lo].X);
                double dz = Math.Abs(pts[i].Z - (pts[lo].Z + (t * (pts[hi].Z - pts[lo].Z))));
                if (dz > worst)
                {
                    worst = dz;
                    at = i;
                }
            }

            if (worst > tolerance && at > 0)
            {
                keep[at] = true;
                stack.Push((lo, at));
                stack.Push((at, hi));
            }
        }

        return [.. pts.Where((_, i) => keep[i])];
    }
}
