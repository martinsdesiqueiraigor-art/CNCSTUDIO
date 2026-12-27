using System.Runtime.InteropServices;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Cam3D;

/// <summary>
/// CAM-DESEMPENHO-01: triângulos da malha numa grade em XY, para achar depressa os que podem segurar a ferramenta num ponto. Cada célula
/// guarda a caixa e o Z mais alto dos seus triângulos, do mais alto para o mais baixo: quando o próximo já fica baixo demais, os outros
/// da célula também ficam. Não guarda nada entre as consultas: vale em qualquer thread ao mesmo tempo.
/// </summary>
internal sealed class CutterGrid
{
    /// <summary>
    /// Folga (mm) dos descartes: cobre o arredondamento da caixa e o da conta. Só decide quem é testado; a altura sai da conta exata.
    /// </summary>
    public const double Slack = 0.01;

    /// <summary>Um triângulo numa célula. <see cref="Column"/> e <see cref="Row"/>: a primeira célula dele.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal readonly record struct Item(int Triangle, float Top, float MinX, float MaxX, float MinY, float MaxY, ushort Column, ushort Row);

    private readonly double _r, _cell, _minX, _minY;
    private readonly int _cols, _rows;
    private readonly int[] _start; // célula k: itens de _start[k] até _start[k + 1]
    private readonly Item[] _items;

    public CutterGrid(TriangleMesh mesh, double radius)
    {
        _r = radius;
        _minX = mesh.Bounds.Min.X;
        _minY = mesh.Bounds.Min.Y;
        Point3 size = mesh.Size;
        _cell = Math.Max(Math.Max(radius, 0.5), Math.Max(size.X, size.Y) / 128);
        _cols = (int)(size.X / _cell) + 1;
        _rows = (int)(size.Y / _cell) + 1;
        _start = new int[(_cols * _rows) + 1];
        Each(mesh, (cell, _) => _start[cell + 1]++);
        for (int k = 1; k < _start.Length; k++)
        {
            _start[k] += _start[k - 1];
        }

        _items = new Item[_start[^1]];
        int[] next = _start[..^1];
        Each(mesh, (cell, item) => _items[next[cell]++] = item);
        for (int k = 0; k + 1 < _start.Length; k++)
        {
            Cell(k).Sort(static (a, b) => b.Top.CompareTo(a.Top));
        }
    }

    private void Each(TriangleMesh mesh, Action<int, Item> visit)
    {
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            (Point3 a, Point3 b, Point3 c) = mesh.Triangle(i);
            double x0 = Math.Min(a.X, Math.Min(b.X, c.X)), x1 = Math.Max(a.X, Math.Max(b.X, c.X));
            double y0 = Math.Min(a.Y, Math.Min(b.Y, c.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            int c0 = Col(x0), c1 = Col(x1), r0 = Row(y0), r1 = Row(y1);
            var item = new Item(i, (float)Math.Max(a.Z, Math.Max(b.Z, c.Z)), (float)x0, (float)x1, (float)y0, (float)y1, (ushort)c0, (ushort)r0);
            for (int row = r0; row <= r1; row++)
            {
                for (int col = c0; col <= c1; col++)
                {
                    visit((row * _cols) + col, item);
                }
            }
        }
    }

    private Span<Item> Cell(int k) => _items.AsSpan(_start[k], _start[k + 1] - _start[k]);

    private int Col(double x) => Math.Clamp((int)Math.Floor((x - _minX) / _cell), 0, _cols - 1);

    private int Row(double y) => Math.Clamp((int)Math.Floor((y - _minY) / _cell), 0, _rows - 1);

    /// <summary>A ferramenta em (x, y) passa longe da malha inteira.</summary>
    public bool Misses(double x, double y) =>
        x + _r < _minX || x - _r > _minX + (_cols * _cell) || y + _r < _minY || y - _r > _minY + (_rows * _cell);

    /// <summary>
    /// Passa por cada triângulo que ainda pode encostar na ferramenta em (x, y), uma vez cada. <paramref name="round"/>: a ponta é uma
    /// esfera do raio da grade (falso = disco plano).
    /// </summary>
    public Search At(double x, double y, bool round) => new(this, x, y, round);

    /// <summary>Marca por célula: tem algum triângulo de <paramref name="chosen"/>.</summary>
    public bool[] CellsWith(IReadOnlyList<bool> chosen)
    {
        var cells = new bool[_cols * _rows];
        for (int k = 0; k < cells.Length; k++)
        {
            foreach (ref readonly Item item in Cell(k))
            {
                cells[k] |= chosen[item.Triangle];
            }
        }

        return cells;
    }

    /// <summary>Alguma célula ao alcance de (x, y) está marcada.</summary>
    public bool Near(bool[] cells, double x, double y)
    {
        for (int row = Row(y - _r); row <= Row(y + _r); row++)
        {
            for (int col = Col(x - _r); col <= Col(x + _r); col++)
            {
                if (cells[(row * _cols) + col])
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>A busca de uma posição: começa na célula do meio, a que costuma dar logo uma altura perto da final.</summary>
    internal ref struct Search
    {
        private readonly CutterGrid _grid;
        private readonly double _x, _y, _reach2;
        private readonly bool _round;
        private readonly int _c0, _c1, _r0, _r1, _middle, _count;
        private ReadOnlySpan<Item> _cell;
        private int _at, _step, _col, _row;

        public Search(CutterGrid grid, double x, double y, bool round)
        {
            (_grid, _x, _y, _round) = (grid, x, y, round);
            double reach = grid._r + (Slack / 10);
            _reach2 = reach * reach;
            (_c0, _c1, _r0, _r1) = (grid.Col(x - grid._r), grid.Col(x + grid._r), grid.Row(y - grid._r), grid.Row(y + grid._r));
            _count = (_c1 - _c0 + 1) * (_r1 - _r0 + 1);
            _middle = ((grid.Row(y) - _r0) * (_c1 - _c0 + 1)) + grid.Col(x) - _c0;
            _step = -1;
        }

        /// <summary>
        /// Próximo triângulo que pode passar de <paramref name="best"/> (a altura do centro da esfera ou do disco achada até aqui); −1 = acabou.
        /// </summary>
        public int Next(double best)
        {
            while (true)
            {
                while (_at < _cell.Length)
                {
                    ref readonly Item t = ref _cell[_at++];
                    double over = best - Slack - t.Top; // quanto a altura achada passa do ponto mais alto dele
                    if (over > 0 && (!_round || over * over > _reach2))
                    {
                        _at = _cell.Length; // os seguintes da célula são mais baixos
                        break;
                    }

                    // o mesmo triângulo está em várias células: vale só na primeira delas dentro da busca
                    if (Math.Max(t.Column, _c0) != _col || Math.Max(t.Row, _r0) != _row)
                    {
                        continue;
                    }

                    double dx = Math.Max(0, Math.Max(t.MinX - _x, _x - t.MaxX)), dy = Math.Max(0, Math.Max(t.MinY - _y, _y - t.MaxY));
                    double left = _reach2 - (dx * dx) - (dy * dy);
                    if (left < 0 || (over > 0 && over * over > left))
                    {
                        continue;
                    }

                    return t.Triangle;
                }

                if (++_step >= _count)
                {
                    return -1;
                }

                // a do meio primeiro, depois as outras na ordem
                int k = _step == 0 ? _middle : _step <= _middle ? _step - 1 : _step;
                int columns = _c1 - _c0 + 1;
                (_col, _row, _at) = (_c0 + (k % columns), _r0 + (k / columns), 0);
                _cell = _grid.Cell((_row * _grid._cols) + _col);
            }
        }
    }
}
