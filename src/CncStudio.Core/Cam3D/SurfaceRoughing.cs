using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// Parâmetros do desbaste: passo lateral, sobra axial (em Z) e radial (nas paredes) deixadas para o acabamento,
/// e distância entre amostras (mm). O passo em Z vem de <see cref="CamLevels.StepDown"/>.
/// <paramref name="SurfaceStepOver"/> (CAM-SUPERF-01): passo lateral da passada que segue a superfície depois dos níveis; null = sem ela.
/// </summary>
public sealed record RoughParams(double StepOver, double AxialStock = 0.3, double RadialStock = 0.3, double SampleStep = 0.5, double? SurfaceStepOver = null)
{
    /// <summary>CAM-DESBASTE-VOLTAS-01: voltas no contorno em vez de linhas em X; null = linhas.</summary>
    public RoughLoops? Loops { get; init; }

    /// <summary>CAM-DESBASTE-ENTRADAS-01: rampa ou hélice nas linhas em X; null = a prumo em cada trecho. Com <see cref="Loops"/>, não conta.</summary>
    public RoughEntry? LineEntry { get; init; }
}

/// <summary>
/// Desbaste 3D por níveis (planos de Z constante) com fresa de ponta esférica sobre o modelo (STL).
/// O bruto é o prisma do tamanho do modelo no plano XY, do topo (<see cref="CamLevels.TopZ"/>) ao fundo.
/// Em cada nível a ferramenta corta linhas ao longo de X (zigue-zague) só onde o modelo, mais a sobra,
/// fica abaixo do nível. A sobra radial é aproximada engrossando a esfera de conferência; a axial sobe a
/// ponta. Só o corpo esférico é conferido (haste e porta-ferramenta, não), e não há promessa de colisão.
/// </summary>
public static class SurfaceRoughing
{
    public static OperationResult ByLevels(TriangleMesh model, CamTool tool, CamLevels levels, RoughParams p) =>
        Run(model, tool, levels, p, CutterShape.Ball, 0, null);

    /// <summary>
    /// CAM-3D-01: desbaste por níveis com fresa de topo, toroidal ou esférica (<paramref name="corner"/> = raio de canto da toroidal),
    /// varrendo a área <paramref name="area"/> em XY (o bruto do trabalho); fora do modelo, corta até o fundo. Null = caixa do modelo.
    /// </summary>
    public static OperationResult Run(TriangleMesh model, CamTool tool, CamLevels levels, RoughParams p, CutterShape shape, double corner,
        (double MinX, double MinY, double MaxX, double MaxY)? area) =>
        Run(model, tool, levels, p, shape, corner, area, null);

