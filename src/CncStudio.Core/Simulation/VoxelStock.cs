using CncStudio.Core.Geometry;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Bruto em cubinhos (voxels) para a fresa com eixo rotativo: a grade de alturas só enxerga de cima
/// (3 eixos), então com a peça girada o corte é feito aqui, em qualquer direção. O bruto fica parado
/// (coordenadas da peça, com A/B desfeitos) e a ferramenta entra de lado ou inclinada.
/// Um bit por voxel; blocos de <see cref="TileSize"/>³ guardam uma versão para a malha refazer só o que mudou.
/// </summary>
public sealed class VoxelStock
{
    /// <summary>Voxels no lado de cada bloco da malha.</summary>
    public const int TileSize = 16;

    private ulong[] _bits;

    // SIM-COR-01: número T de quem tirou cada voxel (1 byte; criado no primeiro corte com número T).
    // Não entra no Snapshot: um voxel só sai uma vez, e o que volta a ser material ao voltar a simulação
    // não tem a cor lida (só o voxel vazio pinta a face); se for cortado de novo, o número é regravado.
    private byte[]? _cutBy;
    private readonly int[] _tileVersion;
    private readonly Func<double, double, double, bool>? _shape;
    private int _version;

    // topo pedido do bruto (a grade arredonda Nz para cima e pode passar dele)
    private readonly double _maxZ;
    private readonly double _maxX, _maxY;

    public VoxelStock(Bounds3 bounds, double voxelSize, Func<double, double, double, bool>? shape = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(voxelSize, 0);
        VoxelSize = voxelSize;
        OriginX = bounds.Min.X;
        OriginY = bounds.Min.Y;
        OriginZ = bounds.Min.Z;
        _maxZ = bounds.Max.Z;
        (_maxX, _maxY) = (bounds.Max.X, bounds.Max.Y);
        Nx = Math.Max(1, (int)Math.Ceiling((bounds.Max.X - bounds.Min.X) / voxelSize - 1e-9));
        Ny = Math.Max(1, (int)Math.Ceiling((bounds.Max.Y - bounds.Min.Y) / voxelSize - 1e-9));
        Nz = Math.Max(1, (int)Math.Ceiling((bounds.Max.Z - bounds.Min.Z) / voxelSize - 1e-9));
        _shape = shape;
        TilesX = (Nx + TileSize - 1) / TileSize;
        TilesY = (Ny + TileSize - 1) / TileSize;
        TilesZ = (Nz + TileSize - 1) / TileSize;
        _tileVersion = new int[TilesX * TilesY * TilesZ];
        long words = (((long)Nx * Ny * Nz) + 63) / 64;
        if (words > int.MaxValue / 2)
        {
            throw new ArgumentException("Grade grande demais.");
        }

        _bits = new ulong[words];
        Reset();
    }

    /// <summary>Lado do voxel que mantém no máximo "maxPerSide" voxels no lado maior e "maxTotal" no total.</summary>
    public static double ChooseVoxelSize(Bounds3 bounds, int maxPerSide = 256, long maxTotal = 12_000_000)
    {
        double sx = bounds.Max.X - bounds.Min.X, sy = bounds.Max.Y - bounds.Min.Y, sz = bounds.Max.Z - bounds.Min.Z;
        double size = Math.Max(Math.Max(sx, sy), sz) / maxPerSide;
        size = Math.Max(size, 0.05);
        while (((long)Math.Ceiling(sx / size) * (long)Math.Ceiling(sy / size) * (long)Math.Ceiling(sz / size)) > maxTotal)
        {
            size *= 1.1;
        }

        return size;
    }

    public double VoxelSize { get; }
    public double OriginX { get; }
    public double OriginY { get; }
    public double OriginZ { get; }
    public int Nx { get; }
    public int Ny { get; }
    public int Nz { get; }
    public int TilesX { get; }
    public int TilesY { get; }
    public int TilesZ { get; }
    public int TileCount => _tileVersion.Length;

    /// <summary>Muda a cada remoção de material.</summary>
    public int Version => _version;

    public Bounds3 Bounds => Bounds3.Empty
        .Include(new Point3(OriginX, OriginY, OriginZ))
        .Include(new Point3(OriginX + (Nx * VoxelSize), OriginY + (Ny * VoxelSize), OriginZ + (Nz * VoxelSize)));

