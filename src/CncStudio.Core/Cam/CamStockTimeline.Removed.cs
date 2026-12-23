using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-VISTA3D-01: região de onde cada operação tirou material (a superfície que ela deixou ou o volume que saiu), para pintar no 3D.
/// Sai dos instantâneos do bruto por operação; só exibição, na resolução da grade.
/// </summary>
public sealed partial class CamStockTimeline
{
    /// <summary>Rebaixo menor que isto (mm) não conta como material tirado.</summary>
    private const float RemovedTolerance = 1e-3f;

    /// <summary>
    /// Superfície que a operação <paramref name="index"/> deixou onde tirou material, no referencial do programa. Null sem estado,
    /// desligada ou quando ela não tirou nada. Não mexe no material mostrado.
    /// </summary>
    public SolidMesh? RemovedSurface(int index, uint color) => Removed(index, color, volume: false);

    /// <summary>Volume que a operação <paramref name="index"/> tirou (malha fechada), no referencial do programa. Null como em <see cref="RemovedSurface"/>.</summary>
    public SolidMesh? RemovedVolumeMesh(int index, uint color) => Removed(index, color, volume: true);

    /// <summary>
    /// Todas as operações juntas, cada uma na cor dela (<paramref name="colors"/>, uma por operação), no referencial do programa. Na
    /// superfície só entra o que chegou ao fim do programa: onde outra operação cortou depois, vale a cor dela. Null = nada tirado.
    /// </summary>
    public SolidMesh? AllRemoved(IReadOnlyList<uint> colors, bool volume)
    {
        SolidMesh mesh = SolidMesh.Create(4096);
        mesh.UseExplicitEdges();
        int last = States.ToList().FindLastIndex(s => s.Status == CamStockStatus.Ready);
        for (int i = 0; i <= last && i < colors.Count; i++)
        {
            AddRemoved(mesh, i, colors[i], volume, last);
        }

        return mesh.IndexCount > 0 ? mesh : null;
    }

    private SolidMesh? Removed(int index, uint color, bool volume)
    {
        SolidMesh mesh = SolidMesh.Create(1024);
        mesh.UseExplicitEdges();
        AddRemoved(mesh, index, color, volume, index);
        return mesh.IndexCount > 0 ? mesh : null;
    }

    /// <summary>Soma à malha o que a operação tirou; <paramref name="seen"/> = operação depois da qual a superfície é vista.</summary>
    private void AddRemoved(SolidMesh mesh, int index, uint color, bool volume, int seen)
    {
        if (index < 0 || index >= States.Count || States[index].Status != CamStockStatus.Ready)
        {
            return;
        }

        CamStockState? before = null;
        for (int i = index - 1; i >= 0 && before is null; i--)
        {
            before = States[i].Status == CamStockStatus.Ready ? States[i] : null;
        }

        if (Map is { } map && States[index].MapSnapshot is { } now && (before?.MapSnapshot ?? _initialMap) is { } was)
        {
            if (volume)
            {
                VolumeFromMap(mesh, map, was.Heights, now.Heights, color);
            }
            else
            {
                RemovedFromMap(mesh, map, was.Heights, now.Heights, States[seen].MapSnapshot!.Heights, color);
            }
        }
        else if (Voxels is { } voxels && States[index].VoxelSnapshot is { } bits && (before?.VoxelSnapshot ?? _initialVoxels) is { } old)
        {
            RemovedFromVoxels(mesh, voxels, old, bits, volume ? bits : States[seen].VoxelSnapshot!, color, volume);
        }
    }

