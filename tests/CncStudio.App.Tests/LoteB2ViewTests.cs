using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>Lote B2 na tela: cartão "Lado 1", centro do giro por trabalho e rodapé. Com CASILLAS_FOTO = pasta, guarda as fotos 1280×720.</summary>
public class LoteB2ViewTests
{
    private static MachineProfile Machine(double z) => new()
    {
        Name = "FRESA + 4º EIXO A", Axes = [new RotaryAxisConfig { Letter = "A", Carrier = RotaryCarrier.Table, MinAngle = -360, MaxAngle = 360, PivotZ = z }],
    };

    private static async Task<RealWindow> Open(CamJob job, MachineProfile machine)
    {
        BankTool Tool(int f, string name, BankToolType type, double d) =>
            new(f) { Name = name, Type = type, Diameter = d, Flutes = 2, CuttingLength = 40, OverallLength = 80, HolderDiameter = 40, HolderLength = 50, StickOut = 45, TipAngle = 118 };
        var bank = new ToolBank("b2", "Armário", ToolBankMachine.Mill) { Tools = [Tool(1, "Gravar", BankToolType.EndMill, 0.2), Tool(2, "Topo D6", BankToolType.EndMill, 6), Tool(7, "Broca D6", BankToolType.Drill, 6)] };
        var view = new JobView { MachineSource = () => machine, BanksSource = () => [bank], ActiveBankId = () => bank.Id };
        var window = new RealWindow(view);
        Assert.Null(view.OpenText(CamJobJson.ToJson(job)));
        window.Call("SetTab", 1);
        window.Get<ToggleButton>("View3DButton").IsChecked = true;
        Choose(window);
        await Task.Delay(1500);
        return window;
    }

