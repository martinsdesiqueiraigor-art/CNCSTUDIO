using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace CncStudio.App.Tests;

/// <summary>Janela real do Windows fora da área visível. Cliques e teclas vão só para ela, por mensagem, sem mexer no mouse nem no teclado.</summary>
internal sealed class RealWindow
{
    private const BindingFlags Inner = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly Lazy<Dispatcher> Ui = new(Start);

    private readonly Window _window;
    private readonly Control _view;

    public RealWindow(Control view)
    {
        _view = view;
        _window = new Window
        {
            Width = 1280, Height = 720, Content = view, ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Position = new PixelPoint(-9000, -9000),
        };
        _window.Show();
    }

    /// <summary>A própria janela do programa (ex.: a principal), também fora da área visível.</summary>
    public RealWindow(Window window)
    {
        _view = window;
        _window = window;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint(-9000, -9000);
        window.Show();
    }

    /// <summary>Roda o teste na thread da tela.</summary>
    public static Task Run(Func<Task> test) => Ui.Value.InvokeAsync(test);

    public void Close() => _window.Close();

    public T Get<T>(string field) => (T)_view.GetType().GetField(field, Inner)!.GetValue(_view)!;

    public object? Peek(string field) => _view.GetType().GetField(field, Inner)!.GetValue(_view);

    public void Set(string field, object value) => _view.GetType().GetField(field, Inner)!.SetValue(_view, value);

    public object? Call(string method, params object?[] args) => _view.GetType().GetMethod(method, Inner)!.Invoke(_view, args);

    /// <summary>Campo do painel, pelo nome.</summary>
    public TextBox Box(string label) => Get<Dictionary<string, (string Tab, TextBox Box)>>("_fieldBoxes")[label].Box;

    public static async Task Until(Func<bool> ok, string what)
    {
        for (int i = 0; i < 600; i++)
        {
            if (ok())
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Fail("Tempo esgotado: " + what);
    }

    public (int X, int Y) Center(Control c)
    {
        Point p = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), _window)!.Value;
        return ((int)(p.X * _window.RenderScaling), (int)(p.Y * _window.RenderScaling));
    }

    /// <summary>Ponto de um controle na janela, em pixels da tela.</summary>
    public (int X, int Y) At(Control c, Point at)
    {
        Point p = c.TranslatePoint(at, _window)!.Value;
        return ((int)(p.X * _window.RenderScaling), (int)(p.Y * _window.RenderScaling));
    }

    public void Escape()
    {
        Send(0x100, 0x1B, 1);
        Send(0x101, 0x1B, unchecked((int)0xC0000001));
    }

    public void Click((int X, int Y) at)
    {
        IntPtr place = (at.Y << 16) | at.X;
        Send(0x200, 0, place);
        Send(0x201, 1, place);
        Send(0x202, 0, place);
    }

    /// <summary>Cada letra entra na fila na ordem (WM_CHAR), como o Windows entrega o teclado.</summary>
    public void Type(string text)
    {
        foreach (char c in text)
        {
            Send(0x102, c, 1);
        }
    }

    public void Enter()
    {
        Send(0x100, 0x0D, 1);
        Send(0x101, 0x0D, unchecked((int)0xC0000001));
    }

    private void Send(uint message, IntPtr w, IntPtr l) => Assert.True(PostMessage(_window.TryGetPlatformHandle()!.Handle, message, w, l));

    private static Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            AppBuilder.Configure<CncStudio.App.App>().UsePlatformDetect().SetupWithoutStarting();
            Dispatcher.UIThread.Post(() => ready.SetResult(Dispatcher.UIThread));
            Dispatcher.UIThread.MainLoop(CancellationToken.None);
        }) { IsBackground = true };
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
}
