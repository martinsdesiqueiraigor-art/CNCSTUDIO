using CncStudio.Core.Cam;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam3D;

/// <summary>O que o <see cref="LoopPath"/> pergunta à área que está sendo cortada.</summary>
internal interface ILoopField
{
    double Step { get; }

    ToolProfile Profile { get; }

    /// <summary>Altura da ponta em que a fresa encosta na peça (com o sobremetal), nunca abaixo do fundo.</summary>
    double Height(Point2 p);

    /// <summary>Com a ponta em <paramref name="z"/> a fresa ainda tira material que é desta operação.</summary>
    bool Gains(Point2 p, double z);

    /// <summary>A ligação entre duas voltas pode passar aqui.</summary>
    bool Clear(Point2 p, double z);
}

/// <summary>Grade de posições da fresa com contornos fechados e distância até eles (tirado do <see cref="SurfaceRest"/>, comum ao desbaste em voltas).</summary>
internal abstract class LoopGrid
{
    /// <summary>Distância que a volta guarda da parede (mm), maior que o erro das retas.</summary>
    public const double WallGap = 0.01;

    public double Step { get; protected init; }

    protected double X0 { get; init; }

    protected double Y0 { get; init; }

    protected int Columns { get; init; }

    protected int Rows { get; init; }

    protected CancellationToken Cancel { get; init; }

    public Point2 At(int node) => new(X0 + (node % Columns * Step), Y0 + (node / Columns * Step));

    /// <summary>Os lados de uma volta fechada.</summary>
    protected static IEnumerable<(Point2 A, Point2 B)> Pieces(List<Point2> loop) => loop.Select((a, i) => (a, loop[(i + 1) % loop.Count]));

    /// <summary>A borda afastada <see cref="WallGap"/> para dentro da máscara, para a reta com erro não entrar na parede.</summary>
    protected static List<Point2> Inward(List<Point2> loop)
    {
        var moved = new List<Point2>(loop.Count);
        for (int i = 0; i < loop.Count; i++)
        {
            Point2 a = loop[(i + loop.Count - 1) % loop.Count], b = loop[(i + 1) % loop.Count];
            double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt((dx * dx) + (dy * dy));
            moved.Add(length < 1e-9 ? loop[i] : new Point2(loop[i].X - (dy / length * WallGap), loop[i].Y + (dx / length * WallGap)));
        }

        return moved;
    }

    /// <summary>Distância de cada nó à borda: o trecho mais perto passa de vizinho em vizinho, em varreduras de ida e volta.</summary>
    protected double[] Distance(IEnumerable<(Point2 A, Point2 B)> from)
    {
        var distance = new double[Columns * Rows];
        Array.Fill(distance, double.PositiveInfinity);
        var nearest = new int[Columns * Rows];
        Array.Fill(nearest, -1);
        var pieces = new List<(Point2 A, Point2 B)>();
        foreach ((Point2 a, Point2 b) in from)
        {
            pieces.Add((a, b));
            int column = (int)Math.Floor((a.X - X0) / Step), row = (int)Math.Floor((a.Y - Y0) / Step);
            for (int r = row; r <= row + 1; r++)
            {
                for (int c = column; c <= column + 1; c++)
                {
                    Try(c, r, pieces.Count - 1);
                }
            }
        }

        for (int sweep = 0; sweep < 2; sweep++)
        {
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Columns; c++)
                {
                    From(c, r, c - 1, r);
                    From(c, r, c - 1, r - 1);
                    From(c, r, c, r - 1);
                    From(c, r, c + 1, r - 1);
                }

                for (int c = Columns - 2; c >= 0; c--)
                {
                    From(c, r, c + 1, r);
                }
            }

