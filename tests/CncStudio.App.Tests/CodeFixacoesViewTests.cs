using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using CncStudio.App.Account;
using CncStudio.App.Controls;
using CncStudio.App.Graphics;
using CncStudio.App.Settings;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;

namespace CncStudio.App.Tests;

/// <summary>CODE-FIXACOES-01 na tela: o programa aberto do disco para no M00 e vira a peça. Com CASILLAS_FOTO = pasta, guarda as fotos 1280×720.</summary>
public class CodeFixacoesViewTests
{
    private const BindingFlags In = BindingFlags.NonPublic | BindingFlags.Instance;

    private const string Note = "(FIXACAO 2: GIRO X-90, G55 EM X0 Y-15. Z-25. DO G54)\n";

    /// <summary>Bloco 85×35×55 com um rasgo na face 1; a fixação 2 vira X −90° e faz outro rasgo.</summary>
    private const string Program = "%\nO0001 (BLOCO)\n(BRUTO 85 X 35 X 55 EM X-42.5 Y-17.5 Z-52.5)\nG21 G90 G17 G40 G80\nG91 G28 Z0\nG90\nG54\n"
        + "T2 M6 (FRESA D10)\nS5000 M3\nG0 X-20. Y0.\nG43 H2 Z30.\nG0 Z5.\nG1 Z-8. F200.\nX20. F800.\nG0 Z30.\nM5\nG91 G28 Z0\nG90\nG0 G53 Y0.\n"
        + "M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)\n" + Note
        + "G55\nT2 M6 (FRESA D10)\nS5000 M3\nG0 X-20. Y-10.\nG43 H2 Z30.\nG0 Z5.\nG1 Z-6. F200.\nX20. F800.\nG0 Z30.\nM5\nG91 G28 Z0\nG90\nM30\n%\n";

    [Fact]
    public Task Para_no_m00_vira_a_peca_e_volta() => Open(Program, async (w, g) =>
    {
        T Field<T>(string n) => (T)typeof(GraphicsPanel).GetField(n, In)!.GetValue(g)!;
        void Go(Action<IMaterialSimulation> a) => typeof(GraphicsPanel).GetMethod("Enqueue", In)!.Invoke(g, [a]);
        ToolPath path = Field<ToolPath>("_path");
        ProgramFixture second = path.Fixtures[1];
        Border bar = g.FindControl<Border>("FixtureBar")!, stop = g.FindControl<Border>("StopNote")!;
        string Bar() => g.FindControl<TextBlock>("FixtureText")!.Text!;
        GraphicsFrame Frame() => Field<GraphicsFrame>("_lastFrame");
        Assert.True(bar.IsVisible);
        Assert.Equal("Fixação 1 de 2 · G54", Bar());
        Assert.True(g.FindControl<ToggleButton>("DimensionsToggle")!.IsVisible); // cotas do bruto

        // o play chega ao M00 e para sozinho
        g.SpeedFactor = 100;
        g.PlaySimulation();
        await RealWindow.Until(() => stop.IsVisible, "parada no M00");
        Assert.False(Field<Avalonia.Threading.DispatcherTimer>("_timer").IsEnabled);
        Assert.Equal(second.FirstMove, Frame().MoveIndex);
        Assert.Equal(second.StopLine, Frame().LineNumber);
        Assert.Contains("girar X −90°, face 1 no mordente fixo", g.FindControl<TextBlock>("StopNoteText")!.Text, StringComparison.Ordinal);
        Assert.Equal("Fixação 1 de 2 · G54", Bar()); // a peça ainda não foi virada
        await Photo(g, "code-m00-1-parado");

        // o play seguinte passa do M00 e vai ao fim
        g.PlaySimulation();
        await RealWindow.Until(() => Frame().IsFinished, "fim do programa");
        Assert.False(stop.IsVisible);
        Assert.StartsWith("Fixação 2 de 2 · G55 · girada X −90° · face 1 no mordente fixo", Bar(), StringComparison.Ordinal);
        Assert.True(Frame().CollisionCount == 0, "linhas " + string.Join(", ", Frame().CollisionLines));
        Assert.Equal(1, g.FindControl<ToolMarksStrip>("ToolMarks")!.CurrentFixture);
        Assert.False(g.FindControl<ToggleButton>("DimensionsToggle")!.IsVisible);
        Go(s => s.RunToMove(path.Moves.Count - 1));
        await Photo(g, "code-m00-2-virada");

        Go(s => s.RunToMove(second.FirstMove - 2));
        await RealWindow.Until(() => Bar() == "Fixação 1 de 2 · G54", "voltou para a fixação 1");
        Assert.Equal(0, g.FindControl<ToolMarksStrip>("ToolMarks")!.CurrentFixture);
    });

