using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Rendering;

/// <summary>Tipo de superfície da peça de revolução (decide a cor).</summary>
public enum LatheSurface
{
    Stock,
    Machined,
    Section,
}

/// <summary>
/// Peça do torno em 3D: o perfil de revolução da <see cref="TurningStock"/> girado em volta de Z,
/// com um quarto removido (meia seção) para mostrar o perfil e o furo por dentro.
/// Barra bruta em bege, superfícies usinadas em cinza-azulado, corte em laranja-claro.
/// </summary>
public static partial class LatheSolidRenderer
{
    private const uint StockColor = 0xD9BC8C;
    private const uint MachinedColor = 0xB9C6D3;
    private const uint SectionColor = 0xE8A866;
    private const int Segments = 60;              // divisões da volta completa (6°: acerta os cantos do sextavado)

    /// <summary>WEB-GRAFICO-01: divisões da volta completa com a definição alta (3°, ainda acerta o sextavado).</summary>
    public const int HighDetailSegments = 120;

    /// <summary>Divisões da volta completa na definição normal.</summary>
    public const int NormalSegments = Segments;

    /// <summary>
    /// Renderiza com no máximo "maxPixels" no lado maior. Com "quarterSection", tira o quarto entre
    /// +X (cima) e +Y (observador) e mostra as faces cortadas.
    /// </summary>
    public static SolidImage Render(TurningStock stock, ViewCamera camera, bool quarterSection = true, int maxPixels = 1200)
    {
        double r = stock.Radius;
        var box = Bounds3.Empty.Include(new Point3(-r, -r, stock.MinZ)).Include(new Point3(r, r, stock.MaxZ));
        (double minU, double minV, double maxU, double maxV) = camera.ProjectBounds(ViewCamera.Corners(box));
        double widthMm = Math.Max(maxU - minU, 1e-3);
        double heightMm = Math.Max(maxV - minV, 1e-3);
        double ppm = Math.Min(maxPixels / widthMm, maxPixels / heightMm);
        int width = Math.Max(1, (int)Math.Ceiling(widthMm * ppm));
        int height = Math.Max(1, (int)Math.Ceiling(heightMm * ppm));

        var raster = new Raster3D(camera, minU, maxV, ppm, width, height);
        Draw(stock, raster, quarterSection);
        return new SolidImage(width, height, ppm, minU, maxV, raster.Pixels);
    }

    internal static void Draw(TurningStock stock, Raster3D raster, bool quarterSection) =>
        EmitQuads(stock, quarterSection, (a, b, c, d, n, surface) => raster.Quad(a, b, c, d, n, surface switch
        {
            LatheSurface.Stock => StockColor,
            LatheSurface.Section => SectionColor,
            _ => MachinedColor,
        }));

    /// <summary>
    /// Superfície da peça de revolução como quadriláteros (a, b, c, d em ordem, normal para fora,
    /// tipo de superfície). A mesma geometria serve ao rasterizador por CPU e à malha para GPU.
    /// </summary>
    public static void EmitQuads(TurningStock stock, bool quarterSection, Action<Point3, Point3, Point3, Point3, Point3, LatheSurface> quad) =>
        EmitQuads(stock, quarterSection, (a, b, c, d, n, surface, _) => quad(a, b, c, d, n, surface));

    /// <summary>
    /// Igual ao de cima, com o número T de quem cortou cada superfície usinada (0 = sem número),
    /// para colorir por ferramenta no modo técnico (SIM-COR-01).
    /// </summary>
    public static void EmitQuads(TurningStock stock, bool quarterSection, Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad) =>
        EmitQuads(stock, quarterSection, quad, Segments);