    public int TileVersion(int tileIndex) => _tileVersion[tileIndex];

    private long Index(int x, int y, int z) => (((long)z * Ny) + y) * Nx + x;

    /// <summary>
    /// CAM-VOXEL-01: vista de cima do material agora, como grade de alturas (mesma origem e mesma célula do voxel): em cada coluna,
    /// o topo do voxel com material mais alto; coluna sem material fica vazia (no fundo). É o que uma ferramenta que vem de cima
    /// encontra (furo lateral embaixo da superfície não muda a coluna). Serve ao resto, ao "começar no material" e à peça × bruto.
    /// </summary>
    public HeightMap TopMap()
    {
        // o topo da vista é o do bruto pedido, não o da última camada (Nz arredondado para cima): sem isso o material parecia mais
        // alto que o bruto e o "começar no material" recusava a operação
        double top = Top;
        var map = new HeightMap(OriginX, OriginY, Nx, Ny, VoxelSize, top, OriginZ);
        var heights = new float[Nx * Ny];
        bool[]? empty = null;
        for (int y = 0; y < Ny; y++)
        {
            for (int x = 0; x < Nx; x++)
            {
                if (TopOf(x, y) is { } height)
                {
                    heights[(y * Nx) + x] = (float)height;
                }
                else
                {
                    empty ??= new bool[Nx * Ny];
                    empty[(y * Nx) + x] = true;
                    heights[(y * Nx) + x] = (float)OriginZ;
                }
            }
        }

        map.Load(heights, empty);
        return map;
    }

    private double Top => Math.Min(OriginZ + (Nz * VoxelSize), _maxZ);

    /// <summary>Altura (Z) do material mais alto da coluna agora; null = coluna sem material.</summary>
    public double? TopOf(int x, int y)
    {
        for (int z = Nz - 1; z >= 0; z--)
        {
            if (IsSolid(x, y, z))
            {
                return Math.Min(OriginZ + ((z + 1) * VoxelSize), Top);
            }
        }

        return null;
    }

    /// <summary>Tem material agora? Fora da grade, não.</summary>
    public bool IsSolid(int x, int y, int z) => IsSolidIn(_bits, x, y, z);

    /// <summary>O mesmo que <see cref="IsSolid"/>, num estado guardado com <see cref="TakeSnapshot"/>.</summary>
    internal bool IsSolidIn(ulong[] bits, int x, int y, int z)
    {
        if ((uint)x >= (uint)Nx || (uint)y >= (uint)Ny || (uint)z >= (uint)Nz)
        {
            return false;
        }

        long i = Index(x, y, z);
        return (bits[i >> 6] & (1UL << (int)(i & 63))) != 0;
    }

    /// <summary>
    /// Cinco voxels seguidos em X (de x−2 a x+2) como bits (bit 0 = x−2). Fora da grade vale o voxel da borda
    /// (assim as faces planas do bruto ficam planas na luz).
    /// Serve ao alisamento da malha: ler uma fileira de uma vez é bem mais rápido que voxel a voxel.
    /// </summary>
    public int RowMask5(int x, int y, int z)
    {
        y = Math.Clamp(y, 0, Ny - 1);
        z = Math.Clamp(z, 0, Nz - 1);
        int x0 = x - 2;
        if (x0 >= 0 && x0 + 4 < Nx)
        {
            long i = Index(x0, y, z);
            int off = (int)(i & 63);
            ulong w = _bits[i >> 6] >> off;
            if (off > 59)
            {
                w |= _bits[(i >> 6) + 1] << (64 - off);
            }

            return (int)(w & 31);
        }

        int mask = 0;
        for (int k = 0; k < 5; k++)
        {
            if (IsSolid(Math.Clamp(x0 + k, 0, Nx - 1), y, z))
            {
                mask |= 1 << k;
            }
        }

        return mask;
    }

    /// <summary>Tinha material no bruto inteiro (antes de qualquer corte)? Distingue parede cortada de face do bruto.</summary>
    public bool WasOriginallySolid(int x, int y, int z)
    {
        if ((uint)x >= (uint)Nx || (uint)y >= (uint)Ny || (uint)z >= (uint)Nz)
        {
            return false;
        }

        return _shape is null || _shape(OriginX + ((x + 0.5) * VoxelSize), OriginY + ((y + 0.5) * VoxelSize), OriginZ + ((z + 0.5) * VoxelSize));
    }

