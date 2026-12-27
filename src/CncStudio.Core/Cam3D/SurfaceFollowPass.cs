using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// CAM-SUPERF-01: passada do desbaste 3D que segue a superfície depois dos níveis fixos. Linhas ao longo de X, em zigue-zague, só onde
/// ficou material entre um nível e outro. Usa as mesmas sobras dos níveis (o <c>cutter</c> já vem engrossado pela sobra da parede) e
/// nunca passa abaixo delas. Na descida, a velocidade em Z não passa do avanço em Z da ferramenta.
/// </summary>
internal static class SurfaceFollowPass
{
    /// <summary>Material mais fino que isto (mm) acima da superfície não vale uma passada.</summary>
    private const double MinRest = 0.05;

    /// <summary>Erro da reta entre dois pontos (mm): uma vez ao dividir o trecho e outra ao tirar pontos. O percurso sobe a soma dos dois.</summary>
    private const double ChordError = 0.01;

    /// <summary>Menor distância em X (mm) ao dividir um trecho; abaixo dela é parede, e o percurso sobe ou desce a prumo.</summary>
    private const double MinSplit = 0.05;

    /// <summary>Junta a passada a <paramref name="moves"/>; false = não havia material entre os níveis.</summary>
    public static bool Append(List<ToolMove> moves, ITipCutter cutter, IReadOnlyList<Point2>? region, CamTool tool, CamLevels levels,
        RoughParams p, double stepOver, (double MinX, double MinY, double MaxX, double MaxY) area)
    {
        double[] depths = [.. levels.Depths()];
        double Height(double x, double y) => cutter.TipHeight(x, y) is { } z ? Math.Max(z + p.AxialStock, levels.BottomZ) : levels.BottomZ;

        // o nível mais fundo que coube nesta altura (o topo, se nenhum coube)
        double CutTo(double height)
        {
            double z = levels.TopZ;
            foreach (double level in depths)
            {
                if (height <= level + 1e-9)
                {
                    z = Math.Min(z, level);
                }
            }

            return z;
        }

        int lines = (int)Math.Ceiling(((area.MaxY - area.MinY) / stepOver) - 1e-9) + 1;
        int samples = (int)Math.Ceiling(((area.MaxX - area.MinX) / p.SampleStep) - 1e-9) + 1;
        double X(int i) => samples == 1 ? area.MinX : area.MinX + ((area.MaxX - area.MinX) * i / (samples - 1));
        var paths = new List<List<(double X, double Z)>>[lines];
        double Y(int line) => lines == 1 ? area.MinY : area.MinY + ((area.MaxY - area.MinY) * line / (lines - 1));
        Cores.Each(lines, line =>
        {
            double y = Y(line);
            bool leftToRight = line % 2 == 0;
            var height = new double?[samples]; // null = fora do limite
            var rest = new bool[samples];
            for (int i = 0; i < samples; i++)
            {
                if (region is null || CamOperations.PointInside(region, new Point2(X(i), y)))
                {
                    double h = Height(X(i), y);
                    height[i] = h;
                    rest[i] = CutTo(h) - h > MinRest;
                }
            }

            List<(int From, int To)> spans = Spans(height, rest);
            if (!leftToRight)
            {
                spans.Reverse();
            }

            paths[line] = [];
            foreach ((int from, int to) in spans)
            {
                List<(double X, double Z)> path = Thin(Path(from, to, X, height, x => Height(x, y)));
                if (!leftToRight)
                {
                    path.Reverse();
                }

                paths[line].Add(path);
            }
        });

        bool any = false;
        for (int line = 0; line < lines; line++)
        {
            foreach (List<(double X, double Z)> path in paths[line])
            {
                Cut(moves, path, Y(line), tool, levels);
                any = true;
            }
        }

        return any;
    }