    /// <summary>Igual ao de cima, com o número de divisões da volta completa (múltiplo de 12).</summary>
    public static void EmitQuads(TurningStock stock, bool quarterSection, Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad, int fullSegments)
    {
        // Ângulos desenhados: volta inteira, ou de 90° a 360° (sem o quarto de cima/frente)
        double start = quarterSection ? Math.PI / 2 : 0;
        int segments = quarterSection ? fullSegments * 3 / 4 : fullSegments;
        double step = (2 * Math.PI - start) / segments;

        ReadOnlySpan<float> outer = stock.Outer;
        ReadOnlySpan<float> inner = stock.Inner;
        ReadOnlySpan<ushort> outerTool = stock.OuterTool;
        ReadOnlySpan<ushort> innerTool = stock.InnerTool;
        ReadOnlySpan<float> gapIn = stock.GapInner, gapOut = stock.GapOuter;
        ReadOnlySpan<ushort> gapTool = stock.GapTool;
        int n = stock.Slices;
        double length = stock.SliceLength;

        // Trechos de fatias com o mesmo perfil viram um cilindro só
        int first = 0;
        for (int i = 1; i <= n; i++)
        {
            if (i < n && outer[i] == outer[first] && inner[i] == inner[first] && outerTool[i] == outerTool[first] && innerTool[i] == innerTool[first]
                && gapIn[i] == gapIn[first] && gapOut[i] == gapOut[first])
            {
                continue;
            }

            double z0 = stock.MinZ + first * length;
            double z1 = stock.MinZ + i * length;
            float ro = outer[first], ri = inner[first];
            if (ro > ri)
            {
                LatheSurface surface = ro < stock.InitialOuter - 1e-4 ? LatheSurface.Machined : LatheSurface.Stock;
                Cylinder(quad, z0, z1, a => Clip(stock, ro, a), start, step, segments, surface, outerTool[first], outward: true);
                if (ri > 0)
                {
                    Cylinder(quad, z0, z1, _ => ri, start, step, segments, LatheSurface.Machined, innerTool[first], outward: false);
                }

                float gi = gapIn[first], go = gapOut[first];
                bool gap = go > gi;
                if (gap)
                {
                    // TORNO-BEDAME-FACE-01: paredes do canal de face (a de fora olha para dentro, a de dentro para fora)
                    Cylinder(quad, z0, z1, _ => go, start, step, segments, LatheSurface.Machined, gapTool[first], outward: false);
                    Cylinder(quad, z0, z1, _ => gi, start, step, segments, LatheSurface.Machined, gapTool[first], outward: true);
                }

                if (quarterSection)
                {
                    // Faces cortadas: plano θ = 0 (X+, Y = 0) e θ = 90° (Y+, X = 0)
                    // Normais apontam para o quarto removido (+Y na face θ = 0, +X na face θ = 90°)
                    double ro0 = Clip(stock, ro, 0), ro90 = Clip(stock, ro, Math.PI / 2);
                    foreach ((double a, double b0, double b90) in gap ? [(ri, gi, gi), (go, ro0, ro90)] : new[] { ((double)ri, ro0, ro90) })
                    {
                        quad(new Point3(a, 0, z0), new Point3(b0, 0, z0), new Point3(b0, 0, z1), new Point3(a, 0, z1),
                            new Point3(0, 1, 0), LatheSurface.Section, 0);
                        quad(new Point3(0, a, z0), new Point3(0, b90, z0), new Point3(0, b90, z1), new Point3(0, a, z1),
                            new Point3(1, 0, 0), LatheSurface.Section, 0);
                    }
                }
            }

            first = i;
        }

        // Faces planas (anéis) onde o perfil muda e nas pontas
        for (int i = 0; i <= n; i++)
        {
            if ((i > 0 && gapOut[i - 1] > gapIn[i - 1]) || (i < n && gapOut[i] > gapIn[i]))
            {
                GapRings(stock, i, start, step, segments, quad); // TORNO-BEDAME-FACE-01: algum lado tem canal de face
                continue;
            }

            float leftOuter = i > 0 ? outer[i - 1] : 0, leftInner = i > 0 ? inner[i - 1] : 0;
            float rightOuter = i < n ? outer[i] : 0, rightInner = i < n ? inner[i] : 0;
            if (leftOuter <= leftInner) { leftOuter = 0; leftInner = 0; }
            if (rightOuter <= rightInner) { rightOuter = 0; rightInner = 0; }
            double z = stock.MinZ + i * length;

            // Anel externo: entre os dois raios externos; anel do furo: entre os dois furos.
            // Quem cortou o anel: a fatia mais rebaixada (externo menor; furo maior); fatia vazia = quem a esvaziou.
            int leftTool = i > 0 ? SliceTool(stock, i - 1) : 0, rightTool = i < n ? SliceTool(stock, i) : 0;
            int outerRingTool = leftOuter < rightOuter ? (i > 0 && outer[i - 1] > inner[i - 1] ? outerTool[i - 1] : leftTool)
                : (i < n && outer[i] > inner[i] ? outerTool[i] : rightTool);
            int innerRingTool = leftInner > rightInner ? (i > 0 ? innerTool[i - 1] : 0) : (i < n ? innerTool[i] : 0);
            Ring(quad, z, Math.Min(leftOuter, rightOuter), Math.Max(leftOuter, rightOuter), start, step, segments, leftOuter > rightOuter ? 1 : -1, stock, outerRingTool);
            Ring(quad, z, Math.Min(leftInner, rightInner), Math.Max(leftInner, rightInner), start, step, segments, leftInner < rightInner ? 1 : -1, stock, innerRingTool);
        }
    }