    // final = alturas no momento em que se olha: o que já foi cortado depois não aparece
    private static void RemovedFromMap(SolidMesh mesh, HeightMap map, float[] was, float[] now, float[] final, uint color)
    {
        int columns = map.Columns, rows = map.Rows;
        double cell = map.CellSize;
        // um fio acima do material, para não disputar o mesmo plano com ele
        double lift = cell * 0.1;
        float through = (float)map.BottomZ + RemovedTolerance;
        bool Cut(int k) => was[k] - now[k] > RemovedTolerance;
        bool Floor(int k) => Cut(k) && now[k] - final[k] <= RemovedTolerance;

        for (int row = 0; row < rows; row++)
        {
            double y0 = map.OriginY + (row * cell), y1 = y0 + cell;
            for (int column = 0; column < columns; column++)
            {
                int k = (row * columns) + column;
                if (!Cut(k))
                {
                    continue;
                }

                double x0 = map.OriginX + (column * cell), x1 = x0 + cell;
                Wall(column, row, 1, 0, new(x1 - lift, y0, 0), new(x1 - lift, y1, 0));
                Wall(column, row, -1, 0, new(x0 + lift, y0, 0), new(x0 + lift, y1, 0));
                Wall(column, row, 0, 1, new(x0, y1 - lift, 0), new(x1, y1 - lift, 0));
                Wall(column, row, 0, -1, new(x0, y0 + lift, 0), new(x1, y0 + lift, 0));

                // fundo: células seguidas na mesma altura viram um retângulo; onde passou do outro lado não há fundo
                if (now[k] <= through || !Floor(k) || (column > 0 && Floor(k - 1) && now[k - 1] == now[k]))
                {
                    continue;
                }

                int end = column + 1;
                while (end < columns && Floor(k + end - column) && now[k + end - column] == now[k])
                {
                    end++;
                }

                double z = now[k] + lift, xe = map.OriginX + (end * cell);
                mesh.AddQuad(new(x0, y0, z), new(xe, y0, z), new(xe, y1, z), new(x0, y1, z), new Point3(0, 0, 1), color,
                    end == column + 1 ? Slope(column, row) : null);
            }
        }

        return;

        // parede que esta operação deixou: do fundo da célula até o material vizinho, sem passar da altura que havia antes
        void Wall(int column, int row, int dx, int dy, Point3 a, Point3 b)
        {
            int c = column + dx, r = row + dy;
            if (c < 0 || r < 0 || c >= columns || r >= rows)
            {
                return;
            }

            int k = (row * columns) + column;
            float low = now[k], high = Math.Min(final[(r * columns) + c], was[k]);
            if (high - low <= RemovedTolerance)
            {
                return;
            }

            var normal = new Point3(-dx, -dy, 0);
            Point3 shade = high - low <= 2 * cell ? Slope(column, row) : WallShade(column, row, normal);
            mesh.AddQuad(a with { Z = low }, b with { Z = low }, b with { Z = high }, a with { Z = high }, normal, color, shade);
        }

        // luz da superfície inclinada (3D em degraus): pela altura das vizinhas próximas
        Point3 Slope(int column, int row)
        {
            float z = now[(row * columns) + column];
            double Near(int dx, int dy)
            {
                int c = Math.Clamp(column + dx, 0, columns - 1), r = Math.Clamp(row + dy, 0, rows - 1);
                double d = final[(r * columns) + c] - z;
                return Math.Abs(d) <= 2 * cell ? d : 0;
            }

            return new Point3(Near(-1, 0) - Near(1, 0), Near(0, -1) - Near(0, 1), 2 * cell);
        }

        // luz da parede em degraus: média do lado onde ficou material
        Point3 WallShade(int column, int row, Point3 normal)
        {
            float z = now[(row * columns) + column];
            double sx = 0, sy = 0;
            for (int r = Math.Max(0, row - 2); r <= Math.Min(rows - 1, row + 2); r++)
            {
                for (int c = Math.Max(0, column - 2); c <= Math.Min(columns - 1, column + 2); c++)
                {
                    if (final[(r * columns) + c] - z > 2 * cell)
                    {
                        sx -= c - column;
                        sy -= r - row;
                    }
                }
            }

            return (sx * normal.X) + (sy * normal.Y) > 0 ? new Point3(sx, sy, 0) : normal;
        }
    }

