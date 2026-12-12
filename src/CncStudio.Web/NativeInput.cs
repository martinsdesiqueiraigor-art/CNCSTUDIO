using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CncStudio.Web;

/// <summary>
/// No celular o teclado virtual não escreve nos campos desenhados pelo Avalonia (igual ao editor, que usa o
/// editor nativo). Aqui o campo não recebe foco: o toque põe um campo nativo exatamente em cima dele, com o
/// mesmo visual, e cada letra digitada vai para o campo (a prévia acompanha).
/// </summary>
public static class NativeInput
{
    /// <summary>Ligado pelo MainView quando a tela é de toque.</summary>
    public static bool Enabled { get; set; }

    private static TextBox? _active;
    private static Rect _placed;

    /// <summary>Liga o campo nativo ao TextBox. onTap roda ao tocar; onDone ao sair (enter = tocou Enter).</summary>
    public static void Attach(TextBox box, bool number = false, Action? onTap = null, Action<bool>? onDone = null)
    {
        if (!Enabled)
        {
            return;
        }

        box.Focusable = false;
        Point? down = null;
        box.AddHandler(InputElement.PointerPressedEvent, (_, e) => down = e.GetPosition(box), RoutingStrategies.Tunnel, true);
        box.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            // Rolagem que termina no campo não abre (o dedo andou)
            if (down is not { } d || Point.Distance(d, e.GetPosition(box)) > 12)
            {
                return;
            }

            down = null;
            onTap?.Invoke();
            Open(box, number, onDone);
        }, RoutingStrategies.Tunnel, true);
    }

    /// <summary>Abre o campo nativo em cima do TextBox (celular) ou dá foco a ele (PC).</summary>
    public static void Focus(TextBox box, bool number = false, Action<bool>? onDone = null)
    {
        if (!Enabled)
        {
            box.Focus();
            box.SelectAll();
            return;
        }

        // O campo acabou de aparecer: espera ele ter lugar na tela
        Dispatcher.UIThread.Post(() => Open(box, number, onDone), DispatcherPriority.Loaded);
    }

    private static void Open(TextBox box, bool number, Action<bool>? onDone)
    {
        if (TopLevel.GetTopLevel(box) is not { } top || BoundsIn(box, top) is not { } rect)
        {
            return;
        }

        Close();
        _active = box;
        _placed = rect;
        box.LayoutUpdated += Follow;
        top.SizeChanged += KeyboardResized;
        try
        {
            WebInterop.OpenInlineField(rect.X, rect.Y, rect.Width, rect.Height, box.Text ?? "", number ? "number" : "text", box.FontSize,
                value => Dispatcher.UIThread.Post(() => box.Text = value),
                (value, enter) => Dispatcher.UIThread.Post(() =>
                {
                    box.Text = value;
                    Detach(box, top);
                    onDone?.Invoke(enter);
                }));
        }
        catch
        {
            Detach(box, top);
        }
    }

    /// <summary>Fecha o campo nativo aberto (ex.: a folha fechou).</summary>
    public static void Close()
    {
        if (_active is not null)
        {
            try
            {
                WebInterop.CloseInlineField();
            }
            catch
            {
                // nada aberto
            }
        }
    }

    private static void Detach(TextBox box, TopLevel top)
    {
        box.LayoutUpdated -= Follow;
        top.SizeChanged -= KeyboardResized;
        if (_active == box)
        {
            _active = null;
        }
    }

    private static Rect? BoundsIn(TextBox box, TopLevel top) =>
        box.IsEffectivelyVisible && box.TranslatePoint(default, top) is { } p ? new Rect(p, box.Bounds.Size) : null;

    /// <summary>A tela mexeu (rolagem, teclado): o campo nativo acompanha; se o campo sumiu, fecha.</summary>
    private static void Follow(object? sender, EventArgs e)
    {
        if (_active is not { } box || TopLevel.GetTopLevel(box) is not { } top)
        {
            return;
        }

        if (BoundsIn(box, top) is not { } rect)
        {
            Close();
            return;
        }

        if (rect != _placed)
        {
            _placed = rect;
            WebInterop.MoveInlineField(rect.X, rect.Y, rect.Width, rect.Height);
        }
    }

    /// <summary>O teclado abriu e a tela encolheu: rola até o campo ficar à vista.</summary>
    private static void KeyboardResized(object? sender, SizeChangedEventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            _active?.BringIntoView();
            Follow(null, EventArgs.Empty);
        }, DispatcherPriority.Background);
}
