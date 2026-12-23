using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Threading;
using CncStudio.App.Diagnostics;

namespace CncStudio.App.Dialogs;

/// <summary>
/// CAM-DEFEITOS-693: perguntas e seletores de arquivo em sequência. No Windows, a janela principal ficou desativada depois de
/// pergunta, Salvar e Abrir seguidos, e nada mais respondia.
/// </summary>
internal static class WindowGuard
{
    /// <summary>
    /// Espera a pergunta ou o seletor fechar de vez. Sem outra pergunta aberta, a janela tem de estar ativa: se o Windows a deixou
    /// desativada, ativa de novo e anota no registro.
    /// </summary>
    public static async Task SettleAsync(TopLevel? top)
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        if (!OperatingSystem.IsWindows() || top is not Window window || window.OwnedWindows.Count > 0
            || window.TryGetPlatformHandle()?.Handle is not { } handle || handle == IntPtr.Zero || IsWindowEnabled(handle))
        {
            return;
        }

        EnableWindow(handle, true);
        try
        {
            Directory.CreateDirectory(ErrorHandling.Folder);
            File.AppendAllText(ErrorHandling.LogPath(), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} janela principal estava desativada depois de fechar pergunta ou seletor; ativada de novo.{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // sem registro: a janela já voltou
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool enable);
}
