using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-RESTO-01: cópia do bruto (grade de alturas) antes de uma operação de resto, no referencial do trabalho. Fora da grade e nas
/// células vazias do bruto (cilindro, tubo) não há material. Simulação é verificação, nunca garantia: quem usa alarga o material pela
/// célula (<see cref="CellSize"/>) para não entrar num resto que a grade não viu.
/// </summary>
public sealed class RestStock
{
    private readonly float[] _heights;
    private readonly bool[]? _empty;
    private readonly double _originX, _originY, _zeroZ;
    private readonly int _columns, _rows;

    private RestStock(float[] heights, bool[]? empty, double originX, double originY, int columns, int rows, double cellSize, double zeroZ)
    {
        _heights = heights;
        _empty = empty;
        _originX = originX;
        _originY = originY;
        _columns = columns;
        _rows = rows;
        CellSize = cellSize;
        _zeroZ = zeroZ;
    }

    /// <summary>Tamanho da célula da grade do bruto (mm).</summary>
    public double CellSize { get; }

    /// <summary>
    /// Copia o estado atual de <paramref name="map"/>. <paramref name="zero"/>: o zero que desloca as operações para a grade (o mesmo do
    /// bruto por operação).
    /// </summary>
    public static RestStock From(HeightMap map, Point3 zero)
    {
        ArgumentNullException.ThrowIfNull(map);
        bool[]? empty = null;
        if (map.HasEmptyCells)
        {
            empty = new bool[map.Columns * map.Rows];
            for (int r = 0; r < map.Rows; r++)
            {
                for (int c = 0; c < map.Columns; c++)
                {
                    empty[(r * map.Columns) + c] = map.IsEmptyCell(c, r);
                }
            }
        }

        return new RestStock(map.Heights.ToArray(), empty, map.OriginX + zero.X, map.OriginY + zero.Y, map.Columns, map.Rows, map.CellSize, zero.Z);
    }

    /// <summary>Há material acima de <paramref name="z"/> no ponto (x, y) do trabalho.</summary>
    public bool HasMaterialAbove(double x, double y, double z) => TopAt(x, y) is { } top && top > z;

    /// <summary>Topo do material no ponto (x, y) do trabalho; null fora do bruto.</summary>
    public double? TopAt(double x, double y)
    {
        int c = (int)Math.Floor((x - _originX) / CellSize);
        int r = (int)Math.Floor((y - _originY) / CellSize);
        if (c < 0 || r < 0 || c >= _columns || r >= _rows)
        {
            return null;
        }

        int k = (r * _columns) + c;
        return _empty is { } e && e[k] ? null : _heights[k] + _zeroZ;
    }
}
