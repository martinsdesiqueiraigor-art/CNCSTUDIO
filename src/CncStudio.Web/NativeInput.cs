using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace CncStudio.Web;

/// <summary>
/// No celular o teclado virtual não escreve nos campos desenhados pelo Avalonia (igual ao editor, que usa o
/// editor nativo). Aqui o campo não recebe foco: o toque abre um campo nativo no topo e o valor volta para ele.
/// </summary>
public static class NativeInput
{
    /// <summary>Ligado pelo MainView quando a tela é de toque.</summary>
    public static bool Enabled { get; set; }

    private static bool _open;

    /// <summary>Liga o campo nativo ao TextBox. onTap roda ao tocar; onDone depois do OK.</summary>
    public static void Attach(TextBox box, Func<string> label, bool number = false, string hint = "", Action? onTap = null, Action? onDone = null)
    {
        if (!Enabled)
        {
            return;
        }

        box.Focusable = false;
        box.Cursor = new Cursor(StandardCursorType.Hand);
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
            _ = OpenAsync(box, label(), number, hint, onDone);
        }, RoutingStrategies.Tunnel, true);
    }

    /// <summary>Abre o campo nativo (no celular) ou dá foco ao TextBox (no PC).</summary>
    public static void Focus(TextBox box, Func<string> label, bool number = false, string hint = "", Action? onDone = null)
    {
        if (Enabled)
        {
            _ = OpenAsync(box, label(), number, hint, onDone);
        }
        else
        {
            box.Focus();
            box.SelectAll();
        }
    }

    private static async Task OpenAsync(TextBox box, string label, bool number, string hint, Action? onDone)
    {
        if (_open)
        {
            return;
        }

        _open = true;
        try
        {
            string? value = await WebInterop.EditFieldAsync(label, box.Text ?? "", number ? "number" : "text", hint);
            if (value is not null)
            {
                box.Text = value;
                onDone?.Invoke();
            }
        }
        catch
        {
            // Sem o campo nativo, o valor fica como estava
        }
        finally
        {
            _open = false;
        }
    }
}
