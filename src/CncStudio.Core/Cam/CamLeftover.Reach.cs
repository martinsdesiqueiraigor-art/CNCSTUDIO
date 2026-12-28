using CncStudio.Core.Cam3D;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>CAM-DESBASTE-ENTRADAS-01: material que um desbaste 3D deixou porque a fresa não cabe ali.</summary>
public sealed partial class CamLeftover
{
    /// <summary>Volume (mm³) abaixo do qual o que ficou não vira aviso.</summary>
    private const double SmallUnreached = 10;

    private readonly List<LeftoverRegion> _unreached = [];

    /// <summary>
    /// O que ficou acima da peça além da sobra e de uma camada (o degrau entre duas camadas é normal): ali a fresa não chegou. Tiras de uma
    /// célula não contam. Null = chegou em tudo.
    /// </summary>
    private static LeftoverRegion? Unreached(HeightMap grid, float[] now, bool[] area, float[] part, int index, CamOperationSpec s)
    {
        if (s is not { Kind: JobOpKind.Rough3D, Surface3D: { Rest: null } p })
        {
            return null;
        }

        int columns = grid.Columns, rows = grid.Rows, reach = (int)Math.Ceiling(p.WallStock / grid.CellSize) + 1;
        double normal = p.FloorStock + s.Levels.StepDown + grid.CellSize + Cusp(s.Tool.Radius, p);
        var over = new bool[now.Length];
        for (int k = 0; k < now.Length; k++)
        {
            over[k] = area[k] && !float.IsNaN(part[k]) && now[k] - Math.Max(s.Levels.BottomZ, part[k]) > normal
                && now[k] - Math.Max(s.Levels.BottomZ, Highest(part, columns, rows, k % columns, k / columns, reach)) > normal;
        }

        Sum? sum = null;
        for (int row = 1; row < rows - 1; row++)
        {
            for (int column = 1; column < columns - 1; column++)
            {
                int k = (row * columns) + column;
                if (over[k] && over[k - 1] && over[k + 1] && over[k - columns] && over[k + columns])
                {
                    float low = (float)Math.Max(s.Levels.BottomZ, part[k]);
                    (sum ??= new Sum()).Add(column, row, now[k] - low, low);
                }
            }
        }

        return sum is null || sum.Total * grid.CellSize * grid.CellSize < SmallUnreached ? null : Region(grid, index, sum);
    }

    /// <summary>Altura da crista que a ponta redonda deixa entre duas passadas.</summary>
    private static double Cusp(double radius, Surface3DParams p)
    {
        double corner = CamSurface3D.ShapeOf(JobOpKind.Rough3D, p.ToolType) switch { CutterShape.Ball => radius, CutterShape.BullNose => p.CornerRadius, _ => 0 };
        double half = Math.Min(corner, p.StepOver / 2);
        return corner - Math.Sqrt((corner * corner) - (half * half));
    }

    private static LeftoverRegion Region(HeightMap map, int index, Sum f) => new(index, f.Total * map.CellSize * map.CellSize, f.Height,
        map.OriginX + (f.MinColumn * map.CellSize), map.OriginY + (f.MinRow * map.CellSize),
        map.OriginX + ((f.MaxColumn + 1) * map.CellSize), map.OriginY + ((f.MaxRow + 1) * map.CellSize), f.MinZ, f.MaxZ);
}
