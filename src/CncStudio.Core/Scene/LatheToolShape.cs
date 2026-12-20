using CncStudio.Core.Setup;

namespace CncStudio.Core.Scene;

/// <summary>
/// Desenho de uma ferramenta de torno no plano XZ, com a ponta de corte na origem.
/// X é o raio "para fora" do lado da ponta (a ferramenta externa tem o corpo em +X; a interna,
/// em −X, dentro do furo) e Z cresce para longe da face da peça. Uma só fonte para o desenho 3D
/// (<see cref="SceneMeshes.LatheTool"/>) e o 2D do desktop. Todos os polígonos são quadriláteros convexos.
/// </summary>
/// <param name="Insert">Inserto (pastilha) de corte.</param>
/// <param name="Holders">Corpo da ferramenta: barra, lâmina ou haste.</param>
/// <param name="Thickness">Espessura do inserto (eixo Y da cena), em mm.</param>
/// <param name="ChipBreaker">Desenha o quebra-cavaco (só no torneamento).</param>
public sealed record LatheToolShape(
    IReadOnlyList<(double X, double Z)> Insert,
    IReadOnlyList<LatheToolShape.HolderPart> Holders,
    double Thickness,
    bool ChipBreaker)
{
    /// <summary>Grampo superior do desenho padrão (pastilha 80° sem código ISO); com código ISO a pastilha leva só o parafuso central.</summary>
    public bool TopClamp { get; init; }

    /// <summary>
    /// Peça do corpo: polígono no plano XZ e faixa em Y relativa ao plano do inserto (o inserto vai de
    /// −Thickness/2 a +Thickness/2; o corpo comum fica por baixo dele).
    /// </summary>
    public sealed record HolderPart(IReadOnlyList<(double X, double Z)> Polygon, double Y0, double Y1, bool Round = false)
    {
        /// <summary>CODE-ROSCA-01: na peça redonda, corta a barra numa altura (Y) e deixa só a parte de baixo (cabeça com rebaixo).</summary>
        public double? SegmentTop { get; init; }
    }

    /// <summary>CODE-ROSCA-01: calço próprio (a pastilha de rosca não é convexa: o calço é o triângulo dela, sem o dente, reduzido).</summary>
    public IReadOnlyList<(double X, double Z)>? ShimPolygon { get; init; }

    /// <summary>CODE-ROSCA-01: pino de apoio da pastilha de rosca (centro no plano XZ), ao lado da pastilha.</summary>
    public (double X, double Z)? Pin { get; init; }

    /// <summary>Seção do cabo de um porta-ferramenta de torneamento (25 × 25 mm, padrão de mercado, ex.: PCLNR 2525).</summary>
    public const double ShankSize = 25;

    /// <summary>Diâmetro da barra de mandrilar (mm).</summary>
    public const double BoringBarSize = 16;

    private static HolderPart Rect(double x0, double x1, double z0, double z1, double y0, double y1, bool round = false) =>
        new([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1, round);

    /// <summary>Folga entre o inserto e o topo do cabo, onde fica a sede (calço) do inserto.</summary>
    public const double SeatHeight = 0.8;

    /// <summary>
    /// Escala do calço em relação ao inserto (pelo centro dele): o calço é menor que a pastilha, para as arestas de corte
    /// ficarem em balanço e não tocarem a peça.
    /// </summary>
    public const double ShimScale = 0.9;

    /// <summary>Contorno do calço no plano XZ: o inserto reduzido pelo centro dele (<see cref="ShimScale"/>), por dentro do inserto.</summary>
    public IReadOnlyList<(double X, double Z)> Shim
    {
        get
        {
            if (ShimPolygon is { } own)
            {
                return own;
            }

            double cx = Insert.Average(p => p.X), cz = Insert.Average(p => p.Z);
            return [.. Insert.Select(p => (cx + ((p.X - cx) * ShimScale), cz + ((p.Z - cz) * ShimScale)))];
        }
    }

    /// <summary>
    /// Largura de corte e posição dela em Z: a ponta programada fica em "Offset" do centro do corte. <paramref name="RadialWidth"/>
    /// (TORNO-BEDAME-FACE-01): largura do corte no raio, para dentro do X programado (bedame de face); 0 = corta só no raio da ponta.
    /// </summary>
    public readonly record struct CutSpec(double HalfWidth, double Offset, double RadialWidth = 0)
    {
        /// <summary>CODE-BEDAME-RAIO-01: corta só pela varredura da pastilha (<see cref="CuttingInsert"/>), sem a faixa reta.</summary>
        public bool InsertOnly { get; init; }

        /// <summary>
        /// TORNO-RAIO-PONTA-01: torneamento. O ponto programado é a ponta teórica da pastilha: o corte não passa dele em Z.
        /// A faixa reta vira só a ponta (meia fatia para +Z); com pastilha cadastrada, a varredura dela corta o resto.
        /// É o corte que não é bedame (Offset), bedame de face (RadialWidth) nem rosca (ThreadTooth).
        /// </summary>
        public bool TipOnly => Offset == 0 && RadialWidth == 0 && ThreadTooth == 0 && !InsertOnly;

        /// <summary>CODE-ROSCA-02: altura do dente de 60° da pastilha de rosca (mm); 0 = não corta rosca em V.</summary>
        public double ThreadTooth { get; init; }

        /// <summary>CODE-ROSCA-02: rosca interna (abre o furo); falso = externa.</summary>
        public bool ThreadInternal { get; init; }
    }

    /// <summary>CODE-ROSCA-02: altura do dente de 60° da pastilha de rosca (o mesmo do desenho, <see cref="ThreadInsert"/>).</summary>
    public const double ThreadToothDepth = 1.5;

    /// <summary>Meia largura em Z do corte do bedame de face: só a aresta da ponta (a lâmina é paralela a Z).</summary>
    public const double FaceBladeEdge = 0.05;

    /// <summary>Raio de ponta padrão do torneamento (mm).</summary>
    public const double NoseRadius = 0.4;

    private const double TurnInscribed = 12.7;

    /// <summary>Tipo de ferramenta do torno; ferramenta sem cadastro vale como torneamento externo.</summary>
    public static ToolKind KindOf(SetupTool? tool) => tool is { IsLathe: true } ? tool.Kind : ToolKind.TurnExternal;

    /// <summary>A ferramenta trabalha dentro do furo (corpo do lado do eixo).</summary>
    public static bool IsInternal(ToolKind kind) => kind is ToolKind.TurnInternal or ToolKind.PartInternal or ToolKind.ThreadInternal;

    /// <summary>
    /// Largura e posição do corte em Z. Torneamento e rosca cortam na ponta (raio de ponta);
    /// o bedame corta a largura inteira do inserto a partir do canto da ponta do lado da placa (−Z), para o lado de +Z (em direção à face).
    /// CODE-TORNO-02 (Igor, 14/12): o zero do bedame é o canto do lado da placa, no CAM, na simulação e no desenho.
    /// </summary>
    public static CutSpec CutOf(SetupTool? tool) => KindOf(tool) switch
    {
        // CODE-BEDAME-RAIO-01: bedame com raio corta pelo contorno arredondado (pastilha), não pela faixa reta
        ToolKind.PartExternal or ToolKind.PartInternal => new CutSpec(Math.Max(0.1, tool!.InsertWidth) / 2, Math.Max(0.1, tool.InsertWidth) / 2)
        { InsertOnly = PartingRadius(tool) > 0 },
        // TORNO-BEDAME-FACE-01: a lâmina do bedame de face é paralela a Z; a largura fica no raio, do X programado para dentro
        ToolKind.PartFace => new CutSpec(FaceBladeEdge, 0, Math.Max(0.1, tool!.InsertWidth)),
        ToolKind.ThreadExternal or ToolKind.ThreadInternal => new CutSpec(0.2, 0) { ThreadTooth = ThreadToothDepth, ThreadInternal = tool!.Kind == ToolKind.ThreadInternal },
        // WEB-01 S3: raio da ponta digitado no setup (campo "Raio da ponta"); sem ele, o padrão de sempre
        _ => new CutSpec(tool is { IsLathe: true, CornerRadius: > 0 } t ? t.CornerRadius : NoseRadius, 0),
    };

    /// <summary>
    /// CODE-TORNO-01: polígono da pastilha que corta no simulador (ponta na origem), só no torneamento externo e interno de uma
    /// ferramenta cadastrada (setup ou cabeçalho do programa). Sem cadastro, rosca, bedame e broca: null (corta como antes, pela ponta).
    /// </summary>
    public static IReadOnlyList<(double X, double Z)>? CuttingInsert(SetupTool? tool) =>
        tool is { IsLathe: true, Kind: ToolKind.TurnExternal or ToolKind.TurnInternal }
        || (tool is { IsLathe: true, Kind: ToolKind.PartExternal or ToolKind.PartInternal } && PartingRadius(tool) > 0) ? Of(tool).Insert : null;

    /// <summary>CODE-BEDAME-RAIO-01: raio dos cantos da frente do bedame, limitado à metade da largura; 0 = canto vivo.</summary>
    public static double PartingRadius(SetupTool? tool) =>
        tool is { Kind: ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace, CornerRadius: > 0 } t && double.IsFinite(t.CornerRadius)
            ? Math.Min(t.CornerRadius, Math.Max(0.5, t.InsertWidth) / 2) : 0;

    /// <summary>
    /// CODE-BEDAME-RAIO-01: frente do bedame (aresta em X = 0, de Z 0 a "width") com os dois cantos arredondados em "radius", do
    /// ponto (radius, 0) ao (radius, width), em arcos de 5°. Sem raio: os dois cantos vivos. Mesma conta do roundedFront do tool-drawing.js.
    /// </summary>
    public static IReadOnlyList<(double X, double Z)> RoundedFront(double width, double radius)
    {
        double r = Math.Clamp(radius, 0, width / 2);
        if (r < 1e-6)
        {
            return [(0, 0), (0, width)];
        }

        const int n = 18;
        var pts = new List<(double X, double Z)>(2 * n + 2);
        for (int i = 0; i <= n; i++)
        {
            double a = (90 - (90.0 * i / n)) * Math.PI / 180;
            pts.Add((r - (r * Math.Cos(a)), r - (r * Math.Sin(a))));
        }

        for (int i = 0; i <= n; i++)
        {
            double a = 90.0 * i / n * Math.PI / 180;
            (double X, double Z) p = (r - (r * Math.Cos(a)), width - r + (r * Math.Sin(a)));
            if (Math.Abs(p.X - pts[^1].X) > 1e-9 || Math.Abs(p.Z - pts[^1].Z) > 1e-9)
            {
                pts.Add(p);
            }
        }

        return pts;
    }

    public static LatheToolShape Of(SetupTool? tool)
    {
        ToolKind kind = KindOf(tool);
        double width = Math.Max(0.5, tool?.InsertWidth ?? SetupTool.DefaultInsertWidth);
        LatheToolShape shape = kind switch
        {
            ToolKind.PartExternal or ToolKind.PartInternal => Parting(width, PartingRadius(tool)),
            ToolKind.PartFace => FaceParting(width, PartingRadius(tool)),
            ToolKind.ThreadExternal or ToolKind.ThreadInternal => Thread(tool, kind == ToolKind.ThreadInternal),
            _ => InsertIso.Parse(tool?.IsoCode) is { } iso ? IsoTurning(iso, InsertIso.HolderApproach(tool?.HolderCode)) : Turning(),
        };

        // Interna: espelha em X (o corpo fica do lado do eixo) e troca o corpo por uma barra que sai do furo
        return IsInternal(kind) && kind != ToolKind.ThreadInternal ? shape.Mirrored(InsertIso.BoringBarDiameter(tool?.HolderCode)) : shape;
    }

    // Inserto rômbico de 80° (CNMG 12 = 12,7 mm), ponta na origem; cabo quadrado de 25 mm atrás dele (como um PCLNR 2525)
    private static LatheToolShape Turning()
    {
        double side = TurnInscribed / Math.Sin(80 * Math.PI / 180);
        double bisector = Math.PI / 4, half = 40 * Math.PI / 180;
        (double X, double Z) a = (side * Math.Cos(bisector + half), side * Math.Sin(bisector + half));
        (double X, double Z) b = (side * Math.Cos(bisector - half), side * Math.Sin(bisector - half));
        (double X, double Z) c = (a.X + b.X, a.Z + b.Z);
        const double thickness = 4.76;
        return new LatheToolShape(
            [(0, 0), b, c, a],
            [
                // Cabeça: afina da seção do cabo até o canto do inserto (como a cabeça de um PCLNR)
                new HolderPart([(1.4, 3.2), (28, 2.5), (28, 2.5 + ShankSize), (3.4, 15.5)], -thickness / 2 - SeatHeight - ShankSize, -thickness / 2 - SeatHeight),
                Rect(27, 80, 2.5, 2.5 + ShankSize, -thickness / 2 - SeatHeight - ShankSize, -thickness / 2 - SeatHeight),
            ],
            thickness, true) { TopClamp = true };
    }

    /// <summary>
    /// WEB-FERR-ISO-01: pastilha pela forma e tamanho do código ISO, com a aresta principal no ângulo de posição κ do suporte
    /// (sem suporte: bissetriz a 45°, como o desenho padrão). Ângulos contados a partir de +Z girando para +X. A cabeça do
    /// suporte envolve os cantos de trás da pastilha e desce até o cabo de 25 mm, do lado +Z. Mesma conta do tool-drawing.js da web.
    /// </summary>
    public static IReadOnlyList<(double X, double Z)> IsoInsert(InsertIso iso, double? approach)
    {
        static (double X, double Z) U(double deg, double length) => (Math.Sin(deg * Math.PI / 180) * length, Math.Cos(deg * Math.PI / 180) * length);
        double a = iso.NoseAngle > 0 ? iso.NoseAngle : 90;
        double t1 = approach is { } k ? 180 - k : 45 + a / 2, t2 = t1 - a, l = iso.Size;
        switch (iso.Shape)
        {
            case 'R':
            {
                double r = l / 2;
                return [.. Enumerable.Range(0, 40).Select(i => (r + r * Math.Sin(i * 9 * Math.PI / 180 - Math.PI / 2), r * Math.Cos(i * 9 * Math.PI / 180 - Math.PI / 2)))];
            }

            case 'T':
                return [(0, 0), U(t1, l), U(t2, l)];
            case 'W':
            {
                // Trigonal: cantos de 80° e vértices de 160° alternados, lados iguais
                var pts = new List<(double X, double Z)> { (0, 0) };
                double h = t1;
                for (int i = 0; i < 5; i++)
                {
                    (double X, double Z) d = U(h, l);
                    pts.Add((pts[^1].X + d.X, pts[^1].Z + d.Z));
                    h -= i % 2 == 0 ? 20 : 100;
                }

                return pts;
            }

            default:
            {
                (double X, double Z) p = U(t1, l), q = U(t2, l);
                return [(0, 0), q, (p.X + q.X, p.Z + q.Z), p];
            }
        }
    }

    private static LatheToolShape IsoTurning(InsertIso iso, double? approach)
    {
        IReadOnlyList<(double X, double Z)> insert = IsoInsert(iso, approach);
        (double X, double Z) c = (insert.Average(p => p.X), insert.Average(p => p.Z));
        double reach = insert.Max(p => Math.Sqrt(p.X * p.X + p.Z * p.Z));
        (double X, double Z) Out((double X, double Z) p, double k)
        {
            double d = Math.Max(1e-9, Math.Sqrt(Math.Pow(p.X - c.X, 2) + Math.Pow(p.Z - c.Z, 2)));
            return (p.X + (p.X - c.X) / d * k, p.Z + (p.Z - c.Z) / d * k);
        }

        // Sede: cantos de trás 3 mm para fora, cantos perto da ponta 0,8 mm para dentro (as arestas de corte ficam livres)
        List<(double X, double Z)> seat = [.. insert.Where(p => Math.Sqrt(p.X * p.X + p.Z * p.Z) > 1.5)
            .Select(p => Out(p, Math.Sqrt(p.X * p.X + p.Z * p.Z) > 0.75 * reach ? 3 : -0.8))];
        double zMin = Math.Max(0.8, insert.Min(p => p.Z) + 1), xTop = Math.Max(insert.Max(p => p.X) + 2, 18);
        List<(double X, double Z)> head = Hull([.. seat, (xTop, zMin), (xTop, zMin + ShankSize)]);
        double y1 = -iso.Thickness / 2 - SeatHeight, y0 = y1 - ShankSize;
        return new LatheToolShape(insert, [new HolderPart(head, y0, y1), Rect(xTop - 0.5, 80, zMin, zMin + ShankSize, y0, y1)], iso.Thickness, true);
    }

    /// <summary>
    /// CODE-TORNO-01: área varrida pela pastilha (convexa) num trecho reto que anda (dX, dZ): a envoltória da pastilha no começo e no fim
    /// do trecho, com a ponta do começo na origem.
    /// </summary>
    public static IReadOnlyList<(double X, double Z)> Swept(IReadOnlyList<(double X, double Z)> insert, double dX, double dZ) =>
        Math.Abs(dX) < 1e-12 && Math.Abs(dZ) < 1e-12 ? insert : Hull(Shifted(insert, dX, dZ));

    private static List<(double X, double Z)> Shifted(IReadOnlyList<(double X, double Z)> insert, double dX, double dZ)
    {
        var all = new List<(double X, double Z)>(insert.Count * 2);
        all.AddRange(insert);
        foreach ((double x, double z) in insert)
        {
            all.Add((x + dX, z + dZ));
        }

        return all;
    }

    /// <summary>Envoltória convexa (monotone chain) no plano XZ, no sentido de giro dos outros polígonos.</summary>
    private static List<(double X, double Z)> Hull(List<(double X, double Z)> points)
    {
        var p = points.Distinct().OrderBy(q => q.Z).ThenBy(q => q.X).ToList();
        static double Cross((double X, double Z) o, (double X, double Z) a, (double X, double Z) b) =>
            (a.Z - o.Z) * (b.X - o.X) - (a.X - o.X) * (b.Z - o.Z);
        var lower = new List<(double X, double Z)>();
        foreach ((double X, double Z) q in p)
        {
            while (lower.Count >= 2 && Cross(lower[^2], lower[^1], q) <= 0) { lower.RemoveAt(lower.Count - 1); }
            lower.Add(q);
        }

        var upper = new List<(double X, double Z)>();
        for (int i = p.Count - 1; i >= 0; i--)
        {
            while (upper.Count >= 2 && Cross(upper[^2], upper[^1], p[i]) <= 0) { upper.RemoveAt(upper.Count - 1); }
            upper.Add(p[i]);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        return [.. lower, .. upper];
    }

    /// <summary>Espessura da pastilha de rosca (11 e 16 ER/NR), mm.</summary>
    public const double ThreadInsertThickness = 3.5;

    /// <summary>CODE-ROSCA-02: o suporte de rosca é conhecido (código da lista ou alguma medida digitada); sem ele o desenho é o padrão, ilustrativo.</summary>
    public static bool ThreadHolderKnown(SetupTool? tool) =>
        tool is { Kind: ToolKind.ThreadExternal or ToolKind.ThreadInternal }
        && (ThreadHolder.Find(tool.HolderCode) is not null || tool.ThreadShank.HasValue || tool.ThreadB.HasValue || tool.ThreadBarDiameter.HasValue
            || tool.ThreadF.HasValue || tool.ThreadL.HasValue || tool.ThreadL1.HasValue || tool.ThreadDmin.HasValue);

    /// <summary>
    /// CODE-ROSCA-01: suporte da rosca pelo código do cadastro (lista <see cref="ThreadHolder.Catalog"/>); sem código ou código fora da
    /// lista, o desenho padrão (SER2525M16 na externa, SNR0016Q16 na interna). A pastilha vem do código dela ("16ER", "11NR") ou do suporte.
    /// </summary>
    public static ThreadHolder ThreadHolderOf(SetupTool? tool, bool isInternal)
    {
        ThreadHolder holder = ThreadHolder.Find(tool?.HolderCode) is { } h && h.Internal == isInternal ? h : ThreadHolder.Default(isInternal);
        if (ThreadHolder.InsertSizeOf(tool?.IsoCode) is { } size)
        {
            holder = holder with { InsertSize = size };
        }

        // medidas digitadas no cadastro mandam sobre as da lista
        return tool is null ? holder : holder with
        {
            Shank = tool.ThreadShank ?? holder.Shank,
            B = tool.ThreadB ?? holder.B,
            D = tool.ThreadBarDiameter ?? holder.D,
            F = tool.ThreadF ?? holder.F,
            L = tool.ThreadL ?? holder.L,
            L1 = tool.ThreadL1 ?? holder.L1,
            Dmin = tool.ThreadDmin ?? holder.Dmin,
        };
    }

    /// <summary>
    /// CODE-ROSCA-01: pastilha de rosca deitada (laydown, 3 dentes) com a ponta do dente de 60° na origem e a bissetriz do dente no raio
    /// (−X na externa, +X na interna). Atrás do dente fica o canto do triângulo; um lado do triângulo corre paralelo ao eixo da
    /// ferramenta (X) e o outro sai a 60° para +Z (lado do corpo), como na imagem aprovada (v3). Os outros dois cantos ficam
    /// aparados em 1 mm. Não é convexo (canto para dentro entre o dente e o lado a 60°), mas é estrela a partir da ponta.
    /// </summary>
    public static IReadOnlyList<(double X, double Z)> ThreadInsert(double edge, bool isInternal)
    {
        const double tooth = ThreadToothDepth;
        double half = tooth * Math.Tan(Math.PI / 6), s = isInternal ? -1 : 1, h = Math.Sqrt(3) / 2;
        (double X, double Z) a = (s * tooth, 0), b = (s * (tooth + edge), 0), c = (s * (tooth + (edge / 2)), edge * h);
        (double X, double Z) Toward((double X, double Z) from, (double X, double Z) to, double d) =>
            (from.X + ((to.X - from.X) / edge * d), from.Z + ((to.Z - from.Z) / edge * d));
        // começa na ponta: o contorno é "estrela" a partir dela (o dente faz um canto para dentro do lado de +Z, como a pastilha real)
        return [(0, 0), (a.X, -half), Toward(b, a, 1), Toward(b, c, 1), Toward(c, b, 1), Toward(c, a, 1), (a.X, half)];
    }

    private static LatheToolShape Thread(SetupTool? tool, bool isInternal)
    {
        ThreadHolder h = ThreadHolderOf(tool, isInternal);
        double edge = ThreadHolder.InsertEdge(h.InsertSize), t = ThreadInsertThickness;
        IReadOnlyList<(double X, double Z)> insert = ThreadInsert(edge, isInternal);
        (double X, double Z) c = (insert.Average(p => p.X), insert.Average(p => p.Z));
        double s = isInternal ? -1 : 1;
        // calço: o triângulo (sem o dente) reduzido pelo centro dele, com o mesmo número de pontos da pastilha
        List<(double X, double Z)> body = [insert[2], insert[3], insert[4], insert[5], (s * 1.5, 0)];
        (double X, double Z) bc = (body.Average(p => p.X), body.Average(p => p.Z));
        List<(double X, double Z)> shim = [.. body.Select(p => (bc.X + ((p.X - bc.X) * ShimScale * 0.95), bc.Z + ((p.Z - bc.Z) * ShimScale * 0.95)))];
        shim = [shim[4], shim[4], shim[0], shim[1], shim[2], shim[3], shim[4]];
        // pino de apoio atrás do canto de cima (+Z) da pastilha
        (double X, double Z) pin = (s * ((1.5 + (edge / 2)) + 1.2), (edge * Math.Sqrt(3) / 2) + 1.6);
        if (!isInternal)
        {
            // SER: cabeça de largura B (da ponta até o lado de trás do cabo) e comprimento L1, chanfro no canto de trás, degrau até o cabo
            double y1 = -t / 2 - SeatHeight, y0 = y1 - h.Shank, step = h.L1 + 1.5, back = h.B;
            List<(double X, double Z)> head = [(2.6, 0.3), (h.L1, 0.3), (step, back - h.Shank), (step, back), (2.6 + 7, back), (2.6, back - 7)];
            double wall = Math.Max(c.X, insert.Max(p => p.X)) + 1.5;
            return new LatheToolShape(
                insert,
                [
                    new HolderPart(head, y0, y1),
                    Rect(Math.Min(wall, step - 1), step, 0.3, back, y1, t / 2 + 1.5),            // encosto alto atrás da pastilha
                    Rect(step, Math.Max(step + 10, h.L), back - h.Shank, back, y0, y1),         // cabo quadrado
                ],
                t, true) { Pin = pin, ShimPolygon = shim };
        }

        // SNR: barra redonda Ød com o eixo na altura do centro (Y = t/2, a face de cima da pastilha fica no eixo) e a f da ponta;
        // na cabeça (L1) a barra é rebaixada até a face de baixo da pastilha
        double axis = -h.F, r = h.D / 2, yAxis = t / 2;
        return new LatheToolShape(
            insert,
            [
                Rect(axis - r, axis + r, 0.3, h.L1, yAxis - r, yAxis + r, round: true) with { SegmentTop = -t / 2 },
                Rect(axis - r, axis + r, h.L1, Math.Max(h.L1 + 10, h.L), yAxis - r, yAxis + r, round: true),
            ],
            t, true) { Pin = pin, ShimPolygon = shim };
    }

    // Bedame (como um porta-lâmina de canal tipo DGTR 25B, 25 × 25 mm): inserto de metal duro de largura "width" com o canto da
    // ponta do lado da placa (−Z) na origem (ocupa Z de 0 a +width, CODE-TORNO-02), assentado no topo de uma cabeça fina (um pouco mais fina que o
    // inserto, para entrar no canal), com a garra atrás dele. Atrás da cabeça o corpo alarga a 45° só para o lado +Z (oposto
    // ao mandril) até o cabo de 25 × 25 mm, com o parafuso de fixação na frente do cabo. Medidas ilustrativas, não cotas de fabricante.
    private const double PartingInsertLength = 14, PartingHeadLength = 32, PartingHeight = 25, PartingBodyLength = 140;

    private readonly record struct PartingLayout(double Top, double Thickness, double Z0, double Z1, double Widen)
    {
        public static PartingLayout Of(double width, double insertHeight)
        {
            double thickness = Math.Max(0.4, width - 2 * Math.Min(0.2, width * 0.1)); // cabeça mais fina que o inserto (ex.: 3 → 2,6)
            double z0 = width / 2 - thickness / 2;                                     // cabeça centrada no inserto
            return new PartingLayout(-insertHeight / 2, thickness, z0, z0 + thickness, ShankSize - thickness);
        }
    }

    private static LatheToolShape Parting(double width, double radius = 0)
    {
        const double insertHeight = 8;
        PartingLayout l = PartingLayout.Of(width, insertHeight);
        double bottom = l.Top - PartingHeight + insertHeight; // cabeça e cabo com 25 mm de altura no total, abaixo do inserto
        double bodyStart = PartingHeadLength + l.Widen;
        return new LatheToolShape(
            [(PartingInsertLength, 0), (PartingInsertLength, width), .. RoundedFront(width, radius).Reverse()],
            [
                Rect(1.5, PartingHeadLength, l.Z0, l.Z1, bottom, l.Top),                                          // cabeça (sob o inserto)
                Rect(PartingInsertLength, PartingHeadLength, l.Z0, l.Z1, l.Top, insertHeight / 2 - 1),            // garra atrás do inserto
                new HolderPart([(PartingHeadLength, l.Z0), (bodyStart, l.Z0), (bodyStart, l.Z0 + ShankSize), (PartingHeadLength, l.Z1)],
                    bottom, insertHeight / 2 + 2),                                                                // alargamento a 45°
                Rect(bodyStart, PartingBodyLength, l.Z0, l.Z0 + ShankSize, bottom, insertHeight / 2 + 2),         // cabo 25 × 25
            ],
            insertHeight, false);
    }

    /// <summary>
    /// TORNO-BEDAME-FACE-01: bedame de face. A lâmina sai paralela a Z (para longe da face) com a largura no raio, do X programado
    /// (aresta de maior Ø, na origem) para dentro (−X); o cabo de 25 mm volta para fora (+X), atrás da lâmina.
    /// </summary>
    private static LatheToolShape FaceParting(double width, double radius = 0)
    {
        const double insertHeight = 8, blade = 24;
        double top = insertHeight / 2, shankZ = PartingInsertLength + blade;
        return new LatheToolShape(
            [.. RoundedFront(width, radius).Select(p => (-p.Z, p.X)).Reverse(), (0, PartingInsertLength), (-width, PartingInsertLength)],
            [
                Rect(-width, 0, PartingInsertLength, shankZ, -top, top - 1),                                   // lâmina, da largura do inserto
                Rect(-width, 80, shankZ, shankZ + ShankSize, top - ShankSize, top),                            // cabo 25 × 25
            ],
            insertHeight, false);
    }

    /// <summary>Centro (X, Z) e altura do topo do cabo do bedame, onde fica o parafuso de fixação.</summary>
    public static (double X, double Z, double Top) PartingBlockTop(double width)
    {
        PartingLayout l = PartingLayout.Of(width, 8);
        return (PartingHeadLength + l.Widen + 10, l.Z0 + ShankSize / 2, 4 + 2);
    }

    /// <summary>
    /// Espelho em X; nas ferramentas internas o corpo é uma barra que corre ao longo de Z, para fora do furo. CODE-TORNO-01: o Ø da barra
    /// vem do código do suporte (S08H = Ø8, S16Q = Ø16; sem código, 16) e o eixo dela fica a Ø/2 + 0,3 × a largura da pastilha da ponta
    /// (perto do "f" de catálogo: S16Q-SCLCR09 ≈ 11, S08H-SCLCR06 ≈ 6).
    /// </summary>
    private LatheToolShape Mirrored(double? barDiameter)
    {
        static IReadOnlyList<(double X, double Z)> Flip(IReadOnlyList<(double X, double Z)> p) =>
            [.. p.Select(v => (-v.X, v.Z)).Reverse()];

        double size = barDiameter ?? BoringBarSize;
        double center = -(size / 2 + 0.3 * Width(Insert));
        HolderPart bar = Rect(center - size / 2, center + size / 2, 3.5, 100, -size / 2, size / 2, round: true);
        return this with { Insert = Flip(Insert), Holders = [bar] };
    }

    /// <summary>Menor largura do polígono (convexo): na pastilha rômbica, o círculo inscrito.</summary>
    private static double Width(IReadOnlyList<(double X, double Z)> poly)
    {
        double best = double.PositiveInfinity;
        for (int k = 0; k < poly.Count; k++)
        {
            (double x0, double z0) = poly[k];
            (double x1, double z1) = poly[(k + 1) % poly.Count];
            double len = Math.Sqrt(((x1 - x0) * (x1 - x0)) + ((z1 - z0) * (z1 - z0)));
            if (len < 1e-9)
            {
                continue;
            }

            double far = poly.Max(q => Math.Abs(((q.X - x0) * (z1 - z0)) - ((q.Z - z0) * (x1 - x0))) / len);
            best = Math.Min(best, far);
        }

        return double.IsFinite(best) ? best : 0;
    }
}