    [Fact]
    public Task Sem_a_linha_diz_que_nao_vale() => Open(Program.Replace(Note, "", StringComparison.Ordinal), async (w, g) =>
    {
        Border stop = g.FindControl<Border>("StopNote")!;
        g.SpeedFactor = 100;
        g.PlaySimulation();
        await RealWindow.Until(() => stop.IsVisible, "parada no M00");
        Assert.Contains("O programa não diz como a peça foi virada. Daqui em diante a simulação não vale", g.FindControl<TextBlock>("StopNoteText")!.Text, StringComparison.Ordinal);
        await Photo(g, "code-m00-3-sem-linha");
        g.PlaySimulation();
        await RealWindow.Until(() => !stop.IsVisible, "passou do M00");
        Assert.StartsWith("Depois do M00 da linha 20 a simulação não vale", g.FindControl<TextBlock>("FixtureText")!.Text, StringComparison.Ordinal);
    });

    private static Task Open(string program, Func<RealWindow, GraphicsPanel, Task> body) => RealWindow.Run(async () =>
    {
        string folder = Directory.CreateTempSubdirectory("code-m00-").FullName;
        AccountService account = AccountService.Current;
        string settings = AppSettings.Folder;
        try
        {
            AppSettings.Folder = folder;
            MainWindow.SkipAccountOnOpen = true;
            var vault = new SessionVault(Path.Combine(folder, "conta"));
            vault.SaveSession(new AccountSession("a", "r", DateTimeOffset.UtcNow.AddHours(2), "teste@exemplo.com"));
            var handler = (HttpMessageHandler)Activator.CreateInstance(typeof(LoteA01ViewTests).GetNestedType("Licensed", BindingFlags.NonPublic)!, true)!;
            AccountService.Current = new AccountService(new AccountApi(new HttpClient(handler)), vault);
            await AccountService.Current.CheckAsync();
            string file = Path.Combine(folder, "BLOCO.nc");
            File.WriteAllText(file, program);
            var main = new MainWindow([file]) { Width = 1280, Height = 720 };
            var w = new RealWindow(main);
            GraphicsPanel g = main.FindControl<GraphicsPanel>("Graphics")!;
            FieldInfo frame = typeof(GraphicsPanel).GetField("_lastFrame", In)!;
            await RealWindow.Until(() => main.CurrentAnalysis is not null && frame.GetValue(g) is not null, "primeiro quadro");
            await body(w, g);
            w.Set("_closeConfirmed", true);
            w.Close();
        }
        finally
        {
            AppSettings.Folder = settings;
            AccountService.Current = account;
            MainWindow.SkipAccountOnOpen = false;
        }
    });

    private static async Task Photo(GraphicsPanel g, string name)
    {
        if (Environment.GetEnvironmentVariable("CASILLAS_FOTO") is null)
        {
            return;
        }

        var window = (Window)TopLevel.GetTopLevel(g)!;
        await Task.Delay(1500);
        WindowPhoto.Save(window, name + "-2d3d");
        g.FindControl<ToggleButton>("Mode3D")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(1500);
        WindowPhoto.Save(window, name);
        GlSceneView gl = g.FindControl<GlSceneView>("Gl")!;
        Core.Scene.SceneCamera before = gl.Camera;
        gl.Camera = before with { Azimuth = 145, Elevation = 28 };
        await Task.Delay(900);
        WindowPhoto.Save(window, name + "-tras");
        gl.Camera = before;
        g.FindControl<ToggleButton>("Mode2D3D")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }
}
