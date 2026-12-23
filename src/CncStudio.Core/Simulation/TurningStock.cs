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

    /// <summary>CAM-TORNO-PADRAO-01: outra barra igual (mesmas fatias) com o perfil dado, para desenhar um instante sem mexer nesta.</summary>
    internal TurningStock CopyWith(Snapshot snapshot)
    {
        var copy = new TurningStock(this);
        copy.Restore(snapshot);
        return copy;
    }

    private TurningStock(TurningStock from)
    {
        (MinZ, SliceLength, Slices, Section) = (from.MinZ, from.SliceLength, from.Slices, from.Section);
        (_initialOuter, _initialInner) = (from._initialOuter, from._initialInner);
        (_outer, _inner, _gapIn, _gapOut) = (new float[Slices], new float[Slices], new float[Slices], new float[Slices]);
        (_outerTool, _innerTool, _gapTool) = (new ushort[Slices], new ushort[Slices], new ushort[Slices]);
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
    /// CODE-ROSCA-02: passe de rosca com a ponta de (z0, r0) a (z1, r1). O dente de 60° fica nos Z = <paramref name="phaseZ"/> + k·passo
    /// que caem no trecho (a hélice vista de lado: um dente por volta); em cada fatia o raio cortado é o da ponta no dente mais perto mais
    /// distância·√3 (flanco de 30°), até <paramref name="tooth"/>. Externa baixa o externo; interna abre o furo. Devolve null quando o passo
    /// é menor que 4 fatias (barra longa demais para desenhar o dente): quem chama corta liso, como antes.
    /// </summary>
    public bool? CutThread(double z0, double r0, double z1, double r1, double phaseZ, double lead, double tooth, bool external, int tool = 0)
    {
        if (lead < SliceLength * 4 || tooth <= 0)
        {
            return null;
        }

        ushort cutter = (ushort)Math.Clamp(tool, 0, ushort.MaxValue);
        r0 = Math.Abs(r0);
        r1 = Math.Abs(r1);
        double zMin = Math.Min(z0, z1), zMax = Math.Max(z0, z1);
        long kFirst = (long)Math.Ceiling((zMin - phaseZ) / lead - 1e-9), kLast = (long)Math.Floor((zMax - phaseZ) / lead + 1e-9);
        if (kLast < kFirst)
        {
            return false; // nenhum dente neste pedaço
        }

        double reach = tooth / Math.Sqrt(3); // meia largura do dente na base
        int first = Math.Max(0, (int)Math.Floor((phaseZ + (kFirst * lead) - reach - MinZ) / SliceLength));
        int last = Math.Min(Slices - 1, (int)Math.Floor((phaseZ + (kLast * lead) + reach - MinZ) / SliceLength));
        const float tolerance = 1e-4f;
        bool changed = false;
        for (int i = first; i <= last; i++)
        {
            float outer = _outer[i], inner = _inner[i];
            if (outer <= inner)
            {
                continue;
            }

            double zc = SliceCenter(i);
            long k = Math.Clamp((long)Math.Round((zc - phaseZ) / lead), kFirst, kLast);
            double zg = phaseZ + (k * lead);
            double t = Math.Abs(z1 - z0) > 1e-9 ? (zg - z0) / (z1 - z0) : 0;
            double tip = r0 + ((r1 - r0) * t);
            double rise = Math.Min(Math.Abs(zc - zg) * Math.Sqrt(3), tooth);
            if (external)
            {
                float r = (float)(tip + rise);
                if (r < outer - tolerance && r > inner)
                {
                    _outer[i] = r;
                    _outerTool[i] = cutter;
                    Normalize(i);
                    changed = true;
                }
            }
            else
            {
                float r = (float)Math.Max(0, tip - rise);
                if (r > inner + tolerance && r < outer)
                {
                    _inner[i] = r;
                    _innerTool[i] = cutter;
                    Normalize(i);
                    changed = true;
                }
            }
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

    /// <summary>
    /// CODE-TORNO-01: corte pela pastilha. <paramref name="insert"/> é o polígono da pastilha no plano XZ com a ponta na origem
    /// (<see cref="Scene.LatheToolShape.Insert"/>), posto com a ponta em (z, r). Externa (polígono para +X): em cada fatia que ele cobre,
    /// o material acima do ponto mais baixo do polígono sai; interna (polígono para −X): o material abaixo do ponto mais alto.
    /// Devolve quanto saiu, no maior raio tirado de uma fatia (0 = nada), e chama <paramref name="removedAt"/> com cada fatia que perdeu
    /// mais que <paramref name="report"/> mm (para os avisos). <paramref name="external"/>: lado da pastilha dito por quem chama (a
    /// varredura de um rápido longo pode ter mais pontos do lado do eixo que a pastilha; CODE-BEDAME-RAIO-01); vazio = pela soma dos X.
    /// </summary>
    public double CutInsert(double z, double r, IReadOnlyList<(double X, double Z)> insert, int tool = 0, double report = double.PositiveInfinity,
        Action<int, double>? removedAt = null, bool? external = null)
    {
        if (insert.Count < 3)
        {
            return 0;
        }

        ushort cutter = (ushort)Math.Clamp(tool, 0, ushort.MaxValue);
        r = Math.Abs(r);
        double zMin = double.PositiveInfinity, zMax = double.NegativeInfinity, xSum = 0, xMin = double.PositiveInfinity, xMax = double.NegativeInfinity;
        foreach ((double x, double pz) in insert)
        {
            zMin = Math.Min(zMin, pz);
            zMax = Math.Max(zMax, pz);
            xMin = Math.Min(xMin, x);
            xMax = Math.Max(xMax, x);
            xSum += x;
        }

        bool outward = external ?? xSum >= 0;
        float reach = (float)(r + (outward ? xMin : xMax)); // ponto mais fundo da pastilha: fatia que não chega nele fica de fora
        int first = Math.Max(0, (int)Math.Ceiling((z + zMin - MinZ) / SliceLength - 0.5));
        int last = Math.Min(Slices - 1, (int)Math.Floor((z + zMax - MinZ) / SliceLength - 0.5));
        const float tolerance = 1e-4f;
        double most = 0;
        for (int i = first; i <= last; i++)
        {
            float outer = _outer[i], inner = _inner[i];
            if (outer <= inner || (outward ? outer <= reach + tolerance : inner >= reach - tolerance))
            {
                continue;
            }

            if (Envelope(insert, SliceCenter(i) - z, outward) is not { } e)
            {
                continue;
            }

            float edge = (float)(r + e);
            float before = outer - inner - (HasGap(i) ? _gapOut[i] - _gapIn[i] : 0);
            if (outward)
            {
                if (edge >= outer - tolerance)
                {
                    continue;
                }

                if (HasGap(i) && edge < _gapOut[i])
                {
                    // a pastilha passou do vão do canal de face: o vão vira o externo
                    _outer[i] = Math.Max(inner, Math.Min(edge, _gapIn[i]));
                }
                else
                {
                    _outer[i] = Math.Max(inner, edge);
                }

                _outerTool[i] = cutter;
            }
            else
            {
                if (edge <= inner + tolerance)
                {
                    continue;
                }

                if (HasGap(i) && edge > _gapIn[i])
                {
                    _inner[i] = Math.Min(outer, Math.Max(edge, _gapOut[i]));
                }
                else
                {
                    _inner[i] = Math.Min(outer, edge);
                }

                _innerTool[i] = cutter;
            }

            Normalize(i);
            float after = Math.Max(0, _outer[i] - _inner[i] - (HasGap(i) ? _gapOut[i] - _gapIn[i] : 0));
            double removed = before - after;
            most = Math.Max(most, removed);
            if (removed > report)
            {
                removedAt?.Invoke(i, removed);
            }
        }

        if (most > 0)
        {
            Version++;
        }

        return most;
    }

    /// <summary>
    /// SIM-TORNO-01: faceamento que chegou ao centro em <paramref name="z"/>: o material que sobrou na frente (+Z) ficou solto da peça e sai.
    /// Só quando a fatia da ponta ficou vazia (separou mesmo; facear o fundo de um furo não separa) e todo o material da frente está até
    /// <paramref name="reach"/> mm: no corte de separação, com peça além disso, nada muda. True se tirou algo.
    /// </summary>
    public bool DropFaced(double z, double reach, int tool = 0)
    {
        int first = Math.Max(0, (int)Math.Floor((z - MinZ) / SliceLength + 1e-6));
        int last = Slices - 1;
        while (last >= first && _outer[last] <= _inner[last])
        {
            last--;
        }

        if (last < first || SliceCenter(last) > z + reach || _outer[first] - _inner[first] > SliceLength)
        {
            return false;
        }

        ushort cutter = (ushort)Math.Clamp(tool, 0, ushort.MaxValue);
        for (int i = first; i <= last; i++)
        {
            if (_outer[i] > _inner[i])
            {
                _outer[i] = _inner[i];
                _outerTool[i] = cutter;
                Normalize(i);
            }
        }

        Version++;
        return true;
    }

    /// <summary>
    /// CODE-TORNO-01: o suporte encosta no material? <paramref name="part"/> é uma peça do corpo (<see cref="Scene.LatheToolShape.HolderPart"/>)
    /// com a ponta da ferramenta em (z, r). Em cada fatia que a peça cobre, a faixa de raios que ela ocupa (X do plano e Y fora dele) é
    /// comparada com o material da fatia; encosta quando sobrepõe mais que <paramref name="tolerance"/> mm. Não tira material.
    /// </summary>
    public bool Touches(double z, double r, Scene.LatheToolShape.HolderPart part, double tolerance = 0.05)
    {
        IReadOnlyList<(double X, double Z)> poly = part.Polygon;
        if (poly.Count < 3)
        {
            return false;
        }

        r = Math.Abs(r);
        double zMin = poly.Min(q => q.Z), zMax = poly.Max(q => q.Z);
        int first = Math.Max(0, (int)Math.Ceiling((z + zMin - MinZ) / SliceLength - 0.5));
        int last = Math.Min(Slices - 1, (int)Math.Floor((z + zMax - MinZ) / SliceLength - 0.5));
        double y0 = Math.Min(part.Y0, part.Y1), y1 = Math.Max(part.Y0, part.Y1);
        double dy = y0 <= 0 && y1 >= 0 ? 0 : Math.Min(Math.Abs(y0), Math.Abs(y1));
        double yFar = Math.Max(Math.Abs(y0), Math.Abs(y1));
        for (int i = first; i <= last; i++)
        {
            float outer = _outer[i], inner = _inner[i];
            if (outer <= inner + tolerance)
            {
                continue;
            }

            double dz = SliceCenter(i) - z;
            if (Envelope(poly, dz, true) is not { } lo || Envelope(poly, dz, false) is not { } hi)
            {
                continue;
            }

            lo += r;
            hi += r;
            double dx = lo <= 0 && hi >= 0 ? 0 : Math.Min(Math.Abs(lo), Math.Abs(hi));
            double near = Math.Sqrt((dx * dx) + (dy * dy));
            double far = part.Round ? Math.Max(Math.Abs(lo), Math.Abs(hi)) : Math.Sqrt((Math.Max(lo * lo, hi * hi)) + (yFar * yFar));
            if (Math.Min(far, outer) - Math.Max(near, inner) <= tolerance)
            {
                continue;
            }

            // no vão do canal de face não há material
            if (HasGap(i) && near >= _gapIn[i] - tolerance && far <= _gapOut[i] + tolerance)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>Ponto mais baixo (externa) ou mais alto (interna) do polígono na reta Z = dz; null se a reta não corta o polígono.</summary>
    private static double? Envelope(IReadOnlyList<(double X, double Z)> poly, double dz, bool lowest)
    {
        double? best = null;
        for (int k = 0; k < poly.Count; k++)
        {
            (double x0, double z0) = poly[k];
            (double x1, double z1) = poly[(k + 1) % poly.Count];
            if (dz < Math.Min(z0, z1) || dz > Math.Max(z0, z1))
            {
                continue;
            }

            double x = Math.Abs(z1 - z0) < 1e-12 ? (lowest ? Math.Min(x0, x1) : Math.Max(x0, x1)) : x0 + ((x1 - x0) * (dz - z0) / (z1 - z0));
            best = best is not { } b ? x : lowest ? Math.Min(b, x) : Math.Max(b, x);
        }

        return best;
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