    /// <summary>Quantos voxels têm material agora.</summary>
    public long SolidCount
    {
        get
        {
            long n = 0;
            foreach (ulong w in _bits)
            {
                n += System.Numerics.BitOperations.PopCount(w);
            }

            return n;
        }
    }

    /// <summary>Volume do material que sobrou (mm³).</summary>
    public double Volume => SolidCount * VoxelSize * VoxelSize * VoxelSize;

    /// <summary>Volta ao bruto inteiro.</summary>
    public void Reset()
    {
        Array.Clear(_bits);
        if (_cutBy is not null)
        {
            Array.Clear(_cutBy);
        }

        for (int z = 0; z < Nz; z++)
        {
            for (int y = 0; y < Ny; y++)
            {
                for (int x = 0; x < Nx; x++)
                {
                    if (WasOriginallySolid(x, y, z))
                    {
                        long i = Index(x, y, z);
                        _bits[i >> 6] |= 1UL << (int)(i & 63);
                    }
                }
            }
        }

        MarkAllDirty();
    }

    /// <summary>CAM-FIXACOES-02: tira os voxels cujo centro não tem material (sobra que vem de outra fixação); eles contam como cortados.</summary>
    internal void Keep(Func<double, double, double, bool> hasMaterial)
    {
        for (int z = 0; z < Nz; z++)
        {
            for (int y = 0; y < Ny; y++)
            {
                for (int x = 0; x < Nx; x++)
                {
                    if (!hasMaterial(OriginX + ((x + 0.5) * VoxelSize), OriginY + ((y + 0.5) * VoxelSize), OriginZ + ((z + 0.5) * VoxelSize)))
                    {
                        long i = Index(x, y, z);
                        _bits[i >> 6] &= ~(1UL << (int)(i & 63));
                    }
                }
            }
        }

        MarkAllDirty();
    }

    /// <summary>
    /// CAM-FIXACOES-02: volume (mm³) do material acima de uma altura por coluna, contando só a parte do voxel dentro do bruto
    /// pedido e acima da altura: meia camada conta meia.
    /// </summary>
    private double ColumnVolume(int x, int y, double above)
    {
        double sum = 0;
        for (int z = Nz - 1; z >= 0; z--)
        {
            double low = Math.Max(OriginZ + (z * VoxelSize), above), high = Math.Min(OriginZ + ((z + 1) * VoxelSize), _maxZ);
            if (OriginZ + ((z + 1) * VoxelSize) <= above)
            {
                break;
            }

            if (high > low && IsSolid(x, y, z))
            {
                sum += high - low;
            }
        }

        return sum * Math.Min(VoxelSize, _maxX - OriginX - (x * VoxelSize)) * Math.Min(VoxelSize, _maxY - OriginY - (y * VoxelSize));
    }

    /// <summary>CAM-FIXACOES-02: volume do material sem a sobra de grade que passa do bruto pedido.</summary>
    internal double ExactVolume()
    {
        double sum = 0;
        for (int y = 0; y < Ny; y++)
        {
            for (int x = 0; x < Nx; x++)
            {
                sum += ColumnVolume(x, y, double.NegativeInfinity);
            }
        }

        return sum;
    }

    /// <summary>
    /// CAM-FIXACOES-02: tira o que ficou acima da grade nas colunas que ela cortou desde <paramref name="before"/>; devolve o volume tirado (mm³).
    /// </summary>
    internal double CutAbove(HeightMap map, HeightMap.Snapshot before)
    {
        double removed = 0;
        for (int y = 0; y < Ny; y++)
        {
            int row = Math.Clamp((int)Math.Floor((OriginY + ((y + 0.5) * VoxelSize) - map.OriginY) / map.CellSize), 0, map.Rows - 1);
            for (int x = 0; x < Nx; x++)
            {
                int column = Math.Clamp((int)Math.Floor((OriginX + ((x + 0.5) * VoxelSize) - map.OriginX) / map.CellSize), 0, map.Columns - 1);
                float height = map[column, row];
                if (height >= before.Heights[(row * map.Columns) + column])
                {
                    continue;
                }

                removed += ColumnVolume(x, y, height);
                for (int z = Nz - 1; z >= 0 && OriginZ + ((z + 0.5) * VoxelSize) > height; z--)
                {
                    long i = Index(x, y, z);
                    _bits[i >> 6] &= ~(1UL << (int)(i & 63));
                }
            }
        }

        MarkAllDirty();
        return removed;
    }

