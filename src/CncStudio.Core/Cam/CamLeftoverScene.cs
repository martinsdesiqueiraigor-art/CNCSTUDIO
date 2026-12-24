using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Cam;

/// <summary>
/// Desenho da vista "Ver sobra" (CAM-SOBRA-01), no referencial do programa: as malhas de cor sobre o material e o contorno da sobra
/// (segmentos x, y, z de duas pontas), que aparece mesmo por trás da peça. Só mostra.
/// </summary>
public sealed record CamLeftoverScene(IReadOnlyList<SceneObjectState> Objects, float[] Outline)
{
    /// <summary>Folga sobre o material, para a cor não sumir dentro dele.</summary>
    private const double Lift = 0.05;

    /// <summary><paramref name="onlyGouge"/>: fora da vista "Ver sobra", só o corte além da peça.</summary>
    public static CamLeftoverScene Build(CamLeftoverResult result, uint leftover, uint programmed, uint gouge, bool onlyGouge = false)
    {
        ArgumentNullException.ThrowIfNull(result);
        var objects = new List<SceneObjectState>();
        foreach ((LeftoverCell kind, string id, uint color) in new[]
        {
            (LeftoverCell.Programmed, "programado", programmed), (LeftoverCell.Leftover, "sobra", leftover), (LeftoverCell.Gouge, "gouge", gouge),
        })
        {
            if (result.Cells.Contains(kind) && (kind == LeftoverCell.Gouge || !onlyGouge))
            {
                objects.Add(new SceneObjectState(id, SceneRole.Fixture, Mesh(result, kind, color), 1, Point3.Origin, true));
            }
        }

        return new CamLeftoverScene(objects, onlyGouge ? [] : Border(result));
    }

    /// <summary>Topo de cada célula e as paredes que descem até a vizinha (ou até onde o material deveria ter saído).</summary>
    private static SolidMesh Mesh(CamLeftoverResult r, LeftoverCell kind, uint color)
    {
        SolidMesh mesh = SolidMesh.Create(4096);
        mesh.UseExplicitEdges();
        double cell = r.CellSize;
        for (int row = 0; row < r.Rows; row++)
        {
            for (int column = 0; column < r.Columns; column++)
            {
                int k = (row * r.Columns) + column;
                if (r.Cells[k] != kind)
                {
                    continue;
                }

                float h = r.Heights[k];
                double top = h + Lift, y0 = r.OriginY + (row * cell), y1 = y0 + cell;
                Point3 tilt = Tilt(r, column, row);
                int first = column;
                // trecho plano da linha vira um retângulo só
                while (column + 1 < r.Columns && r.Cells[k + 1] == kind && r.Heights[k + 1] == h && Tilt(r, column + 1, row) == tilt)
                {
                    column++;
                    k++;
                }

                double x0 = r.OriginX + (first * cell), x1 = r.OriginX + ((column + 1) * cell);
                mesh.AddQuad(new(x0, y0, top), new(x1, y0, top), new(x1, y1, top), new(x0, y1, top), new(0, 0, 1), color, tilt);
                Wall(column, row, 1, 0, new(x1, y0, 0), new(x1, y1, 0));
                Wall(first, row, -1, 0, new(x0, y1, 0), new(x0, y0, 0));
                for (int c = first; c <= column; c++)
                {
                    double a = r.OriginX + (c * cell), b = a + cell;
                    Wall(c, row, 0, 1, new(b, y1, 0), new(a, y1, 0));
                    Wall(c, row, 0, -1, new(a, y0, 0), new(b, y0, 0));
                }
            }
        }

        return mesh;

        void Wall(int column, int row, int dx, int dy, Point3 a, Point3 b)
        {
            int c = column + dx, l = row + dy;
            if (c < 0 || l < 0 || c >= r.Columns || l >= r.Rows)
            {
                return;
            }

            int here = (row * r.Columns) + column, next = (l * r.Columns) + c;
            double low = Math.Max(r.Floor[here], r.Heights[next]), high = r.Heights[here] + Lift;
            if ((r.Cells[next] == kind && r.Heights[next] >= r.Heights[here] - 1e-3) || high - low < Lift + 0.01)
            {
                return;
            }

            double ox = dx * Lift, oy = dy * Lift;
            Point3 pa = new(a.X + ox, a.Y + oy, low), pb = new(b.X + ox, b.Y + oy, low);
            // sombra quase de topo: a parede fina da sobra continua na cor viva
            mesh.AddQuad(pa, pb, pb with { Z = high }, pa with { Z = high }, new(dx, dy, 0), color, new Point3(dx * 0.35, dy * 0.35, 1));
        }
    }

    /// <summary>Direção da luz no topo da célula: acompanha a inclinação suave, ignora degrau.</summary>
    private static Point3 Tilt(CamLeftoverResult r, int column, int row)
    {
        float h = r.Heights[(row * r.Columns) + column];
        double Rise(int dx, int dy)
        {
            int c = Math.Clamp(column + dx, 0, r.Columns - 1), l = Math.Clamp(row + dy, 0, r.Rows - 1);
            double d = r.Heights[(l * r.Columns) + c] - h;
            return Math.Abs(d) < 2 * r.CellSize ? d : 0;
        }

        return new Point3(Rise(-1, 0) - Rise(1, 0), Rise(0, -1) - Rise(0, 1), 2 * r.CellSize);
    }

    private static float[] Border(CamLeftoverResult r)
    {
        var lines = new List<float>();
        double cell = r.CellSize;
        bool Leftover(int c, int l) => c >= 0 && l >= 0 && c < r.Columns && l < r.Rows && r.Cells[(l * r.Columns) + c] == LeftoverCell.Leftover;
        for (int row = 0; row < r.Rows; row++)
        {
            for (int column = 0; column < r.Columns; column++)
            {
                if (!Leftover(column, row))
                {
                    continue;
                }

                float x0 = (float)(r.OriginX + (column * cell)), x1 = (float)(x0 + cell), y0 = (float)(r.OriginY + (row * cell)), y1 = (float)(y0 + cell);
                float z = (float)(r.Heights[(row * r.Columns) + column] + (2 * Lift));
                if (!Leftover(column + 1, row))
                {
                    lines.AddRange([x1, y0, z, x1, y1, z]);
                }

                if (!Leftover(column - 1, row))
                {
                    lines.AddRange([x0, y0, z, x0, y1, z]);
                }

                if (!Leftover(column, row + 1))
                {
                    lines.AddRange([x0, y1, z, x1, y1, z]);
                }

                if (!Leftover(column, row - 1))
                {
                    lines.AddRange([x0, y0, z, x1, y0, z]);
                }
            }
        }

        return [.. lines];
    }
}
