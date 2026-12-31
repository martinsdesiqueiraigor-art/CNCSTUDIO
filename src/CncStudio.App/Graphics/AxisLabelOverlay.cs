using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.App.Modules;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Graphics;

/// <summary>Lote B2: rótulos presos a pontos do 3D (linha de giro do 4º eixo); acompanham a câmera e não saem da vista.</summary>
public sealed class AxisLabelOverlay : Control
{
    private readonly GlSceneView _scene;
    private IReadOnlyList<(Point3 At, string Text)> _labels = [];

    public AxisLabelOverlay(GlSceneView scene)
    {
        _scene = scene;
        IsHitTestVisible = false;
        scene.CameraChanged += (_, _) => InvalidateVisual();
    }

    public void Show(IReadOnlyList<(Point3 At, string Text)> labels)
    {
        _labels = labels;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        foreach ((Point3 at, string label) in _scene.IsVisible ? _labels : [])
        {
            if (_scene.ToScreen(at) is not { } p)
            {
                continue;
            }

            var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), 12, CamColors.AccentTextBrush);
            double x = Math.Clamp(p.X - (text.Width / 2), 6, Math.Max(6, Bounds.Width - text.Width - 6)), y = Math.Clamp(p.Y - 24, 40, Math.Max(40, Bounds.Height - 60));
            context.DrawRectangle(new SolidColorBrush(Color.Parse(CamColors.Chrome), 0.85), null, new Rect(x - 5, y - 1, text.Width + 10, text.Height + 2), 4, 4);
            context.DrawText(text, new Point(x, y));
        }
    }
}