            for (int r = Rows - 1; r >= 0; r--)
            {
                for (int c = Columns - 1; c >= 0; c--)
                {
                    From(c, r, c + 1, r);
                    From(c, r, c + 1, r + 1);
                    From(c, r, c, r + 1);
                    From(c, r, c - 1, r + 1);
                }

                for (int c = 1; c < Columns; c++)
                {
                    From(c, r, c - 1, r);
                }
            }
        }

        return distance;

        void From(int c, int r, int c2, int r2)
        {
            if (c2 >= 0 && r2 >= 0 && c2 < Columns && r2 < Rows && nearest[(r2 * Columns) + c2] is >= 0 and int piece)
            {
                Try(c, r, piece);
            }
        }

        void Try(int c, int r, int piece)
        {
            if (c < 0 || r < 0 || c >= Columns || r >= Rows)
            {
                return;
            }

            int k = (r * Columns) + c;
            (Point2 a, Point2 b) = pieces[piece];
            double d = ToSegment(At(k), a, b);
            if (d < distance[k])
            {
                distance[k] = d;
                nearest[k] = piece;
            }
        }
    }

    private static double ToSegment(Point2 p, Point2 a, Point2 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = (dx * dx) + (dy * dy);
        double t = l2 < 1e-18 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2, 0, 1);
        double ex = p.X - a.X - (t * dx), ey = p.Y - a.Y - (t * dy);
        return Math.Sqrt((ex * ex) + (ey * ey));
    }

    /// <summary>
    /// Contornos fechados entre nós de dentro e de fora (quadrados marchantes), com o lado de dentro à esquerda. <paramref name="cross"/>
    /// dá o ponto entre um nó de dentro e o vizinho de fora. Nós de dentro só na diagonal não se ligam.
    /// </summary>
    protected List<List<Point2>> Trace(Func<int, bool> inside, Func<int, int, Point2> cross)
    {
        // cada aresta da grade cortada: 2·nó = para a direita, 2·nó + 1 = para cima
        var next = new Dictionary<int, int>();
        for (int r = 0; r < Rows - 1; r++)
        {
            for (int c = 0; c < Columns - 1; c++)
            {
                int k = (r * Columns) + c;
                bool a = inside(k), b = inside(k + 1), d = inside(k + Columns), e = inside(k + Columns + 1);
                int bottom = 2 * k, left = bottom + 1, right = (2 * (k + 1)) + 1, top = 2 * (k + Columns);
                switch ((a ? 1 : 0) | (b ? 2 : 0) | (e ? 4 : 0) | (d ? 8 : 0))
                {
                    case 1: next[bottom] = left; break;
                    case 2: next[right] = bottom; break;
                    case 3: next[right] = left; break;
                    case 4: next[top] = right; break;
                    case 5: next[bottom] = left; next[top] = right; break;
                    case 6: next[top] = bottom; break;
                    case 7: next[top] = left; break;
                    case 8: next[left] = top; break;
                    case 9: next[bottom] = top; break;
                    case 10: next[right] = bottom; next[left] = top; break;
                    case 11: next[right] = top; break;
                    case 12: next[left] = right; break;
                    case 13: next[bottom] = right; break;
                    case 14: next[left] = bottom; break;
                }
            }
        }

        int[] edges = [.. next.Keys];
        var points = new Point2[edges.Length];
        Cores.Each(edges.Length, i =>
        {
            int a = edges[i] / 2, b = edges[i] % 2 == 0 ? a + 1 : a + Columns;
            points[i] = inside(a) ? cross(a, b) : cross(b, a);
        }, Cancel);
        var at = new Dictionary<int, Point2>(edges.Length);
        for (int i = 0; i < edges.Length; i++)
        {
            at[edges[i]] = points[i];
        }

        var loops = new List<List<Point2>>();
        foreach (int first in edges)
        {
            if (!next.ContainsKey(first))
            {
                continue;
            }

            var loop = new List<Point2>();
            int edge = first;
            while (next.Remove(edge, out int following))
            {
                if (loop.Count == 0 || LoopPath.Apart(loop[^1], at[edge]) > 1e-6)
                {
                    loop.Add(at[edge]);
                }

                edge = following;
            }

            if (loop.Count > 1 && LoopPath.Apart(loop[0], loop[^1]) <= 1e-6)
            {
                loop.RemoveAt(loop.Count - 1);
            }

            if (loop.Count >= 3)
            {
                loops.Add(loop);
            }
        }

        return loops;
    }
}
