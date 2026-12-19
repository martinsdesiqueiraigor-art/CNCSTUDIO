using System.Globalization;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Scene;

/// <summary>
/// SETUP-DESK-01 S1: desenho técnico 2D da ferramenta, em mm, para a tela do Setup do desktop (o web desenha o mesmo no
/// tool-drawing.js). Só geometria e textos: a tela escolhe cores e escala.
/// <para>Fresa: vista de lado, eixo da ferramenta na vertical (X = raio, Y para cima), ponta em (0, 0); corte, haste,
/// porca ER e corpo BT40 com as mesmas contas do 3D (<see cref="SceneMeshes"/>).</para>
/// <para>Torno: vista de cima, X da tela = Z da máquina e Y da tela = X (raio), ponta em (0, 0); os contornos são os do
/// <see cref="LatheToolShape"/> (os mesmos do 3D), com a peça em volta da ponta.</para>
/// Nada suposto: medida vazia desenha uma forma só para mostrar o tipo, com contorno tracejado, e a cota diz "?".
/// </summary>
public sealed record ToolSketch(
    IReadOnlyList<ToolSketch.Shape> Shapes,
    IReadOnlyList<ToolSketch.Dimension> Dimensions,
    string Caption,
    string? Legend,
    bool Lathe)
{
    /// <summary>O que cada contorno representa (a tela pinta por papel).</summary>
    public enum Role
    {
        /// <summary>Material da peça em corte, em volta da ponta (torno).</summary>
        Part,

        /// <summary>Cabo, barra, lâmina ou corpo BT40.</summary>
        Holder,

        /// <summary>Porca ER (fresa).</summary>
        Nut,

        /// <summary>Parte cortante da fresa ou broca (cobertura).</summary>
        Cutter,

        /// <summary>Haste lisa (aço).</summary>
        Shank,

        /// <summary>Pastilha ou inserto (torno).</summary>
        Insert,

        /// <summary>Calço sob a pastilha.</summary>
        Shim,

        /// <summary>Parafuso ou pino.</summary>
        Screw,
    }

    /// <summary>Contorno fechado na coordenada da tela em mm (X para a direita, Y para cima).</summary>
    public sealed record Shape(Role Role, IReadOnlyList<(double X, double Y)> Points, bool Dashed = false);

    /// <summary>Cota de (X1, Y1) a (X2, Y2); o texto já vem com "?" quando a medida está vazia.</summary>
    public sealed record Dimension(double X1, double Y1, double X2, double Y2, string Label);

    /// <summary>Recorte do cabo do torno (mm a partir da ponta), como no desenho do web.</summary>
    public const double LatheCrop = 44;

    /// <summary>Recorte da lâmina do bedame.</summary>
    public const double PartingCrop = 30;

    public static ToolSketch Of(SetupTool tool) => tool.IsLathe ? LatheSketch(tool) : MillSketch(tool);

    /// <summary>Texto da medida: "?" quando vazia ou zero (nada suposto).</summary>
    public static string Format(double value) =>
        double.IsFinite(value) && value > 0 ? value.ToString("0.###", CultureInfo.GetCultureInfo("pt-BR")) : "?";

    private static bool Has(double v) => double.IsFinite(v) && v > 0;

    // ───────────────────────── Fresa ─────────────────────────

    private static ToolSketch MillSketch(SetupTool t)
    {
        bool face = t.Kind == ToolKind.FaceMill;
        double d = Has(t.Diameter) ? t.Diameter : 10, r = d / 2;
        double lc = Has(t.CuttingLength) ? t.CuttingLength : face ? r * 0.6 : d * 2.5;
        double hl = Has(t.HolderLength) ? t.HolderLength : 45;
        double hd = Has(t.HolderDiameter) ? t.HolderDiameter : face ? d * 0.5 : Math.Max(d * 1.8, 20);
        double nutR = Math.Max(hd / 2, face ? 0 : r);
        double shank = face ? 0 : Math.Min(12, Math.Max(4, d * 0.5));
        double zb = lc + shank;
        var bt = BtOutline(zb, nutR, hl, r);

        var shapes = new List<Shape>
        {
            new(Role.Holder, Revolved(bt.Body), !Has(t.HolderLength)),
            new(Role.Nut, Revolved(bt.Nut), !Has(t.HolderDiameter)),
        };

        List<(double R, double Z)> cut = t.Kind switch
        {
            ToolKind.BallEndMill => [(0, 0), .. Enumerable.Range(1, 12).Select(i => Arc(r, r, i / 12.0)), (r, lc), (0, lc)],
            ToolKind.BullNoseEndMill => BullNose(r, Math.Min(r, Math.Max(0, t.CornerRadius)), lc),
            ToolKind.Drill => [(0, 0), (r, Math.Min(DrillTipHeight(r, t.TipAngle), lc * 0.9)), (r, lc), (0, lc)],
            ToolKind.Tap => [(0, 0), (r * 0.7, 0), (r, Math.Min(lc * 0.3, d * 0.6)), (r, lc), (0, lc)],
            _ => [(0, 0), (r, 0), (r, lc), (0, lc)],
        };
        shapes.Add(new Shape(face ? Role.Holder : Role.Cutter, Revolved(cut), !Has(t.Diameter)));
        if (shank > 0)
        {
            shapes.Add(new Shape(Role.Shank, [(-r, lc), (r, lc), (r, zb), (-r, zb)]));
        }

        double right = Math.Max(Math.Max(r, nutR), bt.FlangeR) + 6;
        var dims = new List<Dimension>
        {
            new(-r, -6, r, -6, "Ø " + Format(t.Diameter)),
            new(right, 0, right, lc, "Lc " + Format(t.CuttingLength)),
            new(right, zb, right, bt.ZFlange, "Lp " + Format(t.HolderLength)),
            new(-nutR - 6, zb + bt.Ln * 0.7, -nutR - 6, zb + bt.Ln * 0.7, "Ø " + Format(t.HolderDiameter)),
        };
        return new ToolSketch(shapes, dims, MillCaption(t.Kind) + " · BT40 · ER", null, false);
    }

    private static string MillCaption(ToolKind kind) => kind switch
    {
        ToolKind.BallEndMill => "Fresa esférica",
        ToolKind.BullNoseEndMill => "Fresa toroidal",
        ToolKind.Drill => "Broca",
        ToolKind.Tap => "Macho",
        ToolKind.FaceMill => "Fresa de facear",
        _ => "Fresa de topo",
    };

    /// <summary>Altura da ponta da broca pelo ângulo (vazio ou fora de 0–180° = 118°, só para a forma).</summary>
    public static double DrillTipHeight(double radius, double tipAngle)
    {
        double a = tipAngle is > 0 and < 180 ? tipAngle : SetupTool.DefaultDrillTipAngle;
        return radius / Math.Tan(a / 2 * Math.PI / 180);
    }

    private static (double R, double Z) Arc(double r, double rc, double f)
    {
        double a = Math.PI / 2 * f;
        return (r - rc + rc * Math.Sin(a), rc - rc * Math.Cos(a));
    }

    private static List<(double R, double Z)> BullNose(double r, double rc, double lc)
    {
        List<(double R, double Z)> pts = [(0, 0), (r - rc, 0)];
        pts.AddRange(Enumerable.Range(1, 8).Select(i => Arc(r, rc, i / 8.0)));
        pts.Add((r, lc));
        pts.Add((0, lc));
        return pts;
    }

    /// <summary>Contornos (raio, altura) da porca ER e do corpo BT40, iguais a <c>SceneMeshes.BtHolder</c>.</summary>
    internal static (List<(double R, double Z)> Nut, List<(double R, double Z)> Body, double ZFlange, double FlangeR, double Ln) BtOutline(
        double zb, double nutR, double holderLen, double toolR)
    {
        double ln = Math.Min(holderLen * 0.45, Math.Clamp(nutR * 1.3, 12, 42));
        ln = Math.Clamp(ln, Math.Min(10, holderLen), holderLen);
        double rn = Math.Min(nutR, Math.Max(toolR + 1.5, nutR * 0.64));
        double bodyR = nutR * 0.88, flangeR = Math.Max(SceneMeshes.BtFlangeRadius, nutR * 1.15);
        double neckTop = Math.Max(bodyR, Math.Min(flangeR * 0.78, bodyR * 1.55));
        double zF = zb + Math.Max(holderLen, ln + 4), tf = SceneMeshes.BtFlangeThickness, gauge = Math.Min(SceneMeshes.BtGaugeRadius, flangeR * 0.72);
        double zTop = zF + tf + SceneMeshes.BtTaperLength, rTaper = gauge - SceneMeshes.BtTaperLength * 7 / 48;
        double rStud = Math.Max(3, Math.Min(6.5, rTaper * 0.6)), rKnob = rStud * 1.3, stud = SceneMeshes.BtStudLength;
        List<(double, double)> nut = [(0, zb), (rn, zb), (nutR, zb + ln * 0.38), (nutR, zb + ln), (0, zb + ln)];
        List<(double, double)> body =
        [
            (0, zb + ln), (bodyR, zb + ln), (neckTop, zF), (flangeR, zF), (flangeR, zF + tf * 0.3), (flangeR - Math.Min(1.8, flangeR * 0.06), zF + tf * 0.42),
            (flangeR, zF + tf * 0.54), (flangeR, zF + tf), (gauge, zF + tf), (rTaper, zTop), (rStud, zTop), (rStud, zTop + stud * 0.6),
            (rKnob, zTop + stud * 0.6), (rKnob, zTop + stud), (0, zTop + stud),
        ];
        return (nut, body, zF, flangeR, ln);
    }

    /// <summary>Meio contorno de revolução espelhado no eixo: polígono fechado (direita de baixo para cima, esquerda de volta).</summary>
    private static List<(double X, double Y)> Revolved(List<(double R, double Z)> half) =>
        [.. half.Select(p => (p.R, p.Z)), .. Enumerable.Reverse(half).Select(p => (-p.R, p.Z))];

    // ───────────────────────── Torno ─────────────────────────

    private static ToolSketch LatheSketch(SetupTool t)
    {
        ToolKind kind = t.Kind;
        LatheToolShape shape = LatheToolShape.Of(t);
        bool inner = LatheToolShape.IsInternal(kind);
        bool parting = kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace;
        bool thread = kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal;
        double crop = parting ? PartingCrop : LatheCrop;

        // Tela: X = Z da máquina, Y = X da máquina. O cabo externo corre em X (radial) e a barra interna em Z (axial):
        // os dois são cortados no recorte, com a mesma medida do web.
        static List<(double X, double Y)> Map(IEnumerable<(double X, double Z)> pts) => [.. pts.Select(p => (p.Z, p.X))];
        List<(double X, double Z)> Crop(IEnumerable<(double X, double Z)> pts) => inner
            ? [.. pts.Select(p => (p.X, Math.Min(p.Z, crop)))]
            : [.. pts.Select(p => (Math.Min(p.X, crop), p.Z))];

        var shapes = new List<Shape> { new(Role.Part, Map(PartOutline(t, kind, inner))) };
        foreach (LatheToolShape.HolderPart h in shape.Holders)
        {
            shapes.Add(new Shape(Role.Holder, Map(Crop(h.Polygon))));
        }

        if (!parting)
        {
            shapes.Add(new Shape(Role.Shim, Map(shape.Shim)));
        }

        shapes.Add(new Shape(Role.Insert, Map(shape.Insert)));
        if (shape.Pin is { } pin)
        {
            shapes.Add(new Shape(Role.Screw, Circle((pin.Z, pin.X), 1.2)));
        }

        string caption;
        InsertIso? iso = InsertIso.Parse(t.IsoCode);
        double? kappa = InsertIso.HolderApproach(t.HolderCode);
        if (kind == ToolKind.PartFace)
        {
            caption = "Bedame de face: lâmina paralela ao eixo, dentro do canal na face";
        }
        else if (parting)
        {
            caption = inner ? "Bedame interno na barra" : "Bedame: lâmina com inserto, dentro do canal";
        }
        else if (thread)
        {
            caption = inner ? "Rosca interna: pastilha 60° na barra" : "Rosca: pastilha triangular 60° deitada no suporte";
        }
        else if (iso is not null)
        {
            string holder = kappa is { } k ? " · suporte κ " + k.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR")) + "°" : " · suporte não informado";
            caption = (inner ? "Barra · pastilha " : "Pastilha ") + iso.Code + " " + iso.ShapeName + holder;
        }
        else
        {
            caption = inner ? "Barra interna com pastilha 80°" : "Desbaste: pastilha rômbica 80° presa por grampo";
        }

        string legend;
        bool radius = t.CornerRadius > 0;
        string r = radius ? " · R " + Format(t.CornerRadius) : "";
        if (kind == ToolKind.PartFace)
        {
            legend = radius ? "ponta teórica (maior Ø) · L " + Format(t.InsertWidth) + r : "ponta (aresta de maior Ø) · largura L " + Format(t.InsertWidth);
        }
        else if (parting)
        {
            legend = radius ? "ponta teórica (lado da placa) · L " + Format(t.InsertWidth) + r : "ponta (canto do lado da placa) · largura L " + Format(t.InsertWidth);
        }
        else if (thread)
        {
            legend = "ponta da rosca · perfil 60°";
        }
        else
        {
            legend = radius ? "ponta · raio R " + Format(t.CornerRadius)
                : iso?.NoseRadius is { } nose ? "ponta · raio vazio (0,4 na simulação; código ISO: R " + Format(nose) + ")"
                : "ponta · raio vazio (0,4 na simulação)";
        }

        var dims = new List<Dimension>();
        if (parting)
        {
            double w = Math.Max(0.5, t.InsertWidth);
            dims.Add(kind == ToolKind.PartFace
                ? new Dimension(4, 0, 4, inner ? w : -w, "L " + Format(t.InsertWidth))
                : new Dimension(0, inner ? 4 : -4, w, inner ? 4 : -4, "L " + Format(t.InsertWidth)));
        }

        return new ToolSketch(shapes, dims, caption, legend, true);
    }

    /// <summary>Peça (material em corte) em volta da ponta, no plano (X, Z) da máquina, como no web.</summary>
    private static List<(double X, double Z)> PartOutline(SetupTool t, ToolKind kind, bool inner)
    {
        double w = Math.Max(0.5, t.InsertWidth);
        double radius = kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace ? LatheToolShape.PartingRadius(t) : 0;
        List<(double X, double Z)> part;
        if (kind == ToolKind.PartFace)
        {
            // Frente em Z = 0, de X 0 a −w; a ponta fica no fundo do canal, 6 mm abaixo da face (não espelha)
            IEnumerable<(double X, double Z)> front = LatheToolShape.RoundedFront(w, radius).Select(p => (-p.Z, p.X));
            return [(-20, -14), (20, -14), (20, 6), (0, 6), .. front, (-w, 6), (-20, 6)];
        }

        if (kind is ToolKind.PartExternal or ToolKind.PartInternal)
        {
            var front = LatheToolShape.RoundedFront(w, radius);
            part = [(-10, -24), (7, -24), (7, 0), .. front, (7, w), (7, 24), (-10, 24)];
        }
        else if (kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal)
        {
            part = [(-10, -24), .. ThreadSurface(-24, 24, 4, 2.4), (-10, 24)];
        }
        else
        {
            part = [(-10, -24), (2.5, -24), (2.5, -2.2), (0, 0), (0, 24), (-10, 24)];
        }

        return inner ? [.. part.Select(p => (-p.X, p.Z))] : part;
    }

    /// <summary>Superfície da rosca na peça: fundo (X = 0) em Z = k·passo, flancos a 60° e crista plana.</summary>
    private static IEnumerable<(double X, double Z)> ThreadSurface(double z0, double z1, double pitch, double depth)
    {
        double run = depth / Math.Tan(60 * Math.PI / 180);
        for (int k = (int)Math.Floor(z0 / pitch) - 1; k * pitch <= z1 + pitch; k++)
        {
            double z = k * pitch;
            foreach ((double X, double Z) p in new[] { (0.0, z - 0.05), (0.0, z + 0.05), (depth, z + 0.05 + run), (depth, z + pitch - 0.05 - run) })
            {
                if (p.Z >= z0 && p.Z <= z1)
                {
                    yield return p;
                }
            }
        }
    }

    private static List<(double X, double Y)> Circle((double X, double Y) c, double r) =>
        [.. Enumerable.Range(0, 16).Select(i => (c.X + r * Math.Cos(i * Math.PI / 8), c.Y + r * Math.Sin(i * Math.PI / 8)))];
}
