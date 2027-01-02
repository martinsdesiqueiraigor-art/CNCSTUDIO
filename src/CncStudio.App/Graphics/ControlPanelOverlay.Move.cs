using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace CncStudio.App.Graphics;

/// <summary>
/// CODE-TELA-01: o painel arrasta pelo título e aumenta pelo canto de baixo à direita, com o texto na mesma proporção. Nunca sai do
/// gráfico: se a janela encolhe, ele recua, mas o lugar escolhido fica guardado. Dois cliques no título voltam ao lugar e tamanho de fábrica.
/// </summary>
public sealed partial class ControlPanelOverlay
{
    internal const double BaseWidth = 270, MinScale = 0.8, MaxScale = 2.5, Edge = 10;

    private readonly LayoutTransformControl _zoom = new();
    private readonly Border _grip = new()
    {
        Width = 20, Height = 20, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
        Cursor = new Cursor(StandardCursorType.BottomRightCorner),
        Child = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M17,6 L6,17 M17,11 L11,17 M17,15 L15,17"), Stroke = Blue, StrokeThickness = 1.4, IsHitTestVisible = false,
        },
    };

    private Point? _place;
    private Point _corner;
    private double _scale = 1;
    private double _defaultTop = Edge;
    private (Point Pointer, Point Corner, double Scale, bool Resize)? _drag;

    /// <summary>O usuário mudou o lugar ou o tamanho (null = lugar de fábrica), para a janela guardar.</summary>
    public event Action<Point?, double>? PlaceChanged;

    /// <summary>Altura do lugar de fábrica: desce quando a barra do gráfico não cabe ao lado.</summary>
    public double DefaultTop
    {
        get => _defaultTop;
        set
        {
            _defaultTop = value;
            Arrange();
        }
    }

    /// <summary>Foi tirado do lugar de fábrica?</summary>
    public bool IsPlaced => _place is not null;

    /// <summary>Largura que o painel ocupa agora.</summary>
    public double PlacedWidth => BaseWidth * _scale;

    private Control WithGrip(Control content, Control head)
    {
        _zoom.Child = content;
        head.Cursor = new Cursor(StandardCursorType.SizeAll);
        ToolTip.SetTip(head, "Arraste para mover. Dois cliques voltam ao lugar e tamanho de antes.");
        ToolTip.SetTip(_grip, "Arraste para aumentar ou diminuir");
        head.PointerPressed += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _drag = null;
                Place(null, 1);
                PlaceChanged?.Invoke(null, 1);
                e.Handled = true;
                return;
            }

            Begin(e, head, resize: false);
        };
        _grip.PointerPressed += (_, e) => Begin(e, _grip, resize: true);
        foreach (Control c in new[] { head, _grip })
        {
            c.PointerMoved += (_, e) => Drag(e);
            c.PointerReleased += (_, e) => End(e.Pointer);
            c.PointerCaptureLost += (_, _) => End(null);
        }

        return new Panel { Children = { _zoom, _grip } };
    }

    /// <summary>Põe o painel no lugar e tamanho guardados (null = de fábrica), sem avisar a janela.</summary>
    public void Place(Point? place, double scale)
    {
        _place = place is { } p && double.IsFinite(p.X) && double.IsFinite(p.Y) ? p : null;
        _scale = double.IsFinite(scale) ? Math.Clamp(scale, MinScale, MaxScale) : 1;
        Arrange();
    }

    private void Begin(PointerPressedEventArgs e, Control from, bool resize)
    {
        if (this.GetVisualParent() is not Visual area || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _drag = (e.GetPosition(area), _corner, _scale, resize);
        e.Pointer.Capture(from);
        e.Handled = true;
    }

    private void Drag(PointerEventArgs e)
    {
        if (_drag is not { } d || this.GetVisualParent() is not Visual area)
        {
            return;
        }

        Vector moved = e.GetPosition(area) - d.Pointer;
        if (d.Resize)
        {
            // o maior dos dois lados manda; encostou na borda, o painel recua para continuar crescendo (Arrange)
            double width = BaseWidth * d.Scale, height = Math.Max(1, Bounds.Height / _scale * d.Scale);
            double grow = Math.Max((width + moved.X) / width, (height + moved.Y) / height);
            double fit = Math.Min(area.Bounds.Width / BaseWidth, area.Bounds.Height / (height / d.Scale));
            _scale = Math.Clamp(Math.Min(d.Scale * grow, fit), MinScale, MaxScale);
            _place = d.Corner;
        }
        else
        {
            _place = Inside(d.Corner + moved, area.Bounds.Size);
        }

        Arrange();
        e.Handled = true;
    }

    private void End(IPointer? pointer)
    {
        if (_drag is null)
        {
            return;
        }

        _drag = null;
        pointer?.Capture(null);
        _place = _corner;
        PlaceChanged?.Invoke(_place, _scale);
    }

    private Point Inside(Point p, Size area) => new(
        Math.Clamp(p.X, 0, Math.Max(0, area.Width - Bounds.Width)),
        Math.Clamp(p.Y, 0, Math.Max(0, area.Height - Bounds.Height)));

    private void Arrange()
    {
        Width = BaseWidth * _scale;
        _zoom.LayoutTransform = _scale == 1 ? null : new ScaleTransform(_scale, _scale);
        Point p = _place ?? new Point(Edge, _defaultTop);
        if (this.GetVisualParent() is Visual { Bounds: { Width: > 0, Height: > 0 } area } && Bounds.Width > 0)
        {
            p = Inside(p, area.Size);
        }

        _corner = p;
        Canvas.SetLeft(this, p.X);
        Canvas.SetTop(this, p.Y);
    }

    private Control? _area;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _area = this.GetVisualParent() as Control;
        if (_area is not null)
        {
            _area.SizeChanged += OnAreaSize;
        }

        SizeChanged += OnAreaSize;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_area is not null)
        {
            _area.SizeChanged -= OnAreaSize;
        }

        SizeChanged -= OnAreaSize;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnAreaSize(object? sender, SizeChangedEventArgs e) => Arrange();
}
