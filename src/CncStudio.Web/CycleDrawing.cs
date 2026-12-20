using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CncStudio.Web;

/// <summary>
/// CODE-CICLOS-01 S3: desenho do ciclo na ajuda de programação (meia peça no plano ZX, face à direita).
/// Cada cota pertence a um ou mais campos; a do campo em foco acende em laranja e o resto fica apagado.
/// </summary>
internal sealed class CycleDrawing : Control
{
    private static readonly Color Dim = Color.FromRgb(0x8B, 0x94, 0x9E);
    private static readonly Color Lit = Color.FromRgb(0xF0, 0x88, 0x3E);
    private static readonly Color Path = Color.FromRgb(0x6C, 0xB6, 0xFF);
    private static readonly Color Profile = Color.FromRgb(0x7E, 0xE7, 0x87);
    private static readonly Color Spindle = Color.FromRgb(0xD2, 0xA8, 0xFF);

    private readonly string _code;
    private string _focus = "";

    public CycleDrawing(string code)
    {
        _code = code;
        Height = 185;
    }

    /// <summary>
    /// DESK-CICLOS-01: falso na gaveta do desktop (só o ciclo): some o que é do cabeçalho e do recuo
    /// (rotação, ferramenta, M8, recuo). O web continua com tudo.
    /// </summary>
    public bool ShowSetup { get; init; } = true;

    /// <summary>Campo em foco: a cota dele acende.</summary>
    public void Focus(string key)
    {
        _focus = key;
        InvalidateVisual();
    }

    // Geometria comum: peça de x=L a x=R (face), diâmetro externo em y=T, eixo em y=A
    private double W => Math.Max(240, Bounds.Width);

    private double L => 44;

    private double R => W * 0.72;

    private const double T = 50;

    private const double A = 135;