    // cada célula rebaixada é uma coluna de now a was; só saem as faces da volta (o que encosta em outra coluna fica por dentro)
    private static void VolumeFromMap(SolidMesh mesh, HeightMap map, float[] was, float[] now, uint color)
    {
        int columns = map.Columns, rows = map.Rows;
        double cell = map.CellSize;
        bool Cut(int k) => was[k] - now[k] > RemovedTolerance;

        for (int row = 0; row < rows; row++)
        {
            double y0 = map.OriginY + (row * cell), y1 = y0 + cell;
            for (int column = 0; column < columns; column++)
            {
                int k = (row * columns) + column;
                if (!Cut(k))
                {
                    continue;
                }

                double x0 = map.OriginX + (column * cell), x1 = x0 + cell;
                Side(column, row, 1, 0, new(x1, y0, 0), new(x1, y1, 0));
                Side(column, row, -1, 0, new(x0, y0, 0), new(x0, y1, 0));
                Side(column, row, 0, 1, new(x0, y1, 0), new(x1, y1, 0));
                Side(column, row, 0, -1, new(x0, y0, 0), new(x1, y0, 0));
                Cap(was, 1);
                Cap(now, -1);

                // topo e fundo: células seguidas na mesma altura viram um retângulo
                void Cap(float[] heights, int up)
                {
                    if (column > 0 && Cut(k - 1) && heights[k - 1] == heights[k])
                    {
                        return;
                    }

                    int end = column + 1;
                    while (end < columns && Cut(k + end - column) && heights[k + end - column] == heights[k])
                    {
                        end++;
                    }

                    double z = heights[k], xe = map.OriginX + (end * cell);
                    mesh.AddQuad(new(x0, y0, z), new(xe, y0, z), new(xe, y1, z), new(x0, y1, z), new Point3(0, 0, up), color);
                }
            }
        }

        return;

        void Side(int column, int row, int dx, int dy, Point3 a, Point3 b)
        {
            int c = column + dx, r = row + dy, k = (row * columns) + column, n = (r * columns) + c;
            float low = now[k], high = was[k];
            if (c < 0 || r < 0 || c >= columns || r >= rows || !Cut(n))
            {
                Strip(low, high);
                return;
            }

            Strip(low, Math.Min(high, now[n]));
            Strip(Math.Max(low, was[n]), high);

            void Strip(float from, float to)
            {
                if (to > from)
                {
                    mesh.AddQuad(a with { Z = from }, b with { Z = from }, b with { Z = to }, a with { Z = to }, new Point3(dx, dy, 0), color, Outward(column, row, dx, dy));
                }
            }
        }

        // luz do lado em degraus: média para fora do que saiu
        Point3 Outward(int column, int row, int dx, int dy)
        {
            double sx = 0, sy = 0;
            for (int r = Math.Max(0, row - 2); r <= Math.Min(rows - 1, row + 2); r++)
            {
                for (int c = Math.Max(0, column - 2); c <= Math.Min(columns - 1, column + 2); c++)
                {
                    if (Cut((r * columns) + c))
                    {
                        sx -= c - column;
                        sy -= r - row;
                    }
                }
            }

            return (sx * dx) + (sy * dy) > 0 ? new Point3(sx, sy, 0) : new Point3(dx, dy, 0);
        }
    }

    private static void RemovedFromVoxels(SolidMesh mesh, VoxelStock voxels, ulong[] was, ulong[] now, ulong[] final, uint color, bool volume)
    {
        double h = voxels.VoxelSize, lift = volume ? 0 : h * 0.1;
        for (int z = 0; z < voxels.Nz; z++)
        {
            for (int y = 0; y < voxels.Ny; y++)
            {
                for (int x = 0; x < voxels.Nx; x++)
                {
                    if (!voxels.IsSolidIn(was, x, y, z) || voxels.IsSolidIn(now, x, y, z))
                    {
                        continue;
                    }

                    var center = new Point3(voxels.OriginX + ((x + 0.5) * h), voxels.OriginY + ((y + 0.5) * h), voxels.OriginZ + ((z + 0.5) * h));
                    Face(x, y, z, center, new(1, 0, 0), new(0, 1, 0), new(0, 0, 1));
                    Face(x, y, z, center, new(0, 1, 0), new(0, 0, 1), new(1, 0, 0));
                    Face(x, y, z, center, new(0, 0, 1), new(1, 0, 0), new(0, 1, 0));
                }
            }
        }

        return;

        void Face(int x, int y, int z, Point3 center, Point3 axis, Point3 u, Point3 v)
        {
            foreach (int sign in (ReadOnlySpan<int>)[1, -1])
            {
                Point3 to = Times(axis, sign);
                int nx = x + (int)to.X, ny = y + (int)to.Y, nz = z + (int)to.Z;
                bool kept = voxels.IsSolidIn(final, nx, ny, nz);
                // superfície: só onde ficou material; volume: toda a volta do que saiu
                if (volume ? !kept && voxels.IsSolidIn(was, nx, ny, nz) : !kept)
                {
                    continue;
                }

                Point3 c = center + Times(to, (h / 2) - lift), du = Times(u, h / 2), dv = Times(v, h / 2);
                Point3 normal = Times(to, volume ? 1 : -1);
                mesh.AddQuad(c - du - dv, c + du - dv, c + du + dv, c - du + dv, normal, color, volume ? null : Shade(x, y, z, normal));
            }
        }

        static Point3 Times(Point3 p, double k) => new(p.X * k, p.Y * k, p.Z * k);

        Point3 Shade(int x, int y, int z, Point3 normal)
        {
            var sum = new Point3(0, 0, 0);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (voxels.IsSolidIn(final, x + dx, y + dy, z + dz))
                        {
                            sum -= new Point3(dx, dy, dz);
                        }
                    }
                }
            }

            return (sum.X * normal.X) + (sum.Y * normal.Y) + (sum.Z * normal.Z) > 0 ? sum : normal;
        }
    }
}
