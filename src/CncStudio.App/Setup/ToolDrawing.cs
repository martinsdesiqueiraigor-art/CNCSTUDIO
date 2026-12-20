using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;

namespace CncStudio.App.Setup;

/// <summary>
/// SETUP-DESK-01 S4: desenho técnico da ferramenta escolhida (<see cref="ToolSketch"/> do Core, em mm, Y para cima), com legenda,
/// cotas ("?" quando a medida está vazia) e a conferência da geometria embaixo. Ilustração: não é geometria de colisão.
/// </summary>
public sealed class ToolDrawing : Control
{
    public SetupTool? Tool { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Problema da ferramenta (mesma regra do Salvar); null = geometria OK.</summary>
    public string? Problem { get; set; }

    public void Refresh() => InvalidateVisual();

    public override void Render(DrawingContext dc)
    {
        bool light = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
        IBrush Res(string key, string fallback) => this.TryFindResource(key, ActualThemeVariant, out object? v) && v is IBrush b ? b : Brush.Parse(fallback);
        IBrush primary = Res("TextPrimary", light ? "#1B2430" : "#E6EDF3");
        IBrush secondary = Res("TextSecondary", light ? "#4A5668" : "#AEB8C4");
        IBrush card = Res("CardBackground", light ? "#FFFFFF" : "#1C2330");
        IBrush border = Res("SubtleBorder", light ? "#C9D1DC" : "#30363D");
        var box = new Rect(12, 12, Math.Max(0, Bounds.Width - 24), Math.Max(0, Bounds.Height - 24));
        if (box.Width < 60 || box.Height < 80)
        {
            return;
        }

        dc.DrawRectangle(card, new Pen(border, 1), box, 8, 8);
        FormattedText title = Text(Title, primary, 14, FontWeight.SemiBold, box.Width - 24);
        dc.DrawText(title, new Point(box.X + 12, box.Y + 10));
        if (Tool is not { } tool)
        {
            dc.DrawText(Text("Escolha o tipo da ferramenta para ver o desenho.", secondary, 12.5, FontWeight.Normal, box.Width - 24), new Point(box.X + 12, box.Y + 40));
            return;
        }

        ToolSketch sketch = ToolSketch.Of(tool);
        double top = box.Y + 14 + title.Height;
        if (sketch.Legend is { } legend)
        {
            FormattedText l = Text("● " + legend, Brush.Parse("#F0883E"), 12, FontWeight.Normal, box.Width - 24);
            dc.DrawText(l, new Point(box.X + 12, top));
            top += l.Height + 4;
        }

        // faixa de baixo: legenda do desenho e a conferência
        FormattedText caption = Text(sketch.Caption + " · ilustração", secondary, 11.5, FontWeight.Normal, box.Width - 24);
        (IBrush fg, IBrush bg) = CncStudio.App.Modules.UiKit.Status(Problem is null ? "ok" : "pending");
        FormattedText check = Text(Problem is null ? "✓ Geometria OK" : "! " + Problem, fg, 12.5, FontWeight.SemiBold, box.Width - 24);
        double checkTop = box.Bottom - check.Height - 12;
        dc.DrawRectangle(bg, null, new Rect(box.X + 1, checkTop - 6, box.Width - 2, box.Bottom - checkTop + 5), 0, 0);
        dc.DrawText(check, new Point(box.X + 12, checkTop));
        double captionTop = checkTop - caption.Height - 12;
        dc.DrawText(caption, new Point(box.X + 12 + Math.Max(0, (box.Width - 24 - caption.Width) / 2), captionTop));

        var area = new Rect(box.X + 40, top + 24, box.Width - 80, captionTop - top - 48);
        IEnumerable<(double X, double Y)> all = sketch.Shapes.SelectMany(s => s.Points)
            .Concat(sketch.Dimensions.SelectMany(d => new[] { (d.X1, d.Y1), (d.X2, d.Y2) }));
        var pts = all.Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).ToList();
        if (pts.Count == 0 || area.Width < 20 || area.Height < 20)
        {
            return;
        }

        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        double scale = Math.Min(area.Width / Math.Max(1e-6, maxX - minX), area.Height / Math.Max(1e-6, maxY - minY));
        double ox = area.X + (area.Width - (maxX - minX) * scale) / 2, oy = area.Y + (area.Height - (maxY - minY) * scale) / 2;
        Point P(double x, double y) => new(ox + (x - minX) * scale, oy + (maxY - y) * scale);

        foreach (ToolSketch.Shape shape in sketch.Shapes)
        {
            if (shape.Points.Count < 2)
            {
                continue;
            }

            (string fill, string stroke) = shape.Role switch
            {
                ToolSketch.Role.Part => (light ? "#C9D3DD" : "#2A3644", light ? "#7E8B99" : "#5D6B7A"),
                ToolSketch.Role.Insert => ("#E8B931", "#A9831A"),
                ToolSketch.Role.Shim => (light ? "#8D99A6" : "#56616E", light ? "#5D6B7A" : "#8B96A3"),
                ToolSketch.Role.Screw => (light ? "#5D6B7A" : "#2B333D", "#9CA8B5"),
                ToolSketch.Role.Cutter => ("#D9A441", "#9C7424"),
                ToolSketch.Role.Nut => (light ? "#A7B1BC" : "#6B7886", light ? "#6B7686" : "#A9B4C0"),
                ToolSketch.Role.Shank => (light ? "#D5DBE2" : "#8C99A6", light ? "#7E8B99" : "#C6D0DA"),
                _ => (light ? "#B9C3CE" : "#7D8A98", light ? "#6B7686" : "#B3C0CD"),
            };
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(P(shape.Points[0].X, shape.Points[0].Y), true);
                foreach ((double x, double y) in shape.Points.Skip(1))
                {
                    c.LineTo(P(x, y));
                }

                c.EndFigure(true);
            }

            var pen = new Pen(Brush.Parse(stroke), 1.2, shape.Dashed ? new DashStyle([5, 3], 0) : null);
            dc.DrawGeometry(new SolidColorBrush(Color.Parse(fill), shape.Dashed ? 0.35 : 1), pen, g);
        }

        // ponta programada (0, 0)
        dc.DrawEllipse(Brush.Parse("#F0883E"), null, P(0, 0), 3.5, 3.5);

        var dimPen = new Pen(secondary, 1);
        foreach (ToolSketch.Dimension d in sketch.Dimensions)
        {
            Point a = P(d.X1, d.Y1), b = P(d.X2, d.Y2);
            dc.DrawLine(dimPen, a, b);
            Vector dir = b - a;
            double len = Math.Max(1e-6, Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y));
            var n = new Vector(-dir.Y / len * 4, dir.X / len * 4);
            dc.DrawLine(dimPen, a - n, a + n);
            dc.DrawLine(dimPen, b - n, b + n);
            bool missing = d.Label.Contains('?', StringComparison.Ordinal);
            FormattedText t = Text(d.Label, missing ? Brush.Parse("#F0883E") : primary, 12, FontWeight.Medium, 200);
            var mid = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            var tag = new Rect(mid.X - t.Width / 2 - 5, mid.Y - t.Height / 2 - 2, t.Width + 10, t.Height + 4);
            dc.DrawRectangle(card, new Pen(missing ? Brush.Parse("#F0883E") : border, 1), tag, 3, 3);
            dc.DrawText(t, new Point(tag.X + 5, tag.Y + 2));
        }
    }

    private FormattedText Text(string text, IBrush brush, double size, FontWeight weight, double maxWidth) =>
        new(text, CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), size, brush) { MaxTextWidth = Math.Max(10, maxWidth) };
}
