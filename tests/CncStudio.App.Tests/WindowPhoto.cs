using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace CncStudio.App.Tests;

/// <summary>Foto da janela inteira, com o 3D, na pasta de CASILLAS_FOTO.</summary>
internal static class WindowPhoto
{
    // PrintWindow pega também o 3D (OpenGL), que o RenderTargetBitmap não desenha
    public static void Save(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("CASILLAS_FOTO") is not { Length: > 0 } folder || !OperatingSystem.IsWindows())
        {
            return;
        }

        IntPtr handle = w.TryGetPlatformHandle()!.Handle;
        GetClientRect(handle, out Rect4 size);
        IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bitmap = CreateCompatibleBitmap(screen, size.Right, size.Bottom), old = SelectObject(dc, bitmap);
        PrintWindow(handle, dc, 3); // só a área da janela, com o conteúdo da placa de vídeo
        SelectObject(dc, old);
        var info = new BitmapInfo { Size = 40, Width = size.Right, Height = -size.Bottom, Planes = 1, Bits = 32 };
        byte[] pixels = new byte[size.Right * size.Bottom * 4];
        GetDIBits(dc, bitmap, 0, (uint)size.Bottom, pixels, ref info, 0);
        DeleteObject(bitmap);
        DeleteDC(dc);
        ReleaseDC(IntPtr.Zero, screen);
        GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        using var image = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, pin.AddrOfPinnedObject(), new PixelSize(size.Right, size.Bottom), new Vector(96, 96), size.Right * 4);
        pin.Free();
        image.Save(Path.Combine(folder, name + ".png"));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect4
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Size, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageSize, X, Y, Used, Important, Colors;
    }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr window, out Rect4 rect);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, byte[] pixels, ref BitmapInfo info, uint usage);
}
