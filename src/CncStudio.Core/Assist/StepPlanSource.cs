using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Assist;

/// <summary>Peça STEP lida como "desenho" do Assist: contornos 2D no plano XY, profundidades reais e avisos do que ficou de fora.</summary>
public sealed record StepPlanDrawing(IReadOnlyList<Contour> Contours, double Thickness, IReadOnlyDictionary<int, double> Depths, IReadOnlyList<string> Notes)
{
    public bool Ok => Contours.Count > 0;

    /// <summary>
    /// ASSIST-STEP-01: de onde saiu cada bolsão (índice do contorno de fora → face do fundo e os contornos dele, com as ilhas). A operação
    /// leva isto, como a que o CAM cria pelo 3D: ilha é só o que o modelo mostra subindo, não todo contorno que cai dentro.
    /// </summary>
    public IReadOnlyDictionary<int, GeoSource> Pockets { get; init; } = new Dictionary<int, GeoSource>();

    /// <summary>PECA-EXATA-01B: rebaixos redondos com furo no fundo (índice do contorno). O fundo é plano: são da fresa, não da broca.</summary>
    public IReadOnlySet<int> Recesses { get; init; } = new HashSet<int>();

    /// <summary>
    /// PECA-EXATA-01B: por que o contorno da peça não vai para o plano (a borda lida é menor que a peça vista de cima). Com isto, o contorno
    /// 0 é só a caixa da peça, para saber o que está dentro. Null = o contorno 0 é a borda da peça.
    /// </summary>
    public string? OutlineProblem { get; init; }
}

