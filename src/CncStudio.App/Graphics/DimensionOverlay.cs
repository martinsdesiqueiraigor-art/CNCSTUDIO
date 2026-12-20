using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Media;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Graphics;

/// <summary>
/// DESK-3D-01 S5: cotas do bruto (Ø e comprimento no torno; X, Y e Z na fresa) por cima do 3D, como o botão
/// Cotas do web (WEB-FERR-DESENHO-01). As medidas vêm do mesmo <c>StockDimensions</c> do web; aqui só o desenho:
/// linhas de chamada, linha de cota com setas e o texto num balão, projetados pela câmera da <see cref="GlSceneView"/>.
/// </summary>
public sealed class DimensionOverlay : Avalonia.Controls.Control
{
    private sealed record Dimension(Point3 A, Point3 B, Point3 Offset, string Text);

    private static readonly IPen LinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x8d, 0xbb, 0xd0)), 1);
    private static readonly IBrush LabelBack = new SolidColorBrush(Color.FromArgb(0xD1, 0x0d, 0x16, 0x1f));
    private static readonly IPen LabelBorder = new Pen(new SolidColorBrush(Color.FromRgb(0x3f, 0x5d, 0x78)), 1);
    private static readonly IBrush LabelText = new SolidColorBrush(Color.FromRgb(0xcf, 0xe6, 0xf5));
    private static readonly Typeface LabelFace = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

    private List<Dimension> _dimensions = [];
    private GlSceneView? _scene;

    public DimensionOverlay()
    {
        IsHitTestVisible = false;
    }

    /// <summary>Vista 3D de onde vem a câmera.</summary>
    public GlSceneView? Scene
    {
        get => _scene;
        set
        {
            if (_scene is not null)
            {
                _scene.CameraChanged -= OnCameraChanged;
            }

            _scene = value;
            if (value is not null)
            {
                value.CameraChanged += OnCameraChanged;
            }

            InvalidateVisual();
        }
    }

    /// <summary>True quando há cota para mostrar (o botão Cotas só aparece assim).</summary>
    public bool HasDimensions => _dimensions.Count > 0;

    /// <summary>JSON do <c>StockDimensions.For</c> (vazio = sem cota).</summary>
    public void SetJson(string json)
    {
        var list = new List<Dimension>();
        if (!string.IsNullOrWhiteSpace(json))
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            foreach (JsonElement d in doc.RootElement.EnumerateArray())
            {
                list.Add(new Dimension(P(d.GetProperty("a")), P(d.GetProperty("b")), P(d.GetProperty("o")), d.GetProperty("text").GetString() ?? ""));
            }
        }

        _dimensions = list;
        InvalidateVisual();
    }

    private static Point3 P(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble());

    private void OnCameraChanged(object? sender, EventArgs e) => InvalidateVisual();

    private static Point3 Add(Point3 a, Point3 b, double k = 1) => new(a.X + b.X * k, a.Y + b.Y * k, a.Z + b.Z * k);

    private static double Length(Point3 a, Point3 b) => Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2) + Math.Pow(b.Z - a.Z, 2));

    private static Point3 Unit(Point3 v)
    {
        double l = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return l < 1e-12 ? v : new Point3(v.X / l, v.Y / l, v.Z / l);
    }

    public override void Render(DrawingContext context)
    {
        if (_scene is not { IsVisible: true } scene || _dimensions.Count == 0)
        {
            return;
        }

        double span = Math.Max(1, _dimensions.Max(d => Length(d.A, d.B)));
        void Line(Point3 p, Point3 q)
        {
            if (scene.ToScreen(p) is { } a && scene.ToScreen(q) is { } b)
            {
                context.DrawLine(LinePen, a, b);
            }
        }

        foreach (Dimension d in _dimensions)
        {
            // Mesmo desenho do web: chamadas de 12% a 115% do deslocamento, linha de cota e setas de 3% do maior lado
            Point3 a1 = Add(d.A, d.Offset), b1 = Add(d.B, d.Offset);
            Point3 dir = Unit(new Point3(b1.X - a1.X, b1.Y - a1.Y, b1.Z - a1.Z)), outward = Unit(d.Offset);
            double s = span * 0.03;
            Line(Add(d.A, d.Offset, 0.12), Add(d.A, d.Offset, 1.15));
            Line(Add(d.B, d.Offset, 0.12), Add(d.B, d.Offset, 1.15));
            Line(a1, b1);
            foreach ((Point3 end, double sign) in new[] { (a1, 1.0), (b1, -1.0) })
            {
                Point3 tip = Add(end, dir, sign * s);
                Line(end, Add(tip, outward, s * 0.4));
                Line(end, Add(tip, outward, -s * 0.4));
            }

            if (scene.ToScreen(new Point3((a1.X + b1.X) / 2, (a1.Y + b1.Y) / 2, (a1.Z + b1.Z) / 2)) is { } mid)
            {
                var text = new FormattedText(d.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, LabelFace, 12, LabelText);
                var box = new Rect(mid.X - text.Width / 2 - 5, mid.Y - text.Height / 2 - 1, text.Width + 10, text.Height + 2);
                context.DrawRectangle(LabelBack, LabelBorder, box, 4, 4);
                context.DrawText(text, new Point(box.X + 5, box.Y + 1));
            }
        }
    }
}