    /// <summary>
    /// TORNO-BEDAME-FACE-01: anéis no limite entre as fatias i − 1 e i quando alguma tem vão. O material de cada lado é uma lista de
    /// faixas de raio; onde só um lado tem material sai um anel, com a normal para o lado vazio. A cor vem de quem esvaziou o outro lado.
    /// </summary>
    private static void GapRings(TurningStock stock, int i, double start, double step, int segments, Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad,
        Action<double, double>? circle = null)
    {
        int n = stock.Slices;
        List<(float A, float B)> left = i > 0 ? Bands(stock, i - 1) : [], right = i < n ? Bands(stock, i) : [];
        var cuts = new SortedSet<float>();
        foreach ((float a, float b) in left.Concat(right))
        {
            cuts.Add(a);
            cuts.Add(b);
        }

        float[] r = [.. cuts];
        double z = stock.MinZ + i * stock.SliceLength;
        for (int k = 0; k + 1 < r.Length; k++)
        {
            float mid = (r[k] + r[k + 1]) / 2;
            bool inLeft = left.Any(x => mid > x.A && mid < x.B), inRight = right.Any(x => mid > x.A && mid < x.B);
            if (inLeft == inRight)
            {
                continue;
            }

            int emptySlice = inLeft ? i : i - 1;
            int tool = emptySlice < 0 || emptySlice >= n ? 0 : ToolAt(stock, emptySlice, mid);
            Ring(quad, z, r[k], r[k + 1], start, step, segments, inLeft ? 1 : -1, stock, tool);
            circle?.Invoke(z, r[k]); // SIM-LEVE-01: arestas das bordas do anel (só no desenho simplificado)
            circle?.Invoke(z, r[k + 1]);
        }
    }

    /// <summary>Faixas de raio com material na fatia (uma, ou duas com o vão).</summary>
    private static List<(float A, float B)> Bands(TurningStock stock, int slice)
    {
        float o = stock.Outer[slice], ri = stock.Inner[slice];
        if (o <= ri)
        {
            return [];
        }

        return stock.HasGap(slice) ? [(ri, stock.GapInner[slice]), (stock.GapOuter[slice], o)] : [(ri, o)];
    }

