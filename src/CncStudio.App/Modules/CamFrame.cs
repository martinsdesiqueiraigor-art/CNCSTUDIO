using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace CncStudio.App.Modules;

/// <summary>CAM-RESTO3D-02: desenha a tela refeita antes de o app ler os cliques e as teclas que esperavam o recálculo.</summary>
internal static class CamFrame
{
    private const uint Invalidate = 0x1, UpdateNow = 0x100; // RDW_INVALIDATE e RDW_UPDATENOW

    /// <summary>
    /// O recálculo prende a tela (na F1, uns 2 s) e o que foi clicado e digitado nesse tempo só é lido no fim. O Avalonia acha o campo
    /// clicado pelo último quadro desenhado: sem um quadro do painel novo o clique caía no vazio, o campo não recebia o cursor e o valor
    /// se perdia. Chamar no fim de quem refaz o painel depois de um cálculo. Fora do Windows não faz nada.
    /// </summary>
    public static void Show(Control view)
    {
        if (OperatingSystem.IsWindows() && TopLevel.GetTopLevel(view) is Window { IsVisible: true } window
            && window.TryGetPlatformHandle() is { HandleDescriptor: "HWND", Handle: var handle } && handle != IntPtr.Zero)
        {
            window.UpdateLayout();
            RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, Invalidate | UpdateNow);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(IntPtr window, IntPtr area, IntPtr region, uint flags);
}