    private void MarkAllDirty()
    {
        _version++;
        for (int i = 0; i < _tileVersion.Length; i++)
        {
            _tileVersion[i] = _version;
        }
    }

    /// <summary>Cópia do material para voltar depois.</summary>
    public ulong[] TakeSnapshot() => (ulong[])_bits.Clone();

    /// <summary>SIM-FLUIDO-01: tamanho de uma cópia do material (para decidir quantos pontos de retorno cabem).</summary>
    public long SnapshotBytes => _bits.LongLength * sizeof(ulong);

    /// <summary>
    /// Volta o material à cópia. SIM-LEVE-01: marca só os blocos com voxel diferente (e os vizinhos, cuja face de borda
    /// depende do voxel do lado); antes marcava todos e cada volta de passo refazia a malha inteira.
    /// </summary>
    public void Restore(ulong[] snapshot)
    {
        bool any = false;
        for (int w = 0; w < _bits.Length; w++)
        {
            ulong diff = _bits[w] ^ snapshot[w];
            if (diff == 0)
            {
                continue;
            }

            if (!any)
            {
                _version++;
                any = true;
            }

            _bits[w] = snapshot[w];
            while (diff != 0)
            {
                int bit = System.Numerics.BitOperations.TrailingZeroCount(diff);
                diff &= diff - 1;
                long i = ((long)w << 6) + bit;
                int x = (int)(i % Nx);
                long rest = i / Nx;
                MarkAround(x, (int)(rest % Ny), (int)(rest / Ny));
            }
        }
    }

