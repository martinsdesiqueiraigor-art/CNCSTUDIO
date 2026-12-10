using CncStudio.Core.Geometry;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Simulation;

/// <summary>
/// Barra do torno discretizada em fatias ao longo de Z. Cada fatia guarda o raio externo e o
/// raio do furo (0 = maciça): é o perfil de revolução da peça. Fatia com externo ≤ furo = vazia.
/// TORNO-BEDAME-FACE-01: a fatia pode ter um vão anelar (canal de face) entre <see cref="GapInner"/> e <see cref="GapOuter"/>,
/// dentro do material; sem vão, os dois valem 0. Um vão por fatia: um segundo canal no mesmo Z junta os dois (limitação).
/// </summary>
public sealed class TurningStock
{
    private readonly float[] _outer;
    private readonly float[] _inner;
    private readonly ushort[] _outerTool;
    private readonly ushort[] _innerTool;
    private readonly float[] _gapIn;
    private readonly float[] _gapOut;
    private readonly ushort[] _gapTool;
    private readonly float _initialOuter;
    private readonly float _initialInner;

    public TurningStock(double minZ, double maxZ, double radius, double boreRadius = 0, int maxSlices = 1500)
    {
        MinZ = Math.Min(minZ, maxZ);
        double length = Math.Max(Math.Abs(maxZ - minZ), 0.1);
        SliceLength = length / Math.Clamp((int)Math.Ceiling(length / 0.05), 1, maxSlices);
        Slices = (int)Math.Round(length / SliceLength);
        _initialOuter = (float)Math.Abs(radius);
        _initialInner = (float)Math.Max(0, boreRadius);
        _outer = new float[Slices];
        _inner = new float[Slices];
        _outerTool = new ushort[Slices];
        _innerTool = new ushort[Slices];
        _gapIn = new float[Slices];
        _gapOut = new float[Slices];
        _gapTool = new ushort[Slices];
        Reset();
    }

    public double MinZ { get; }
    public double MaxZ => MinZ + Slices * SliceLength;
    public double SliceLength { get; }
    public int Slices { get; }
    public double Radius => _initialOuter;

    /// <summary>Muda a cada remoção de material.</summary>
    public int Version { get; private set; }

    public ReadOnlySpan<float> Outer => _outer;
    public ReadOnlySpan<float> Inner => _inner;

    /// <summary>Raio externo original (para saber o que foi usinado).</summary>
    public float InitialOuter => _initialOuter;

    public float InitialInner => _initialInner;

    /// <summary>Número T de quem cortou por último o externo da fatia (0 = ninguém ou sem número). SIM-COR-01.</summary>
    public ReadOnlySpan<ushort> OuterTool => _outerTool;

    /// <summary>Número T de quem cortou por último o furo da fatia (0 = ninguém ou sem número). SIM-COR-01.</summary>
    public ReadOnlySpan<ushort> InnerTool => _innerTool;

    /// <summary>TORNO-BEDAME-FACE-01: raio de dentro do vão anelar da fatia (0 com <see cref="GapOuter"/> 0 = sem vão).</summary>
    public ReadOnlySpan<float> GapInner => _gapIn;

    /// <summary>TORNO-BEDAME-FACE-01: raio de fora do vão anelar da fatia (maior que <see cref="GapInner"/> quando há vão).</summary>
    public ReadOnlySpan<float> GapOuter => _gapOut;

    /// <summary>Número T de quem abriu o vão da fatia (0 = ninguém ou sem número).</summary>
    public ReadOnlySpan<ushort> GapTool => _gapTool;

    /// <summary>A fatia tem vão anelar.</summary>
    public bool HasGap(int slice) => _gapOut[slice] > _gapIn[slice];

    public double SliceCenter(int slice) => MinZ + (slice + 0.5) * SliceLength;

    /// <summary>Perfil guardado (raios e quem cortou), para voltar a ele sem refazer o corte.</summary>
    public sealed record Snapshot(float[] Outer, float[] Inner, ushort[] OuterTool, ushort[] InnerTool)
    {
        /// <summary>TORNO-BEDAME-FACE-01: vãos anelares (null = nenhum na cópia).</summary>
        public (float[] In, float[] Out, ushort[] Tool)? Gaps { get; init; }
    }

    /// <summary>Cópia do perfil atual, para voltar a ele sem refazer o corte.</summary>
    public Snapshot TakeSnapshot() =>
        new((float[])_outer.Clone(), (float[])_inner.Clone(), (ushort[])_outerTool.Clone(), (ushort[])_innerTool.Clone())
        {
            Gaps = Array.Exists(_gapOut, g => g > 0) ? ((float[])_gapIn.Clone(), (float[])_gapOut.Clone(), (ushort[])_gapTool.Clone()) : null,
        };

