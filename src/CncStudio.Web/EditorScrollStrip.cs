using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace CncStudio.Web;

/// <summary>
/// CODE-EDITAR-01: rolagem larga à direita do código (celular). Faixa de 30 px com a alça arrastável e as
/// marcas coloridas das trocas de ferramenta (mesmas cores do 3D). Arrastar ou tocar leva a qualquer ponto.
/// Trabalha em frações (0 a 1) da altura total do texto; quem usa converte para o deslocamento do editor.
/// </summary>
internal sealed class EditorScrollStrip : Control
{
    private const double MinThumb = 40;

    private double _top;      // início da parte visível (fração)
    private double _size = 1; // tamanho da parte visível (fração)
    private IReadOnlyList<(double At, Color Color)> _marks = [];
    private double? _grab;    // onde a alça foi pega (fração dentro dela)

    /// <summary>Pedido de rolagem: nova fração do topo da parte visível.</summary>
    public event Action<double>? ScrollRequested;

    public EditorScrollStrip()
    {
        Width = 30;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>Parte visível do texto (frações do total).</summary>
    public void SetViewport(double top, double size)
    {
        _top = Math.Clamp(top, 0, 1);
        _size = Math.Clamp(size, 0, 1);
        InvalidateVisual();
    }

    /// <summary>Marcas das trocas de ferramenta: posição (fração) e cor.</summary>
    public void SetMarks(IReadOnlyList<(double At, Color Color)> marks)
    {
        _marks = marks;
        InvalidateVisual();
    }

    private (double Y, double H) Thumb()
    {
        double h = Bounds.Height;
        double th = Math.Min(h, Math.Max(MinThumb, _size * h));
        double y = _size >= 1 ? 0 : _top / Math.Max(1e-9, 1 - _size) * (h - th);
        return (Math.Clamp(y, 0, Math.Max(0, h - th)), th);
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        context.FillRectangle(new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x90, 0xA0)), new Rect(0, 0, w, h));
        context.FillRectangle(new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x90, 0xA0)), new Rect(w / 2 - 1, 0, 2, h));
        foreach ((double at, Color color) in _marks)
        {
            double y = Math.Clamp(at, 0, 1) * (h - 3);
            context.FillRectangle(new SolidColorBrush(color), new Rect(3, y, w - 6, 3));
        }

        (double ty, double th) = Thumb();
        var thumb = new Rect(5, ty + 1, w - 10, th - 2);
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xD0, 0xF0, 0x88, 0x3E)), null, thumb, 6, 6);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        double y = e.GetPosition(this).Y;
        (double ty, double th) = Thumb();
        // Na alça: arrasta de onde pegou; fora dela: a alça pula para o toque (centrada)
        _grab = y >= ty && y <= ty + th ? y - ty : th / 2;
        e.Pointer.Capture(this);
        MoveTo(y);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_grab is not null)
        {
            MoveTo(e.GetPosition(this).Y);
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _grab = null;
        e.Pointer.Capture(null);
    }

    private void MoveTo(double y)
    {
        (_, double th) = Thumb();
        double free = Math.Max(1, Bounds.Height - th);
        double f = Math.Clamp((y - (_grab ?? 0)) / free, 0, 1);
        ScrollRequested?.Invoke(f * Math.Max(0, 1 - _size));
    }
}