    /// <summary>
    /// CAM-LIMITE3D-01: como acima, mas só onde o centro da ferramenta fica dentro de <paramref name="region"/> (polígono em XY, já
    /// deslocado pela contenção e pela folga); a área varrida passa a ser a caixa do limite. Null = como antes.
    /// </summary>
    public static OperationResult Run(TriangleMesh model, CamTool tool, CamLevels levels, RoughParams p, CutterShape shape, double corner,
        (double MinX, double MinY, double MaxX, double MaxY)? area, IReadOnlyList<Point2>? region)
    {
        string? error = tool.Validate() ?? levels.Validate();
        if (error is not null)
        {
            return new OperationResult(null, error);
        }

        if (model.TriangleCount == 0)
        {
            return new OperationResult(null, "O modelo não tem triângulos.");
        }

        if (p.StepOver <= 0 || p.StepOver > tool.Diameter)
        {
            return new OperationResult(null, "O passo lateral precisa ser maior que zero e no máximo o diâmetro da ferramenta.");
        }

        if (p.AxialStock < 0 || p.RadialStock < 0)
        {
            return new OperationResult(null, "As sobras axial e radial não podem ser negativas.");
        }

        if (p.SurfaceStepOver is { } follow && !(follow > 0 && follow <= tool.Diameter))
        {
            return new OperationResult(null, "O passo lateral da passada na superfície precisa ser maior que zero e no máximo o diâmetro da ferramenta.");
        }

        RoughEntry? entry = p.Loops ?? p.LineEntry;
        if (entry is { Kind: not RoughEntryKind.Plunge, RampAngle: var ramp } && !(ramp > 0 && ramp < 90))
        {
            return new OperationResult(null, "O ângulo da rampa precisa ser maior que zero e menor que 90°.");
        }

        if (entry is { Kind: RoughEntryKind.Helix } helix && !(helix.HelixDiameter > tool.Diameter))
        {
            return new OperationResult(null, "O Ø da hélice precisa ser maior que o diâmetro da ferramenta.");
        }

        if (p.SampleStep <= 0)
        {
            return new OperationResult(null, "A distância entre amostras precisa ser maior que zero.");
        }

        if (levels.TopZ < model.Bounds.Max.Z - ModelZ.TopTolerance)
        {
            return new OperationResult(null, "O topo do bruto precisa ficar na altura do ponto mais alto do modelo ou acima.");
        }

        string kind = shape switch { CutterShape.Flat => "de topo", CutterShape.BullNose => "toroidal", _ => "esférica" };
        var warnings = new List<string>
        {
            $"Desbaste por níveis com fresa {kind} D{tool.Diameter:0.##}: sobra de {p.RadialStock:0.##} mm nas paredes e {p.AxialStock:0.##} mm no fundo para o acabamento.",
            region is not null ? "Área em XY = o limite; dentro dele, fora da peça, o desbaste vai até o fundo."
                : area is null ? "Bruto = prisma do tamanho do modelo em XY, do topo ao fundo; material fora dele não é visto."
                : "Área em XY = o bruto do trabalho; fora da peça o desbaste vai até o fundo.",
        };
        if (!model.IsClosed)
        {
            warnings.Add("O modelo tem malha aberta: confira o percurso na simulação.");
        }

        // Altura mínima da ponta (grade de amostras), calculada uma vez e usada em todos os níveis.
        // a sobra radial engrossa a ferramenta inteira (o raio de canto da toroidal também)
        ITipCutter cutter = SurfaceCutters.Create(model, shape, tool.Radius + p.RadialStock, shape == CutterShape.BullNose ? corner + p.RadialStock : 0);
        Bounds3 mb = model.Bounds;
        (double x0b, double y0b, double x1b, double y1b) = region is not null
            ? (region.Min(q => q.X), region.Min(q => q.Y), region.Max(q => q.X), region.Max(q => q.Y))
            : area is { } ar ? (ar.MinX, ar.MinY, ar.MaxX, ar.MaxY) : (mb.Min.X, mb.Min.Y, mb.Max.X, mb.Max.Y);
        List<ToolMove> moves;
        int levelCount;
        List<string> entries;
        LineRows? rows = p.Loops is null ? new LineRows(cutter, region, levels.BottomZ, p, (x0b, y0b, x1b, y1b)) : null;
        if (rows is not null && entry is null or { Kind: RoughEntryKind.Plunge })
        {
            (moves, levelCount) = Lines(rows, tool, levels);
            entries = ["A descida de cada trecho é vertical sobre material já retirado nos níveis acima; mantenha o avanço de descida baixo."];
        }
        else
        {
            var profile = new ToolProfile(shape switch { CutterShape.Flat => ToolTipShape.Flat, CutterShape.Ball => ToolTipShape.Ball, _ => ToolTipShape.BullNose }, tool.Radius, corner);
            (moves, levelCount, entries) = SurfaceRoughLoops.Run(cutter, profile, tool, levels, p, (x0b, y0b, x1b, y1b), region, rows is null ? null : rows.At);
        }

        if (p.SurfaceStepOver is { } surfaceStep)
        {
            bool cut = SurfaceFollowPass.Append(moves, cutter, region, tool, levels, p, surfaceStep, (x0b, y0b, x1b, y1b));
            warnings.Add(cut
                ? $"Passada na superfície depois dos níveis, passo lateral de {surfaceStep:0.##} mm. Ela pode descer a prumo no material, cerca de um passe em Z: confira se a fresa corta no centro."
                : "Passada na superfície: não ficou material entre os níveis para ela tirar.");
        }

        if (moves.Count == 0)
        {
            return new OperationResult(null, "Nenhuma parte do bruto precisa ser removida (o modelo ocupa o bruto inteiro ou está fora do alcance).");
        }

        moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.SafeZ));
        warnings.Add($"{levelCount} níveis de corte, passo em Z até {levels.StepDown:0.##} mm.");
        warnings.AddRange(entries);
        string name = shape switch { CutterShape.Flat => "TOPO", CutterShape.BullNose => "TOROIDAL", _ => "BOLA" };
        return new OperationResult(new CamOperation($"DESBASTE 3D {name} D{tool.Diameter:0.##}", tool, moves, null, warnings), null);
    }

    /// <summary>As linhas ao longo de X: a altura mais baixa que a ponta pode ter em cada amostra (∞ = fora do limite).</summary>
    private sealed class LineRows
    {
        private readonly double[] _xs, _ys;
        private readonly double[][] _height;

        public LineRows(ITipCutter cutter, IReadOnlyList<Point2>? region, double floor, RoughParams p, (double MinX, double MinY, double MaxX, double MaxY) area)
        {
            (double x0b, double y0b, double x1b, double y1b) = area;
            int lines = (int)Math.Ceiling(((y1b - y0b) / p.StepOver) - 1e-9) + 1;
            int samples = (int)Math.Ceiling(((x1b - x0b) / p.SampleStep) - 1e-9) + 1;
            _xs = new double[samples];
            for (int i = 0; i < samples; i++)
            {
                _xs[i] = samples == 1 ? x0b : x0b + ((x1b - x0b) * i / (samples - 1));
            }

            _ys = new double[lines];
            _height = new double[lines][];
            Cores.Each(lines, line =>
            {
                _ys[line] = lines == 1 ? y0b : y0b + ((y1b - y0b) * line / (lines - 1));
                _height[line] = new double[samples];
                for (int i = 0; i < samples; i++)
                {
                    if (region is not null && !CamOperations.PointInside(region, new Point2(_xs[i], _ys[line])))
                    {
                        _height[line][i] = double.PositiveInfinity; // fora do limite: nunca corta
                        continue;
                    }

                    double? z = cutter.TipHeight(_xs[i], _ys[line]);
                    _height[line][i] = z is { } v ? Math.Max(v + p.AxialStock, floor) : floor;
                }
            });
        }

        public int Count => _ys.Length;

        /// <summary>Trechos contínuos da linha onde a ponta pode estar neste nível (modelo + sobra abaixo dele), no sentido pedido.</summary>
        public IEnumerable<(Point2 A, Point2 B)> Pieces(int line, double level, bool leftToRight)
        {
            double[] height = _height[line];
            int At(int k) => leftToRight ? k : height.Length - 1 - k;
            for (int pos = 0; pos < height.Length; pos++)
            {
                if (height[At(pos)] > level + 1e-9)
                {
                    continue;
                }

                int end = pos;
                while (end + 1 < height.Length && height[At(end + 1)] <= level + 1e-9)
                {
                    end++;
                }

                yield return (new Point2(_xs[At(pos)], _ys[line]), new Point2(_xs[At(end)], _ys[line]));
                pos = end;
            }
        }

        public IEnumerable<(Point2 A, Point2 B)> At(double level) => Enumerable.Range(0, Count).SelectMany(line => Pieces(line, level, leftToRight: true));
    }

    /// <summary>Linhas ao longo de X em cada nível, em zigue-zague, com a descida a prumo em cada trecho.</summary>
    private static (List<ToolMove> Moves, int Levels) Lines(LineRows rows, CamTool tool, CamLevels levels)
    {
        var moves = new List<ToolMove>();
        bool leftToRight = true;
        int levelCount = 0;
        foreach (double level in levels.Depths())
        {
            bool any = false;
            for (int line = 0; line < rows.Count; line++)
            {
                foreach ((Point2 a, Point2 b) in rows.Pieces(line, level, leftToRight))
                {
                    bool first = moves.Count == 0;
                    if (!first)
                    {
                        moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.ClearanceZ));
                    }

                    moves.Add(new ToolMove(MoveKind.Rapid, a.X, a.Y, first ? levels.SafeZ : levels.ClearanceZ));
                    moves.Add(new ToolMove(MoveKind.Rapid, a.X, a.Y, levels.ClearanceZ));
                    moves.Add(new ToolMove(MoveKind.Feed, a.X, a.Y, level, Feed: tool.FeedZ));
                    if (a.X != b.X)
                    {
                        moves.Add(new ToolMove(MoveKind.Feed, b.X, b.Y, level, Feed: tool.FeedXY));
                    }

                    any = true;
                }

                leftToRight = !leftToRight;
            }

            if (any)
            {
                levelCount++;
            }
        }

        return (moves, levelCount);
    }
}