    public void Restore(Snapshot snapshot)
    {
        Array.Copy(snapshot.Outer, _outer, _outer.Length);
        Array.Copy(snapshot.Inner, _inner, _inner.Length);
        Array.Copy(snapshot.OuterTool, _outerTool, _outerTool.Length);
        Array.Copy(snapshot.InnerTool, _innerTool, _innerTool.Length);
        if (snapshot.Gaps is { } gaps)
        {
            Array.Copy(gaps.In, _gapIn, _gapIn.Length);
            Array.Copy(gaps.Out, _gapOut, _gapOut.Length);
            Array.Copy(gaps.Tool, _gapTool, _gapTool.Length);
        }
        else
        {
            ClearGaps();
        }

        Version++;
    }

    public void Reset()
    {
        Array.Fill(_outer, _initialOuter);
        Array.Fill(_inner, _initialInner);
        Array.Clear(_outerTool);
        Array.Clear(_innerTool);
        ClearGaps();
        Version++;
    }

    private void ClearGaps()
    {
        Array.Clear(_gapIn);
        Array.Clear(_gapOut);
        Array.Clear(_gapTool);
    }

    /// <summary>
    /// Bruto automático para a trajetória: raio = maior raio de corte (o último passe do
    /// desbaste costuma sair no diâmetro do bruto); face em Z0 (até 0,5 mm acima, se o programa
    /// faceia de cima com pouco sobremetal); comprimento até um pouco além do corte mais fundo em Z.
    /// </summary>
    public static TurningStock CreateForToolPath(ToolPath path, double margin = 2)
    {
        Bounds3 area = path.CuttingBounds.IsEmpty ? path.Bounds : path.CuttingBounds;
        if (area.IsEmpty)
        {
            area = Bounds3.Empty.Include(Point3.Origin).Include(new Point3(10, 0, -10));
        }

        double radius = Math.Max(Math.Abs(area.Max.X), Math.Abs(area.Min.X));
        double face = area.Max.Z >= 0 ? 0 : area.Max.Z;
        return new TurningStock(Math.Min(area.Min.Z, face - 1) - margin, face, Math.Max(radius, 0.5));
    }

    /// <summary>Bruto informado pelo usuário (barra).</summary>
    public static TurningStock CreateForStock(Stock stock) => new(stock.MinZ, stock.MaxZ, stock.MaxX, stock.BoreDiameter / 2) { Section = stock.Section };

    /// <summary>Seção da barra quadrada, retangular ou sextavada (null = redonda). Só muda o desenho (WEB-01 S6).</summary>
    public LatheBarSection? Section { get; init; }

    /// <summary>
    /// Remove material com a ponta da ferramenta em (z, r), largura "halfWidth" em Z (raio da ponta).
    /// Ferramenta mais perto do externo = torneamento externo (baixa o raio externo); mais perto do
    /// furo = interno (aumenta o furo). No eixo (r ≈ 0) é furação: abre o furo com "drillRadius".
    /// Retorna true se removeu algo. "tool" é o número T de quem corta (para colorir por ferramenta).
    /// </summary>
    public bool Cut(double z, double r, double halfWidth, double drillRadius, int tool = 0)
    {
        ushort cutter = (ushort)Math.Clamp(tool, 0, ushort.MaxValue);
        r = Math.Abs(r);
        bool drilling = r < 1e-6;
        double width = drilling ? 0 : halfWidth;
        int first = Math.Max(0, (int)Math.Floor((z - width - MinZ) / SliceLength));
        int last = Math.Min(Slices - 1, (int)Math.Floor((z + width - MinZ) / SliceLength));
        bool changed = false;

        for (int i = first; i <= last; i++)
        {
            float outer = _outer[i], inner = _inner[i];
            if (outer <= inner)
            {
                continue; // fatia já vazia
            }

            if (drilling)
            {
                float bore = (float)Math.Min(drillRadius, outer);
                if (bore > inner + 1e-4f)
                {
                    _inner[i] = bore;
                    _innerTool[i] = cutter;
                    Normalize(i);
                    changed = true;
                }

                continue;
            }

            const float tolerance = 1e-4f; // ignora diferenças de arredondamento
            if (r >= outer - tolerance || r <= inner + tolerance)
            {
                continue; // fora do material
            }

            if (HasGap(i))
            {
                // TORNO-BEDAME-FACE-01: com canal de face, a ponta no vão não corta; no material, corta pela borda mais perto
                // (o externo ou o vão, na parte de fora; o furo ou o vão, na parte de dentro)
                float gi = _gapIn[i], go = _gapOut[i];
                if (r > gi - tolerance && r < go + tolerance)
                {
                    continue;
                }

                if (r >= go)
                {
                    if (outer - r <= r - go) { _outer[i] = (float)r; _outerTool[i] = cutter; }
                    else { _gapOut[i] = (float)r; _gapTool[i] = cutter; }
                }
                else if (r - inner <= gi - r)
                {
                    _inner[i] = (float)r;
                    _innerTool[i] = cutter;
                }
                else
                {
                    _gapIn[i] = (float)r;
                    _gapTool[i] = cutter;
                }

                Normalize(i);
                changed = true;
                continue;
            }

            if (outer - r <= r - inner)
            {
                _outer[i] = (float)r;   // externo
                _outerTool[i] = cutter;
            }
            else
            {
                _inner[i] = (float)r;   // interno (mandrilar)
                _innerTool[i] = cutter;
            }

            changed = true;
        }

        if (changed)
        {
            Version++;
        }

        return changed;
    }