    /// <summary>Trechos com material, mais uma amostra de cada lado para entrar e sair pelo que os níveis já abriram.</summary>
    private static List<(int From, int To)> Spans(double?[] height, bool[] rest)
    {
        var spans = new List<(int From, int To)>();
        for (int i = 0; i < rest.Length; i++)
        {
            if (!rest[i])
            {
                continue;
            }

            int from = i > 0 && height[i - 1] is not null ? i - 1 : i;
            while (i + 1 < rest.Length && rest[i + 1])
            {
                i++;
            }

            int to = i + 1 < rest.Length && height[i + 1] is not null ? i + 1 : i;
            if (spans.Count > 0 && from <= spans[^1].To)
            {
                spans[^1] = (spans[^1].From, to);
            }
            else
            {
                spans.Add((from, to));
            }
        }

        return spans;
    }

    /// <summary>Percurso do trecho, conferido também entre as amostras: onde a reta entraria na sobra, divide; na parede, vai a prumo.</summary>
    private static List<(double X, double Z)> Path(int from, int to, Func<int, double> x, double?[] height, Func<double, double> heightAt)
    {
        const double lift = 2 * ChordError; // com ele, a reta com erro ainda fica acima da sobra
        var path = new List<(double X, double Z)> { (x(from), height[from]!.Value + lift) };
        for (int i = from + 1; i <= to; i++)
        {
            Add(x(i - 1), height[i - 1]!.Value + lift, x(i), height[i]!.Value + lift);
        }

        return path;

        void Add(double xa, double za, double xb, double zb)
        {
            double xm = (xa + xb) / 2, zm = heightAt(xm) + lift;
            bool split = Math.Abs(zb - za) > 3 * (xb - xa) || zm > ((za + zb) / 2) + ChordError
                || Above(0.25) || Above(0.75);
            if (split)
            {
                if (xb - xa > MinSplit)
                {
                    Add(xa, za, xm, zm);
                    Add(xm, zm, xb, zb);
                    return;
                }

                double top = Math.Max(zm, Math.Max(za, zb));
                if (top > za + 1e-9)
                {
                    path.Add((xa, top));
                }

                if (top > zb + 1e-9)
                {
                    path.Add((xb, top));
                }
            }

            path.Add((xb, zb));

            bool Above(double t) => heightAt(xa + (t * (xb - xa))) + lift > za + (t * (zb - za)) + ChordError;
        }
    }

    /// <summary>Tira os pontos que a reta entre os vizinhos já cobre (erro até <see cref="ChordError"/>); os trechos a prumo ficam.</summary>
    private static List<(double X, double Z)> Thin(List<(double X, double Z)> path)
    {
        var kept = new List<(double X, double Z)> { path[0] };
        int start = 0;
        while (start < path.Count - 1)
        {
            int end = start + 1;
            while (end + 1 < path.Count && Covers(start, end + 1))
            {
                end++;
            }

            kept.Add(path[end]);
            start = end;
        }

        return kept;

        bool Covers(int a, int b)
        {
            double dx = path[b].X - path[a].X;
            if (dx < 1e-9)
            {
                return false;
            }

            for (int i = a + 1; i < b; i++)
            {
                double z = path[a].Z + ((path[b].Z - path[a].Z) * (path[i].X - path[a].X) / dx);
                if (Math.Abs(z - path[i].Z) > ChordError)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private static void Cut(List<ToolMove> moves, List<(double X, double Z)> path, double y, CamTool tool, CamLevels levels)
    {
        bool first = moves.Count == 0;
        if (!first)
        {
            moves.Add(new ToolMove(MoveKind.Rapid, moves[^1].X, moves[^1].Y, levels.ClearanceZ));
        }

        moves.Add(new ToolMove(MoveKind.Rapid, path[0].X, y, first ? levels.SafeZ : levels.ClearanceZ));
        moves.Add(new ToolMove(MoveKind.Rapid, path[0].X, y, levels.ClearanceZ));
        moves.Add(new ToolMove(MoveKind.Feed, path[0].X, y, path[0].Z, Feed: tool.FeedZ));
        for (int i = 1; i < path.Count; i++)
        {
            double dx = path[i].X - path[i - 1].X, down = path[i - 1].Z - path[i].Z;
            double feed = tool.FeedXY;
            if (down > 1e-9)
            {
                feed = Math.Min(feed, Math.Floor(tool.FeedZ * Math.Sqrt((dx * dx) + (down * down)) / down));
            }

            moves.Add(new ToolMove(MoveKind.Feed, path[i].X, y, path[i].Z, Feed: feed));
        }
    }
}