    public override void Render(DrawingContext dc)
    {
        // Eixo, placa e peça
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0x3B, 0x46, 0x58)), 1, new DashStyle([4, 4], 0)), new Point(8, A), new Point(W - 8, A));
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x18, 0x20, 0x2C)), new Pen(new SolidColorBrush(Color.FromRgb(0x53, 0x62, 0x78)), 1), new Rect(12, T - 14, L - 14, A - T + 14), 4, 4);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x2A, 0x31, 0x3C)), null, new Rect(L, T, R - L, A - T));

        // Rotação (placa) e ferramenta/aproximação
        Point start = new(W - 40, T - 26);
        Mark(dc, ["appX", "appZ"], start, "início");
        if (ShowSetup)
        {
            Arc(dc, ["speedMode", "speed", "maxRpm", "direction"], 26, (T + A) / 2, 34, "S · M3/M4");
            Tool(dc, ["tool", "comment"], new Point(start.X + 8, start.Y - 4));
            Mark(dc, ["retX", "retZ"], new Point(W - 14, 12), "recuo", small: true);
            Label(dc, ["coolant"], "M8", new Point(100, 2), 10.5);
        }

        switch (_code)
        {
            case "G71" or "G72" or "G73" or "G70":
                DrawProfileCycle(dc, start);
                break;
            case "G90":
                DrawTurn(dc, start, face: false);
                break;
            case "G94":
                DrawTurn(dc, start, face: true);
                break;
            case "G76" or "G92":
                DrawThread(dc, start);
                break;
            case "G75":
                DrawGroove(dc, start);
                break;
            case "G74":
                DrawFaceDrill(dc, start);
                break;
        }
    }

    // ───────────── Ciclos ─────────────

    private void DrawProfileCycle(DrawingContext dc, Point start)
    {
        // Perfil em degraus
        double z1 = L + (R - L) * 0.55, z2 = L + (R - L) * 0.25;
        double y1 = T + 48, y2 = T + 26;
        Point[] profile = [new(R, y1), new(z1, y1), new(z1, y2), new(z2, y2), new(z2, T), new(L, T)];
        bool on = Is("ns", "nf", "profile");
        Poly(dc, profile, on ? Lit : _code == "G70" ? Profile : Path, on ? 2.6 : 2);
        Text(dc, "perfil N…N", new Point(z1 - 10, y1 + 6), on ? Lit : Dim, 11);
        if (_code == "G70")
        {
            return;
        }

        // Sobremetal (U, W): perfil deslocado, tracejado
        bool fin = Is("finishX", "finishZ");
        var finPen = new Pen(new SolidColorBrush(fin ? Lit : Dim), fin ? 1.8 : 1, new DashStyle([3, 3], 0));
        for (int i = 0; i < profile.Length - 1; i++)
        {
            dc.DrawLine(finPen, profile[i] + new Point(0, -4), profile[i + 1] + new Point(4, -4));
        }

        Text(dc, "U · W", new Point(z2 + 6, T + 6), fin ? Lit : Dim, 10);

        if (_code == "G73")
        {
            bool rel = Is("reliefX", "reliefZ", "passes");
            for (int k = 1; k <= 2; k++)
            {
                var copy = profile.Select(p => p + new Point(10 * k, -9 * k)).ToArray();
                Poly(dc, copy, rel ? Lit : Dim, 1.2);
            }

            Text(dc, "afastamento U · W · R passes", new Point(L + 4, A + 30), rel ? Lit : Dim, 10.5);
        }
        else
        {
            // Passes de desbaste: horizontais (G71) ou verticais (G72)
            bool depth = Is("depth");
            var pen = new Pen(new SolidColorBrush(depth ? Lit : Dim), depth ? 1.8 : 1.2);
            if (_code == "G71")
            {
                for (double y = T + 8; y < y1; y += 12)
                {
                    dc.DrawLine(pen, new Point(R + 2, y), new Point(L + (R - L) * (y < y2 ? 0.27 : 0.57), y));
                }

                Dim2(dc, Is("depth"), new Point(R + 14, T + 8), new Point(R + 14, T + 20), "U");
            }
            else
            {
                for (double x = R - 8; x > z1; x -= 12)
                {
                    dc.DrawLine(pen, new Point(x, T - 2), new Point(x, y1 - 2));
                }

                Dim2(dc, Is("depth"), new Point(R - 8, T - 10), new Point(R - 20, T - 10), "W");
            }

            Label(dc, ["retract"], "R recuo", new Point(R + 6, y1 - 12), 10.5);
        }

        Label(dc, ["feed"], "F", new Point(z1 + 18, y1 - 16), 11);
    }

    private void DrawTurn(DrawingContext dc, Point start, bool face)
    {
        double xCut = T + 18, zEnd = L + (R - L) * 0.35;
        Point p1 = face ? new Point(R - 14, start.Y) : new Point(start.X, xCut);
        Point p2 = face ? new Point(R - 14, A - 30) : new Point(zEnd, xCut);
        Point p3 = face ? new Point(start.X, A - 30) : new Point(zEnd, start.Y);
        var pen = new Pen(new SolidColorBrush(Path), 1.6, new DashStyle([3, 3], 0));
        dc.DrawLine(pen, start, p1);
        Poly(dc, [p1, p2, p3], Is("feed") ? Lit : Path, 2);
        dc.DrawLine(pen, p3, start);
        if (face)
        {
            Dim2(dc, Is("z", "more"), new Point(R, A + 10), new Point(R - 14, A + 10), "Z");
            Dim2(dc, Is("x"), new Point(R + 24, A), new Point(R + 24, A - 30), "X Ø");
        }
        else
        {
            Dim2(dc, Is("x", "more"), new Point(zEnd + 30, A), new Point(zEnd + 30, xCut), "X Ø");
            Dim2(dc, Is("z"), new Point(zEnd, A + 12), new Point(R, A + 12), "Z");
        }

        Label(dc, ["taper"], "R conicidade", new Point(L + 6, A - 18), 10.5);
        Label(dc, ["feed"], "F", new Point((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2 - 16), 11);
    }

    private void DrawThread(DrawingContext dc, Point start)
    {
        double zEnd = L + (R - L) * 0.3, root = T + 12;
        // Filetes
        var teeth = new List<Point>();
        double pitch = 12;
        for (double x = R; x > zEnd; x -= pitch)
        {
            teeth.Add(new Point(x, T));
            teeth.Add(new Point(x - pitch / 2, root));
        }

        teeth.Add(new Point(zEnd, T));
        Poly(dc, [.. teeth], Is("angle", "finishPasses") ? Lit : Path, 1.6);
        Text(dc, "a 60°", new Point(zEnd + 30, root + 4), Is("angle") ? Lit : Dim, 10.5);

        // Altura do filete (k), 1º passe e corte mínimo
        Dim2(dc, Is("height"), new Point(R + 14, T), new Point(R + 14, root), "k");
        bool cuts = Is("firstCut", "minCut", "finish");
        var cutPen = new Pen(new SolidColorBrush(cuts ? Lit : Dim), cuts ? 1.8 : 1);
        dc.DrawLine(cutPen, new Point(R - 2, T + 4), new Point(zEnd, T + 4));
        dc.DrawLine(cutPen, new Point(R - 2, T + 7), new Point(zEnd, T + 7));
        Text(dc, _code == "G76" ? "Q 1º passe · mínimo · R acab." : "", new Point(L + 4, A + 30), cuts ? Lit : Dim, 10.5);

        // Raiz (X), fim (Z), passo, chanfro e conicidade
        Dim2(dc, Is("x", "more"), new Point(zEnd + 6, A), new Point(zEnd + 6, root), "X raiz Ø");
        Dim2(dc, Is("z"), new Point(zEnd, A + 12), new Point(R, A + 12), "Z fim");
        Dim2(dc, Is("pitch"), new Point(R - pitch, T - 8), new Point(R, T - 8), "F passo");
        Label(dc, ["chamfer"], "r chanfro", new Point(zEnd - 46, root - 2), 10.5);
        Label(dc, ["taper"], "R conic.", new Point(L + 6, A - 18), 10.5);
        dc.DrawLine(new Pen(new SolidColorBrush(Path), 1.2, new DashStyle([3, 3], 0)), start, new Point(R + 4, T - 4));
    }

    private void DrawGroove(DrawingContext dc, Point start)
    {
        double z1 = L + (R - L) * 0.62, z2 = L + (R - L) * 0.42, bottom = T + 40;
        var fill = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x15));
        dc.DrawRectangle(fill, null, new Rect(z2, T, z1 - z2, bottom - T));
        bool peck = Is("peck", "peckRetract");
        var pen = new Pen(new SolidColorBrush(peck ? Lit : Path), peck ? 2 : 1.4);
        for (double y = T + 10; y <= bottom; y += 10)
        {
            dc.DrawLine(pen, new Point(z1 - 3, y - 10), new Point(z1 - 3, y));
            dc.DrawLine(new Pen(new SolidColorBrush(Dim), 1), new Point(z1 - 6, y), new Point(z1 - 6, y - 3));
        }

        Text(dc, "P bicada · R recuo", new Point(z1 + 8, T + 14), peck ? Lit : Dim, 10.5);
        Dim2(dc, Is("x"), new Point(z2 - 10, A), new Point(z2 - 10, bottom), "X fundo Ø");
        Dim2(dc, Is("z", "shift"), new Point(z1, T - 10), new Point(z2, T - 10), "Z · Q desloc.");
        Label(dc, ["feed"], "F", new Point(z1 + 8, bottom - 14), 11);
        dc.DrawLine(new Pen(new SolidColorBrush(Path), 1.2, new DashStyle([3, 3], 0)), start, new Point(z1, T - 2));
    }

    private void DrawFaceDrill(DrawingContext dc, Point start)
    {
        double depth = R - (R - L) * 0.4, hole = A - 16;
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x15)), null, new Rect(depth, hole, R - depth, A - hole));
        bool peck = Is("peck", "peckRetract");
        var pen = new Pen(new SolidColorBrush(peck ? Lit : Path), peck ? 2 : 1.4);
        for (double x = R - 12; x >= depth; x -= 12)
        {
            dc.DrawLine(pen, new Point(x + 12, A - 3), new Point(x, A - 3));
        }

        Text(dc, "Q bicada · R recuo", new Point(depth, hole - 16), peck ? Lit : Dim, 10.5);
        Dim2(dc, Is("z"), new Point(depth, A + 12), new Point(R, A + 12), "Z fundo");
        Label(dc, ["x", "shift"], "X · P desloc. (canal de face)", new Point(L + 4, A + 30), 10.5);
        Label(dc, ["feed"], "F", new Point(depth + 6, A - 30), 11);
        dc.DrawLine(new Pen(new SolidColorBrush(Path), 1.2, new DashStyle([3, 3], 0)), start, new Point(R + 6, A - 3));
    }

    // ───────────── Peças do desenho ─────────────

    private bool Is(params string[] keys) => keys.Contains(_focus);

    private void Arc(DrawingContext dc, string[] keys, double cx, double cy, double h, string text)
    {
        bool on = Is(keys);
        var color = on ? Lit : Spindle;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(cx, cy - h), false);
            ctx.ArcTo(new Point(cx, cy + h), new Size(12, h), 0, false, SweepDirection.Clockwise);
        }

        dc.DrawGeometry(null, new Pen(new SolidColorBrush(color) { Opacity = on ? 1 : 0.5 }, on ? 2.4 : 1.6), geo);
        Text(dc, text, new Point(18, 2), on ? Lit : Spindle, 10.5, on ? 1 : 0.6);
    }

    private void Mark(DrawingContext dc, string[] keys, Point at, string text, bool small = false)
    {
        bool on = Is(keys);
        dc.DrawEllipse(new SolidColorBrush(on ? Lit : Path) { Opacity = on ? 1 : 0.7 }, null, at, small ? 3.5 : 5, small ? 3.5 : 5);
        Text(dc, text, small ? new Point(at.X - 40, at.Y - 7) : new Point(at.X - 20, at.Y + 6), on ? Lit : Dim, small ? 9.5 : 10.5);
    }

    private void Tool(DrawingContext dc, string[] keys, Point tip)
    {
        bool on = Is(keys);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(tip, true);
            ctx.LineTo(tip + new Point(14, -8));
            ctx.LineTo(tip + new Point(16, 2));
            ctx.EndFigure(true);
        }

        dc.DrawGeometry(new SolidColorBrush(on ? Lit : Dim) { Opacity = on ? 1 : 0.6 }, null, geo);
    }

    private void Label(DrawingContext dc, string[] keys, string text, Point at, double size)
    {
        bool on = Is(keys);
        Text(dc, text, at, on ? Lit : Dim, size, on ? 1 : 0.75);
    }

    /// <summary>Cota entre dois pontos, com o texto no meio.</summary>
    private void Dim2(DrawingContext dc, bool on, Point a, Point b, string text)
    {
        var pen = new Pen(new SolidColorBrush(on ? Lit : Dim) { Opacity = on ? 1 : 0.7 }, on ? 2 : 1);
        dc.DrawLine(pen, a, b);
        Vector d = b - a;
        double len = Math.Max(1e-6, Math.Sqrt(d.X * d.X + d.Y * d.Y));
        var n = new Vector(-d.Y / len * 4, d.X / len * 4);
        dc.DrawLine(pen, a - n, a + n);
        dc.DrawLine(pen, b - n, b + n);
        Point mid = new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        bool vertical = Math.Abs(d.Y) > Math.Abs(d.X);
        Text(dc, text, vertical ? new Point(mid.X + 5, mid.Y - 7) : new Point(mid.X - 10, mid.Y < T ? mid.Y - 16 : mid.Y + 3), on ? Lit : Dim, on ? 11.5 : 10.5, 1, on);
    }

    private static void Poly(DrawingContext dc, Point[] points, Color color, double width)
    {
        var pen = new Pen(new SolidColorBrush(color), width);
        for (int i = 0; i < points.Length - 1; i++)
        {
            dc.DrawLine(pen, points[i], points[i + 1]);
        }
    }

    private static void Text(DrawingContext dc, string text, Point at, Color color, double size, double opacity = 1, bool bold = false)
    {
        if (text.Length == 0)
        {
            return;
        }

        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size,
            new SolidColorBrush(color) { Opacity = opacity });
        dc.DrawText(ft, at);
    }
}