    private static CamJob Cube()
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "pecas", "CUBO-A.casillas-job"))).Job!;
        return job;
    }

    /// <summary>Clica em "Lado 1" na árvore.</summary>
    private static void Choose(RealWindow window)
    {
        object rows = window.Call("get_Rows")!;
        var items = (System.Collections.IEnumerable)rows.GetType().GetProperty("Items")!.GetValue(rows)!;
        object lado = items.Cast<Control>().First(x => x.Tag?.ToString()!.Contains("zero", StringComparison.Ordinal) == true);
        rows.GetType().GetProperty("SelectedItem")!.SetValue(rows, lado);
    }

    private static string Text(Control root) =>
        string.Join("\n", root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Concat(t.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text) ?? [])));

    private static string Card(RealWindow window) => Text(window.Get<StackPanel>("OpPanel"));

    private static string Bar(RealWindow window) => Text(window.Get<Control>("Bar"));

    private static async Task Press(RealWindow window, string text)
    {
        Button b = window.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<Button>().First(x => x.IsVisible && x.Content as string == text);
        b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(1500);
    }

    [Fact]
    public Task Cubo_antigo_confirma_troca_o_zero_e_confirma_de_novo() => RealWindow.Run(async () =>
    {
        RealWindow window = await Open(Cube(), Machine(-25));
        CamJob job = window.Get<CamJob>("_job");
        Assert.False(job.AsksCenter);
        Assert.Contains("não conferido", Card(window), StringComparison.Ordinal);
        Assert.Contains("Pode gerar, centro não conferido", Bar(window), StringComparison.Ordinal);
        Assert.Contains("medido a partir do zero do programa (peça pronta), não da face do bruto", Card(window), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Para zerar pelo bruto:", Card(window), StringComparison.Ordinal);
        Assert.Contains("ponta direita (X+)", Card(window), StringComparison.Ordinal);
        Assert.DoesNotContain("em breve)", Card(window), StringComparison.Ordinal);
        string before = window.Get<JobBuild>("_build").Program;
        Photo(window, "1-antigo-nao-conferido");

        await Press(window, "É isso mesmo, confirmar");
        Assert.Contains("✓ confirmado", Card(window), StringComparison.Ordinal);
        Assert.DoesNotContain("centro não conferido", Bar(window), StringComparison.Ordinal);
        Assert.Equal(before, window.Get<JobBuild>("_build").Program.Replace(" CONFIRMADO", "", StringComparison.Ordinal));
        Photo(window, "2-confirmado");
        window.Get<StackPanel>("OpPanel").Children[^1].BringIntoView();
        await Task.Delay(300);
        Photo(window, "2b-confirmado-embaixo");

        await Press(window, "Base");
        Assert.Contains("O zero mudou. Conta com o novo zero: Y0 Z25.", Card(window), StringComparison.Ordinal);
        Assert.False(window.Get<JobBuild>("_build").Ok);
        Photo(window, "3-trocou-o-zero");
        await Press(window, "Confirmar Y0 Z25");
        Assert.True(window.Get<JobBuild>("_build").Ok);
        window.Close();
    });

    [Fact]
    public Task Trabalho_novo_pede_o_centro_e_digitar_nao_confirma() => RealWindow.Run(async () =>
    {
        CamJob job = Cube();
        job.AsksCenter = true;
        RealWindow window = await Open(job, Machine(-25));
        Assert.Contains("O perfil sugere Y0 Z-25", Card(window), StringComparison.Ordinal);
        Assert.False(window.Get<JobBuild>("_build").Ok);
        Photo(window, "4-novo-sem-centro");

        List<TextBox> boxes = [.. window.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<TextBox>()];
        window.Click(window.Center(boxes[0]));
        window.Type("0");
        window.Click(window.Center(boxes[1]));
        window.Type("-20");
        window.Enter();
        await Task.Delay(700);
        Assert.Same(boxes[1], window.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<TextBox>().ElementAt(1)); // o campo não é trocado ao digitar
        Assert.Equal((0, -20, false), (window.Get<CamJob>("_job").Centers[0].Horizontal, window.Get<CamJob>("_job").Centers[0].Z, window.Get<CamJob>("_job").Centers[0].Confirmed));
        Assert.False(window.Get<JobBuild>("_build").Ok);
        await Press(window, "Confirmar Y0 Z-20");
        Assert.True(window.Get<JobBuild>("_build").Ok);
        window.Close();
    });

    [Fact]
    public Task Barra_no_centro_do_giro_mostra_ponta_e_lado_da_placa() => RealWindow.Run(async () =>
    {
        var job = new CamJob
        {
            Name = "BARRA", ProgramNumber = 2, WorkOffset = 54, PartHeight = 50, AsksCenter = true, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top),
            StockShape = new JobStockShape(StockShapeKind.Cylinder) { Axis = StockAxis.X, Diameter = 50, Length = 104 },
        };
        job.Contours.Add(Contour.Rectangle(0, 0, 100, 50));
        job.Operations.Add(new CamOperationSpec(JobOpKind.WrapText, new CamTool(1, 0.2, 8000, 200, 60) { F = 1, Name = "Gravar" }, new CamLevels(20, 2, 0, -1, 1)) { Wrap = new WrapSpec("CASILLAS", 8, "A", new WrapSetup(50, 25)) });
        RealWindow window = await Open(job, Machine(0));
        await Press(window, "No centro do giro");
        Assert.True(window.Get<JobBuild>("_build").Ok);
        Assert.Contains("a ponta esquerda do bruto fica em X-2", Card(window), StringComparison.Ordinal);
        Assert.Contains("Bruto Ø50 no centro do giro: a superfície fica em Z25; com 10 mm de folga, Z35.", Card(window), StringComparison.Ordinal);
        Assert.Contains("Lado da placa: não informado", Card(window), StringComparison.Ordinal);
        await Press(window, "Esquerda");
        Assert.Contains("Ponta esquerda · lado da placa", Card(window), StringComparison.Ordinal);
        Assert.Contains("Ponta direita · lado livre", Card(window), StringComparison.Ordinal);
        Photo(window, "5-barra");
        window.Get<StackPanel>("OpPanel").Children[^1].BringIntoView();
        await Task.Delay(300);
        Photo(window, "5b-barra-embaixo");
        window.Close();
    });

    // PrintWindow pega também o 3D (OpenGL), que o RenderTargetBitmap não desenha
    private static void Photo(RealWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("CASILLAS_FOTO") is not { Length: > 0 } folder || !OperatingSystem.IsWindows())
        {
            return;
        }

        Window w = (Window)TopLevel.GetTopLevel(window.Get<StackPanel>("OpPanel"))!;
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