    /// <summary>
    /// TORNO-BEDAME-FACE-01: corte do bedame de face com a aresta de maior raio em (z, rOuter): tira o anel de rOuter − width a rOuter,
    /// na faixa de ±halfWidth em Z. Anel que encosta no externo baixa o externo; que encosta no furo abre o furo; no meio do material,
    /// abre (ou aumenta) o vão anelar da fatia. Retorna true se havia material no anel (é o que conta como colisão de rápido).
    /// </summary>
    public bool CutRing(double z, double rOuter, double width, double halfWidth, int tool = 0)
    {
        ushort cutter = (ushort)Math.Clamp(tool, 0, ushort.MaxValue);
        float b = (float)Math.Abs(rOuter), a = (float)Math.Max(0, Math.Abs(rOuter) - Math.Abs(width));
        int first = Math.Max(0, (int)Math.Floor((z - halfWidth - MinZ) / SliceLength));
        int last = Math.Min(Slices - 1, (int)Math.Floor((z + halfWidth - MinZ) / SliceLength));
        const float tolerance = 1e-4f;
        bool changed = false;
        for (int i = first; i <= last; i++)
        {
            float outer = _outer[i], inner = _inner[i];
            if (outer <= inner || MaterialIn(i, a, b) <= tolerance)
            {
                continue; // fatia vazia ou anel já aberto
            }

            if (b >= outer - tolerance)
            {
                _outer[i] = Math.Min(outer, a);
                _outerTool[i] = cutter;
            }
            else if (a <= inner + tolerance)
            {
                _inner[i] = b;
                _innerTool[i] = cutter;
            }
            else if (HasGap(i))
            {
                _gapIn[i] = Math.Min(_gapIn[i], a);
                _gapOut[i] = Math.Max(_gapOut[i], b);
                _gapTool[i] = cutter;
            }
            else
            {
                _gapIn[i] = a;
                _gapOut[i] = b;
                _gapTool[i] = cutter;
            }

            Normalize(i);
            changed = true;
        }

        if (changed)
        {
            Version++;
        }

        return changed;
    }

    /// <summary>Quanto de material (no raio) a fatia tem entre a e b, descontado o vão.</summary>
    private float MaterialIn(int i, float a, float b)
    {
        static float Overlap(float a0, float a1, float b0, float b1) => Math.Max(0, Math.Min(a1, b1) - Math.Max(a0, b0));
        float total = Overlap(a, b, _inner[i], _outer[i]);
        return HasGap(i) ? total - Overlap(a, b, Math.Max(_gapIn[i], _inner[i]), Math.Min(_gapOut[i], _outer[i])) : total;
    }

    /// <summary>Vão que encostou no externo ou no furo vira parte dele; fatia vazia ou vão sem largura fica sem vão.</summary>
    private void Normalize(int i)
    {
        if (!HasGap(i))
        {
            _gapIn[i] = _gapOut[i] = 0;
            return;
        }

        const float tolerance = 1e-4f;
        if (_outer[i] <= _inner[i])
        {
            _gapIn[i] = _gapOut[i] = 0;
        }
        else if (_gapOut[i] >= _outer[i] - tolerance)
        {
            _outer[i] = Math.Min(_outer[i], _gapIn[i]);
            _outerTool[i] = _gapTool[i];
            _gapIn[i] = _gapOut[i] = 0;
        }
        else if (_gapIn[i] <= _inner[i] + tolerance)
        {
            _inner[i] = Math.Max(_inner[i], _gapOut[i]);
            _innerTool[i] = _gapTool[i];
            _gapIn[i] = _gapOut[i] = 0;
        }

        if (!HasGap(i))
        {
            _gapTool[i] = 0;
        }
    }
}