/// <summary>
/// STEP-OPS S4: o Assist faz com a peça STEP o que faz com o DXF. Lê da malha (<see cref="MeshFeatures"/>) o contorno externo, os furos
/// verticais e os rebaixos (fundos planos abaixo do topo, com as ilhas deles) e entrega no mesmo formato do desenho, mais a profundidade
/// real de cada um. Fica de fora, com aviso: furo inclinado ou de lado, furo fechado por cima (só abre por baixo), superfícies curvas, faces voltadas para baixo, degrau
/// com outra parte mais alta em volta e bolsão aberto. O degrau em volta de toda a peça vira bolsão aberto (ASSIST-FRESA-02). O fundo de um furo cego é do furo (não vira outro bolsão) e só laço cuja parede sobe vira ilha, como no CAM (ASSIST-STEP-01).
/// Só lê o que a malha mostra; não verifica a peça.
/// </summary>
public static class StepPlanSource
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    private static string N(double v) => v.ToString("0.##", Br);

    private const double Tolerance = 0.05;

    /// <param name="features">Faces e arestas da peça já posicionada (topo em Z do bruto).</param>
    /// <param name="partBox">Caixa da peça posicionada: o topo dela é o Z0 do plano.</param>
    public static StepPlanDrawing FromMesh(MeshFeatures features, Bounds3 partBox)
    {
        var notes = new List<string>();
        var contours = new List<Contour>();
        var depths = new Dictionary<int, double>();
        double top = partBox.Max.Z;
        double thickness = partBox.Max.Z - partBox.Min.Z;

        List<MeshFace> up = [.. features.Faces.Where(f => f.Kind == FaceKind.Plane && f.Normal.Z >= 0.99)];
        if (up.Count == 0 || thickness <= 0)
        {
            return new StepPlanDrawing([], thickness, depths, ["O STEP não tem face plana voltada para cima: nada para planejar."]);
        }

        // contorno externo = a silhueta da peça vista de cima: o maior laço de fora entre TODAS as faces (STEP-CONT-01).
        // Só as faces para cima davam o laço da face de cima, menor que a peça quando a borda tem chanfro ou raio.
        // Faces verticais têm laço sem área no plano e não pesam.
        IReadOnlyList<Point3>? outer = null;
        IReadOnlyList<Point3>? topOuter = null; // o maior laço só entre as faces para cima: serve para separar degrau de rebaixo fechado
        double best = -1, bestTop = -1;
        foreach (MeshFace f in features.Faces)
        {
            IReadOnlyList<IReadOnlyList<Point3>> loops = features.BoundaryLoops(f);
            if (loops.Count == 0)
            {
                continue;
            }

            (IReadOnlyList<Point3> o, _) = CamJobFromGeometry.SplitLoops(loops);
            double a = Math.Abs(CamJobPart.Polygon(o).SignedArea);
            if (a > best)
            {
                best = a;
                outer = o;
            }

            if (f.Kind == FaceKind.Plane && f.Normal.Z >= 0.99 && a > bestTop)
            {
                bestTop = a;
                topOuter = o;
            }
        }

        if (outer is null || topOuter is null)
        {
            return new StepPlanDrawing([], thickness, depths, ["Não achei o contorno externo da peça (malha aberta?)."]);
        }

        Contour outline = CamJobPart.Polygon(outer);
        string? outlineProblem = null;
        if (!CoversPart(features.Mesh, outer))
        {
            // peça deitada: nenhuma face sozinha tem a borda da peça toda, e cortar pela maior delas tiraria material da peça
            (double lx0, double ly0, double lx1, double ly1) = outline.BoundsXY();
            outlineProblem = $"nesta posição a borda que o Assist consegue ler ({N(lx1 - lx0)} × {N(ly1 - ly0)} mm) é menor que a peça ({N(partBox.Max.X - partBox.Min.X)} × {N(partBox.Max.Y - partBox.Min.Y)} mm), e o corte entraria nela. Desenhe o contorno no Trabalho ou faça com a peça noutra posição.";
            outline = Contour.Rectangle(partBox.Min.X, partBox.Min.Y, partBox.Max.X - partBox.Min.X, partBox.Max.Y - partBox.Min.Y);
        }

        contours.Add(outline);
        (double ox0, double oy0, double ox1, double oy1) = outline.BoundsXY();
        // degrau = toca a borda do topo da peça (com chanfro, o topo é menor que a silhueta)
        (double tx0, double ty0, double tx1, double ty1) = CamJobPart.Polygon(topOuter).BoundsXY();

        // furos verticais (Ø e profundidade reais)
        var holes = new List<(MeshFace Face, int Index)>();
        int down = 0, curved = 0;
        List<MeshFace> inclined = [], side = [];
        var closed = new List<MeshFace>(); // CAM-CRITICOS-02 (C3): só abre por baixo; por cima a broca atravessaria o que tem de ficar
        foreach (MeshFace f in features.Faces)
        {
            switch (f.Kind)
            {
                case FaceKind.Hole when HoleRecognizer.IsVertical(f) && !HoleRecognizer.OpensAbove(features.Mesh, f):
                    closed.Add(f);
                    break;
                case FaceKind.Hole when HoleRecognizer.IsVertical(f):
                    contours.Add(CamJobPart.Circle(new Point2(f.Center.X, f.Center.Y), f.Diameter / 2));
                    depths[contours.Count - 1] = Math.Round(top - HoleRecognizer.Bottom(features.Mesh, f), 3);
                    holes.Add((f, contours.Count - 1));
                    break;
                case FaceKind.Hole:
                    (HoleRecognizer.IsSide(f) ? side : inclined).Add(f);
                    break;
                case FaceKind.Plane when f.Normal.Z <= -0.99:
                    if (f.Center.Z > partBox.Min.Z + Tolerance)
                    {
                        down++; // o fundo da peça (base sobre a mesa) não conta
                    }

                    break;
                case FaceKind.ConcaveCurve or FaceKind.ConvexCurve or FaceKind.Free:
                    curved++;
                    break;
            }
        }

        // rebaixos: fundos planos para cima abaixo do topo; o laço de fora é o bolsão e os de dentro que sobem viram as ilhas
        int steps = 0, open = 0, lowTops = 0, curvedIslands = 0;
        var pockets = new Dictionary<int, GeoSource>();
        var recesses = new HashSet<int>();
        foreach (MeshFace f in up.Where(f => f.Center.Z < top - Tolerance).OrderByDescending(f => f.Area))
        {
            IReadOnlyList<SidedLoop> loops = features.ClassifiedLoops(f);
            if (loops.Count == 0)
            {
                continue;
            }

            Contour pocket = CamJobPart.Polygon(loops[0].Points);
            (double x0, double y0, double x1, double y1) = pocket.BoundsXY();
            int hole = holes.FindIndex(h => IsFloorOf(f, (x0, y0, x1, y1), h.Face));
            if (hole < 0)
            {
                // ASSIST-FRESA-02: degrau (a borda de fora desce e a peça continua mais alta por dentro) vira bolsão aberto até o bruto
                if (loops[0].Side == LoopSide.Down && loops.Skip(1).Any(l => l.Side == LoopSide.Up) && NothingHigherOutside(features, loops, f.Center.Z))
                {
                    contours.Add(pocket);
                    depths[contours.Count - 1] = Math.Round(top - f.Center.Z, 3);
                    var step = new List<int> { contours.Count - 1 };
                    foreach (SidedLoop wall in loops.Skip(1).Where(l => l.Side == LoopSide.Up))
                    {
                        contours.Add(CamJobPart.Polygon(wall.Points));
                        step.Add(contours.Count - 1);
                    }

                    pockets[step[0]] = new GeoSource([JobGeometry.Of(f)], LoopFilter.Auto, step) { Border = PocketBorder.Open };
                    continue;
                }

                if (x0 <= tx0 + Tolerance || y0 <= ty0 + Tolerance || x1 >= tx1 - Tolerance || y1 >= ty1 - Tolerance)
                {
                    steps++; // toca a borda da peça: é degrau, não bolsão fechado
                    continue;
                }

                if (loops[0].Side == LoopSide.Down)
                {
                    lowTops++; // topo de uma ilha mais baixa que a peça: não há parede em volta
                    continue;
                }

                if (loops[0].Side == LoopSide.Mixed)
                {
                    open++;
                    continue;
                }

                contours.Add(StepCorners.Restore(pocket));
                depths[contours.Count - 1] = Math.Round(top - f.Center.Z, 3);
            }

            int index = hole >= 0 ? holes[hole].Index : contours.Count - 1;
            var owned = new List<int> { index };
            foreach (SidedLoop island in loops.Skip(1).Where(l => l.Side == LoopSide.Up))
            {
                contours.Add(CamJobPart.Polygon(island.Points));
                owned.Add(contours.Count - 1);
                if (HasCurvedTop(features, contours[^1], f.Center.Z))
                {
                    curvedIslands++;
                }
            }

            pockets[index] = new GeoSource([JobGeometry.Of(f)], LoopFilter.Auto, owned);
            if (hole >= 0 && loops.Count > 1)
            {
                recesses.Add(index);
            }
        }

        if (closed.Count > 0)
        {
            notes.Add($"{closed.Count} furo(s) fechado(s) por cima ({string.Join(", ", closed.Select(h => "Ø" + N(h.Diameter)).Distinct())}) ficaram de fora: há material da peça acima e a broca só chega pelo outro lado. Vire a peça e fure noutra fixação.");
        }

        if (steps > 0)
        {
            notes.Add($"{steps} degrau(s) na borda da peça não entram no plano (só rebaixos fechados). Use o Trabalho para eles.");
        }

        if (open > 0)
        {
            notes.Add($"{open} bolsão(ões) aberto(s) na lateral não entram no plano (só rebaixos fechados). Faça pelo Trabalho, escolhendo a face do fundo no 3D.");
        }

        if (lowTops > 0)
        {
            notes.Add($"{lowTops} topo(s) de ilha abaixo do topo da peça não entram no plano: falta facear pelo Trabalho.");
        }

        if (curvedIslands > 0)
        {
            notes.Add($"{curvedIslands} ilha(s) com superfície curva (calota, cone ou raio): o plano só contorna a base. A superfície pede operação 3D no Trabalho.");
        }

        if (inclined.Count > 0)
        {
            string which = string.Join(", ", inclined.Select(h => $"Ø{N(h.Diameter)} a {HoleRecognizer.Tilt(h).ToString("0.#", Br)}°").Distinct());
            notes.Add($"{inclined.Count} furo(s) inclinado(s) ({which}) ficaram de fora: furação em 3 eixos só vertical.");
        }

        if (side.Count > 0)
        {
            string which = string.Join(", ", side.Select(h => $"Ø{N(h.Diameter)} em {HoleRecognizer.SideText(features.Mesh, h)}").Distinct());
            notes.Add($"{side.Count} furo(s) de lado ({which}) ficaram de fora: a broca só chega por esse lado. Vire a peça e fure noutra fixação.");
        }

        if (down > 0)
        {
            notes.Add($"{down} face(s) voltada(s) para baixo ficaram de fora: a fresa só chega por cima (3 eixos).");
        }

        if (curved > 0)
        {
            notes.Add($"{curved} superfície(s) curva(s) ficaram de fora: o plano 2D não faz raios nem acabamento 3D (use a varredura do Modelo 3D).");
        }

        notes.Add($"Lido do STEP: peça {N(ox1 - ox0)} × {N(oy1 - oy0)} mm, espessura {N(thickness)} mm, topo em Z0. Profundidades das faces do modelo.");
        return new StepPlanDrawing(contours, Math.Round(thickness, 3), depths, notes) { Pockets = pockets, Recesses = recesses, OutlineProblem = outlineProblem };
    }

    /// <summary>
    /// A operação do plano com os índices de contorno (o dela e os da geometria) deslocados: os contornos do STEP entram depois dos que o
    /// trabalho já tem.
    /// </summary>
    public static CamOperationSpec Shift(CamOperationSpec op, int offset) => op with
    {
        ContourIndex = op.ContourIndex >= 0 ? op.ContourIndex + offset : op.ContourIndex,
        Geometry = op.Geometry is { } g ? g with { Owned = [.. g.Owned.Select(i => i + offset)] } : null,
    };

    /// <summary>
    /// Tudo o que passa da altura do degrau está dentro das paredes dele. O bolsão aberto limpa até o fim do bruto: outra parte da peça
    /// mais alta em volta seria cortada, então o degrau fica fora do plano.
    /// </summary>
    private static bool NothingHigherOutside(MeshFeatures features, IReadOnlyList<SidedLoop> loops, double floorZ)
    {
        List<IReadOnlyList<Point3>> walls = [.. loops.Skip(1).Where(l => l.Side == LoopSide.Up).Select(l => l.Points)];
        TriangleMesh mesh = features.Mesh;
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            foreach (Point3 p in (Point3[])[a, b, c])
            {
                if (p.Z > floorZ + Tolerance && !walls.Any(w => InsideOrOn(w, p)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Folga (mm) da borda: a corda das facetas de um lado e do outro da peça.</summary>
    private const double OutlineSlack = 0.06;

    /// <summary>A peça toda, vista de cima, cabe dentro do laço.</summary>
    private static bool CoversPart(TriangleMesh mesh, IReadOnlyList<Point3> ring)
    {
        var seen = new HashSet<(double, double)>();
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(t);
            foreach (Point3 p in (Point3[])[a, b, c])
            {
                if (seen.Add((Math.Round(p.X, 2), Math.Round(p.Y, 2))) && !InsideOrOn(ring, p, OutlineSlack))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool InsideOrOn(IReadOnlyList<Point3> ring, Point3 p, double slack = Tolerance)
    {
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            Point3 a = ring[j], b = ring[i];
            double dx = b.X - a.X, dy = b.Y - a.Y, length = (dx * dx) + (dy * dy);
            double k = length > 0 ? Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / length, 0, 1) : 0;
            if (Math.Sqrt(Math.Pow(p.X - a.X - (k * dx), 2) + Math.Pow(p.Y - a.Y - (k * dy), 2)) <= slack)
            {
                return true;
            }

            if (a.Y > p.Y != b.Y > p.Y && p.X < (dx * (p.Y - a.Y) / dy) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>A face plana é o fundo deste furo: mesma altura e o laço de fora do tamanho e no lugar do círculo dele.</summary>
    private static bool IsFloorOf(MeshFace floor, (double X0, double Y0, double X1, double Y1) box, MeshFace hole)
    {
        // os vértices da malha ficam no círculo, mas o quadrante pode cair no meio de uma faceta: folga proporcional ao Ø
        double slack = Math.Max(Tolerance, hole.Diameter * 0.02);
        double r = hole.Diameter / 2;
        return Math.Abs(floor.Center.Z - hole.Box.Min.Z) <= Tolerance
            && Math.Abs(box.X0 - (hole.Center.X - r)) <= slack && Math.Abs(box.X1 - (hole.Center.X + r)) <= slack
            && Math.Abs(box.Y0 - (hole.Center.Y - r)) <= slack && Math.Abs(box.Y1 - (hole.Center.Y + r)) <= slack;
    }

    /// <summary>Há superfície livre (não plana nem cilíndrica) subindo do fundo dentro da ilha.</summary>
    private static bool HasCurvedTop(MeshFeatures features, Contour island, double floorZ)
    {
        (double x0, double y0, double x1, double y1) = island.BoundsXY();
        return features.Faces.Any(f => f.Kind == FaceKind.Free && f.Box.Max.Z > floorZ + Tolerance && f.Box.Min.Z >= floorZ - Tolerance
            && f.Box.Min.X >= x0 - Tolerance && f.Box.Max.X <= x1 + Tolerance && f.Box.Min.Y >= y0 - Tolerance && f.Box.Max.Y <= y1 + Tolerance);
    }
}