    /// <summary>Quem tirou o material no raio da fatia: o vão, o furo, o externo ou quem esvaziou a fatia.</summary>
    private static int ToolAt(TurningStock stock, int slice, float radius)
    {
        if (stock.Outer[slice] <= stock.Inner[slice])
        {
            return SliceTool(stock, slice);
        }

        if (stock.HasGap(slice) && radius > stock.GapInner[slice] && radius < stock.GapOuter[slice])
        {
            return stock.GapTool[slice];
        }

        return radius <= stock.Inner[slice] ? stock.InnerTool[slice] : stock.OuterTool[slice];
    }

    /// <summary>Quem mexeu na fatia por último que se sabe: o furo (vazia por furação ou sangramento) ou o externo.</summary>
    private static int SliceTool(TurningStock stock, int slice) =>
        stock.InnerTool[slice] != 0 ? stock.InnerTool[slice] : stock.OuterTool[slice];

    /// <summary>Raio desenhado no ângulo: o da fatia, limitado pela borda da barra quadrada, retangular ou sextavada (WEB-01 S6).</summary>
    private static double Clip(TurningStock stock, double radius, double angle) =>
        stock.Section is { } section ? Math.Min(radius, section.RadiusAt(angle)) : radius;

    private static void Cylinder(Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad, double z0, double z1, Func<double, double> radiusAt, double start, double step, int segments, LatheSurface surface, int tool, bool outward)
    {
        for (int k = 0; k < segments; k++)
        {
            double a0 = start + k * step, a1 = a0 + step;
            double r0 = radiusAt(a0), r1 = radiusAt(a1);
            var p0 = new Point3(r0 * Math.Cos(a0), r0 * Math.Sin(a0), z0);
            var p1 = new Point3(r1 * Math.Cos(a1), r1 * Math.Sin(a1), z0);
            var p2 = new Point3(r1 * Math.Cos(a1), r1 * Math.Sin(a1), z1);
            var p3 = new Point3(r0 * Math.Cos(a0), r0 * Math.Sin(a0), z1);

            // Normal da face no plano XY (perpendicular à corda): redonda = radial; face plana do sextavado = a da face
            double nx = p1.Y - p0.Y, ny = -(p1.X - p0.X);
            double len = Math.Sqrt((nx * nx) + (ny * ny));
            double sign = outward ? 1 : -1;
            Point3 normal = len < 1e-12 ? new Point3(sign * Math.Cos(a0 + step / 2), sign * Math.Sin(a0 + step / 2), 0) : new Point3(sign * nx / len, sign * ny / len, 0);
            quad(p0, p1, p2, p3, normal, surface, tool);
        }
    }

    private static void Ring(Action<Point3, Point3, Point3, Point3, Point3, LatheSurface, int> quad, double z, double r0, double r1, double start, double step, int segments, int direction, TurningStock stock, int tool)
    {
        if (r1 - r0 < 1e-6)
        {
            return;
        }

        LatheSurface surface = r1 < stock.InitialOuter - 1e-4 || (z > stock.MinZ + 1e-6 && z < stock.MaxZ - 1e-6) ? LatheSurface.Machined : LatheSurface.Stock;
        var normal = new Point3(0, 0, direction);
        for (int k = 0; k < segments; k++)
        {
            double a0 = start + k * step, a1 = a0 + step;
            double r0a = Clip(stock, r0, a0), r0b = Clip(stock, r0, a1), r1a = Clip(stock, r1, a0), r1b = Clip(stock, r1, a1);
            if (r1a - r0a < 1e-9 && r1b - r0b < 1e-9)
            {
                continue; // a borda da barra já cobre este trecho do anel
            }

            quad(
                new Point3(r0a * Math.Cos(a0), r0a * Math.Sin(a0), z), new Point3(r1a * Math.Cos(a0), r1a * Math.Sin(a0), z),
                new Point3(r1b * Math.Cos(a1), r1b * Math.Sin(a1), z), new Point3(r0b * Math.Cos(a1), r0b * Math.Sin(a1), z),
                normal, surface, tool);
        }
    }
}