    /// <summary>Marca o bloco do voxel e os vizinhos que tocam nele (versão atual).</summary>
    private void MarkAround(int x, int y, int z)
    {
        int tx0 = Math.Max(0, (x - 1) / TileSize), tx1 = Math.Min(TilesX - 1, (x + 1) / TileSize);
        int ty0 = Math.Max(0, (y - 1) / TileSize), ty1 = Math.Min(TilesY - 1, (y + 1) / TileSize);
        int tz0 = Math.Max(0, (z - 1) / TileSize), tz1 = Math.Min(TilesZ - 1, (z + 1) / TileSize);
        for (int tz = tz0; tz <= tz1; tz++)
        {
            for (int ty = ty0; ty <= ty1; ty++)
            {
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    _tileVersion[(((tz * TilesY) + ty) * TilesX) + tx] = _version;
                }
            }
        }
    }

    /// <summary>
    /// VOXEL-LEVE-01: remove de uma vez o volume varrido pela ferramenta indo de "from" a "to" com o eixo fixo em "dir"
    /// (a mesa não gira no trecho). Cada voxel da caixa é testado uma vez: existe um ponto do trecho em que ele fica dentro
    /// da ferramenta? (antes: um carimbo da ferramenta inteira a cada meio voxel). A conta é exata com o fundo plano em qualquer
    /// direção e, com ponta redonda, toroidal ou cônica, quando o trecho é perpendicular ao eixo (lado) ou ao longo dele
    /// (mergulho). Nos outros casos retorna false sem mexer em nada, e quem chamou carimba como antes.
    /// Varrer [a, m] e depois [m, b] dá exatamente o mesmo material que varrer [a, b].
    /// </summary>
    public bool TrySweep(Point3 from, Point3 to, Point3 dir, ToolProfile profile, double length, int tool, out bool removed)
    {
        removed = false;
        double dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Z - from.Z;
        double du = (dx * dir.X) + (dy * dir.Y) + (dz * dir.Z);
        double dpx = dx - (du * dir.X), dpy = dy - (du * dir.Y), dpz = dz - (du * dir.Z);
        double dd = (dx * dx) + (dy * dy) + (dz * dz);
        double a = (dpx * dpx) + (dpy * dpy) + (dpz * dpz);
        bool flat = profile.IsFlat;
        bool side = du * du <= 1e-12 * Math.Max(dd, 1e-12);    // perpendicular ao eixo: a altura no eixo não muda
        bool plunge = a <= 1e-12 * Math.Max(dd, 1e-12);        // ao longo do eixo: a distância ao eixo não muda
        if (!flat && !side && !plunge)
        {
            return false;
        }

        byte cutter = (byte)Math.Clamp(tool, 0, byte.MaxValue);
        if (cutter > 0 && _cutBy is null)
        {
            _cutBy = new byte[(long)Nx * Ny * Nz];
        }

        double r = profile.Radius, r2 = r * r;
        double ex = r * Math.Sqrt(Math.Max(0, 1 - (dir.X * dir.X)));
        double ey = r * Math.Sqrt(Math.Max(0, 1 - (dir.Y * dir.Y)));
        double ez = r * Math.Sqrt(Math.Max(0, 1 - (dir.Z * dir.Z)));
        // Caixa das duas ferramentas (ponta e cabo em "from" e em "to"): envolve o varrido inteiro
        double minPx = Math.Min(Math.Min(from.X, from.X + (dir.X * length)), Math.Min(to.X, to.X + (dir.X * length))) - ex;
        double maxPx = Math.Max(Math.Max(from.X, from.X + (dir.X * length)), Math.Max(to.X, to.X + (dir.X * length))) + ex;
        double minPy = Math.Min(Math.Min(from.Y, from.Y + (dir.Y * length)), Math.Min(to.Y, to.Y + (dir.Y * length))) - ey;
        double maxPy = Math.Max(Math.Max(from.Y, from.Y + (dir.Y * length)), Math.Max(to.Y, to.Y + (dir.Y * length))) + ey;
        double minPz = Math.Min(Math.Min(from.Z, from.Z + (dir.Z * length)), Math.Min(to.Z, to.Z + (dir.Z * length))) - ez;
        double maxPz = Math.Max(Math.Max(from.Z, from.Z + (dir.Z * length)), Math.Max(to.Z, to.Z + (dir.Z * length))) + ez;
        int x0 = Math.Max(0, (int)Math.Floor((minPx - OriginX) / VoxelSize)), x1 = Math.Min(Nx - 1, (int)Math.Floor((maxPx - OriginX) / VoxelSize));
        int y0 = Math.Max(0, (int)Math.Floor((minPy - OriginY) / VoxelSize)), y1 = Math.Min(Ny - 1, (int)Math.Floor((maxPy - OriginY) / VoxelSize));
        int z0 = Math.Max(0, (int)Math.Floor((minPz - OriginZ) / VoxelSize)), z1 = Math.Min(Nz - 1, (int)Math.Floor((maxPz - OriginZ) / VoxelSize));
        if (x0 > x1 || y0 > y1 || z0 > z1)
        {
            return true;
        }

        int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = -1, maxY = -1, maxZ = -1;
        for (int z = z0; z <= z1; z++)
        {
            double qz = OriginZ + ((z + 0.5) * VoxelSize) - from.Z;
            for (int y = y0; y <= y1; y++)
            {
                double qy = OriginY + ((y + 0.5) * VoxelSize) - from.Y;
                long row = Index(0, y, z);
                for (int x = x0; x <= x1; x++)
                {
                    long i = row + x;
                    ulong word = _bits[i >> 6];
                    if (word == 0)
                    {
                        x += 63 - (int)(i & 63);
                        continue;
                    }

                    ulong mask = 1UL << (int)(i & 63);
                    if ((word & mask) == 0)
                    {
                        continue;
                    }

                    double qx = OriginX + ((x + 0.5) * VoxelSize) - from.X;
                    if (!SweptContains(qx, qy, qz, dir, du, dpx, dpy, dpz, a, side, plunge, flat, profile, length, r2))
                    {
                        continue;
                    }

                    _bits[i >> 6] &= ~mask;
                    if (_cutBy is not null)
                    {
                        _cutBy[i] = cutter;
                    }

                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
            }
        }

        if (maxX < 0)
        {
            return true;
        }

        _version++;
        int tx0 = Math.Max(0, (minX - 1) / TileSize), tx1 = Math.Min(TilesX - 1, (maxX + 1) / TileSize);
        int ty0 = Math.Max(0, (minY - 1) / TileSize), ty1 = Math.Min(TilesY - 1, (maxY + 1) / TileSize);
        int tz0 = Math.Max(0, (minZ - 1) / TileSize), tz1 = Math.Min(TilesZ - 1, (maxZ + 1) / TileSize);
        for (int tz = tz0; tz <= tz1; tz++)
        {
            for (int ty = ty0; ty <= ty1; ty++)
            {
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    _tileVersion[(((tz * TilesY) + ty) * TilesX) + tx] = _version;
                }
            }
        }

        removed = true;
        return true;
    }

    /// <summary>
    /// O ponto q (relativo à ponta no início) fica dentro da ferramenta para algum s em [0, 1] (ponta em s·D)? Altura no eixo
    /// t(s) = q·u − s·D·u; distância ao eixo²(s) = |q⊥ − s·D⊥|². Cada condição dá um intervalo de s; basta eles se cruzarem.
    /// </summary>
    private static bool SweptContains(double qx, double qy, double qz, Point3 u, double du, double dpx, double dpy, double dpz, double a,
        bool side, bool plunge, bool flat, ToolProfile profile, double length, double r2)
    {
        double qu = (qx * u.X) + (qy * u.Y) + (qz * u.Z);
        double qpx = qx - (qu * u.X), qpy = qy - (qu * u.Y), qpz = qz - (qu * u.Z);
        double qp2 = (qpx * qpx) + (qpy * qpy) + (qpz * qpz);
        double lo = 0, hi = 1;

        // Altura no eixo dentro de [0, comprimento]
        if (side)
        {
            if (qu < 0 || qu > length)
            {
                return false;
            }
        }
        else
        {
            double s1 = (qu - length) / du, s2 = qu / du;
            lo = Math.Max(lo, Math.Min(s1, s2));
            hi = Math.Min(hi, Math.Max(s1, s2));
            if (lo > hi)
            {
                return false;
            }
        }

        // Distância ao eixo até o raio
        if (plunge)
        {
            if (qp2 > r2)
            {
                return false;
            }
        }
        else
        {
            double b = (qpx * dpx) + (qpy * dpy) + (qpz * dpz); // |q⊥ − s D⊥|² = qp2 − 2 s b + s² a
            double disc = (b * b) - (a * (qp2 - r2));
            if (disc < 0)
            {
                return false;
            }

            double root = Math.Sqrt(disc);
            lo = Math.Max(lo, (b - root) / a);
            hi = Math.Min(hi, (b + root) / a);
            if (lo > hi)
            {
                return false;
            }
        }

        if (flat)
        {
            return true;
        }

        if (side)
        {
            // Altura fixa: basta o ponto de menor distância ao eixo dentro do intervalo
            double s = plunge ? lo : Math.Clamp(((qpx * dpx) + (qpy * dpy) + (qpz * dpz)) / a, lo, hi);
            double d2 = qp2 - (2 * s * ((qpx * dpx) + (qpy * dpy) + (qpz * dpz))) + (s * s * a);
            return qu >= profile.HeightAt(Math.Sqrt(Math.Max(0, d2)));
        }

        // Mergulho: distância fixa; a maior altura no intervalo precisa passar da superfície da ponta
        double top = Math.Max(qu - (lo * du), qu - (hi * du));
        return top >= profile.HeightAt(Math.Sqrt(qp2));
    }

    /// <summary>Número T de quem tirou o voxel (0 = ninguém, sem número ou fora da grade). Acima de 255 fica 255.</summary>
    public int CutBy(int x, int y, int z) =>
        _cutBy is null || x < 0 || y < 0 || z < 0 || x >= Nx || y >= Ny || z >= Nz ? 0 : _cutBy[Index(x, y, z)];

    /// <summary>
    /// Remove o material tocado pela ferramenta: eixo de "tip" na direção "dir" (unitária, apontando para
    /// o cabo), até "length" de comprimento, com o perfil da ponta. Retorna true se tirou algo.
    /// "tool" é o número T de quem corta (para colorir por ferramenta).
    /// </summary>
    public bool Carve(Point3 tip, Point3 dir, ToolProfile profile, double length, int tool = 0)
    {
        byte cutter = (byte)Math.Clamp(tool, 0, byte.MaxValue);
        if (cutter > 0 && _cutBy is null)
        {
            _cutBy = new byte[(long)Nx * Ny * Nz];
        }

        double r = profile.Radius;
        // Caixa do cilindro: a ponta e a outra extremidade, abertas pelo raio em cada eixo
        Point3 end = new(tip.X + (dir.X * length), tip.Y + (dir.Y * length), tip.Z + (dir.Z * length));
        double ex = r * Math.Sqrt(Math.Max(0, 1 - (dir.X * dir.X)));
        double ey = r * Math.Sqrt(Math.Max(0, 1 - (dir.Y * dir.Y)));
        double ez = r * Math.Sqrt(Math.Max(0, 1 - (dir.Z * dir.Z)));
        int x0 = Math.Max(0, (int)Math.Floor((Math.Min(tip.X, end.X) - ex - OriginX) / VoxelSize));
        int x1 = Math.Min(Nx - 1, (int)Math.Floor((Math.Max(tip.X, end.X) + ex - OriginX) / VoxelSize));
        int y0 = Math.Max(0, (int)Math.Floor((Math.Min(tip.Y, end.Y) - ey - OriginY) / VoxelSize));
        int y1 = Math.Min(Ny - 1, (int)Math.Floor((Math.Max(tip.Y, end.Y) + ey - OriginY) / VoxelSize));
        int z0 = Math.Max(0, (int)Math.Floor((Math.Min(tip.Z, end.Z) - ez - OriginZ) / VoxelSize));
        int z1 = Math.Min(Nz - 1, (int)Math.Floor((Math.Max(tip.Z, end.Z) + ez - OriginZ) / VoxelSize));
        if (x0 > x1 || y0 > y1 || z0 > z1)
        {
            return false;
        }

        double r2 = r * r;
        bool flat = profile.IsFlat;
        int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = -1, maxY = -1, maxZ = -1;
        for (int z = z0; z <= z1; z++)
        {
            double pz = OriginZ + ((z + 0.5) * VoxelSize) - tip.Z;
            for (int y = y0; y <= y1; y++)
            {
                double py = OriginY + ((y + 0.5) * VoxelSize) - tip.Y;
                long row = Index(0, y, z);
                for (int x = x0; x <= x1; x++)
                {
                    long i = row + x;
                    ulong word = _bits[i >> 6];
                    if (word == 0)
                    {
                        x += 63 - (int)(i & 63); // VOXEL-LEVE-01 S2: 64 voxels vazios de uma vez
                        continue;
                    }

                    ulong mask = 1UL << (int)(i & 63);
                    if ((word & mask) == 0)
                    {
                        continue;
                    }

                    double px = OriginX + ((x + 0.5) * VoxelSize) - tip.X;
                    double t = (px * dir.X) + (py * dir.Y) + (pz * dir.Z);
                    if (t < 0 || t > length)
                    {
                        continue;
                    }

                    double d2 = (px * px) + (py * py) + (pz * pz) - (t * t);
                    if (d2 > r2 || (!flat && t < profile.HeightAt(Math.Sqrt(d2))))
                    {
                        continue;
                    }

                    _bits[i >> 6] &= ~mask;
                    if (_cutBy is not null)
                    {
                        _cutBy[i] = cutter;
                    }
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
            }
        }

        if (maxX < 0)
        {
            return false;
        }

        _version++;
        // Blocos tocados e os vizinhos (a face na borda do bloco depende do voxel do lado)
        int tx0 = Math.Max(0, (minX - 1) / TileSize), tx1 = Math.Min(TilesX - 1, (maxX + 1) / TileSize);
        int ty0 = Math.Max(0, (minY - 1) / TileSize), ty1 = Math.Min(TilesY - 1, (maxY + 1) / TileSize);
        int tz0 = Math.Max(0, (minZ - 1) / TileSize), tz1 = Math.Min(TilesZ - 1, (maxZ + 1) / TileSize);
        for (int tz = tz0; tz <= tz1; tz++)
        {
            for (int ty = ty0; ty <= ty1; ty++)
            {
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    _tileVersion[(((tz * TilesY) + ty) * TilesX) + tx] = _version;
                }
            }
        }

        return true;
    }
}
