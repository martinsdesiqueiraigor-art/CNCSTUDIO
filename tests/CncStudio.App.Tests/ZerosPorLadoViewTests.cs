using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>CAM-ZEROS-01 na tela: um G5x por lado. Com CASILLAS_FOTO = pasta, guarda as fotos 1280×720.</summary>
public class ZerosPorLadoViewTests
{
    // abertura, texto e fotos são os do lote B2
    private static T B2<T>(string name, params object?[] args) => (T)typeof(LoteB2ViewTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args)!;

    private static void Photo(RealWindow w, string name) => typeof(LoteB2ViewTests).GetMethod("Photo", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w, name]);

    private static string Card(RealWindow w) => B2<string>("Card", w);

    private static string Bar(RealWindow w) => B2<string>("Bar", w);

    private static Task Press(RealWindow w, string text) => B2<Task>("Press", w, text);

    private static string Tree(RealWindow w) => B2<string>("Text", w.Get<Control>("SetupTree")) + "\n" + B2<string>("Text", w.Get<Control>("Tree"));

    private static CamJob Cube()
    {
        CamJob job = B2<CamJob>("Cube");
        MachineProfile m = B2<MachineProfile>("Machine", -25.0);
        CamRotaryCenter.Adopt(job, m);
        foreach (string axis in CamRotaryCenter.Axes(job))
        {
            RotaryCenterState s = CamRotaryCenter.State(job, axis, m);
            CamRotaryCenter.Set(job, axis, s.Horizontal, s.Z, confirmed: true);
        }

        return job;
    }

    [Fact]
    public Task Do_zero_so_ate_um_G5x_por_lado() => RealWindow.Run(async () =>
    {
        RealWindow w = await B2<Task<RealWindow>>("Open", Cube(), B2<MachineProfile>("Machine", -25.0));
        CamJob job = w.Get<CamJob>("_job");
        string one = w.Get<JobBuild>("_build").Program, bar = Bar(w);
        Assert.Contains("Um G5x por lado", string.Join("\n", w.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<Button>().Select(b => b.Content as string)), StringComparison.Ordinal);
        Assert.DoesNotContain("G55", Tree(w), StringComparison.Ordinal);

        await Press(w, "Um G5x por lado");
        Assert.True(job.SideZeros);
        Assert.False(w.Get<JobBuild>("_build").Ok);
        Assert.Contains("sem lado com esse giro", Card(w), StringComparison.Ordinal);
        Photo(w, "z1-falta-o-lado");

        await Press(w, "Criar lado");
        Assert.Contains("Lado incompleto", Card(w), StringComparison.Ordinal);
        Assert.Null(job.Sides[0].WorkOffset); // nada suposto
        Assert.Null(job.Sides[0].Point);
        Photo(w, "z2-lado-vazio");

        while (job.Sides.Count > 0 && CamJobSides.Problems(job).Count > 0)
        {
            int k = job.Sides.ToList().FindIndex(s => s.WorkOffset is null);
            if (k < 0)
            {
                Assert.Fail(string.Join("; ", CamJobSides.Problems(job)));
            }

            await Press(w, $"Usar G{55 + k}, o próximo livre");
            Button center = w.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<UniformGrid>().First().Children.OfType<Button>().ElementAt(4);
            center.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(1200);
            Assert.Equal(ZeroPoint.Center, job.Sides[k].Point);
            if (CamJobSides.Missing(job).Count > 0)
            {
                w.Call("AddSide", CamJobSides.Missing(job)[0].Axis, (double?)CamJobSides.Missing(job)[0].Angle);
                await Task.Delay(1200);
            }
        }

        Assert.True(w.Get<JobBuild>("_build").Ok);
        Assert.Contains("Calculado: G54 + X", Card(w), StringComparison.Ordinal);
        Assert.Contains("1 programa, G54 e G55", Bar(w), StringComparison.Ordinal);
        Assert.Equal(bar, Bar(w).Replace(" · 1 programa, G54 e G55", "", StringComparison.Ordinal)); // a conferência acha o mesmo que com um zero só
        Assert.Contains("LADO 2 · G55", Tree(w), StringComparison.Ordinal);
        Photo(w, "z3-lado-pronto");

        // de volta ao Lado 1: a tabela; o centro novo avisa o valor de antes e o de agora
        typeof(LoteB2ViewTests).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w]);
        await Task.Delay(800);
        Assert.Contains("Valores para somar ao G54", Card(w), StringComparison.Ordinal);
        Photo(w, "z4-lado-1-tabela");
        RotaryCenterState now = CamRotaryCenter.State(job, "A");
        CamRotaryCenter.Set(job, "A", now.Horizontal, now.Z - 0.2, confirmed: true);
        w.Call("Refresh", null, true, true, null);
        await Task.Delay(1200);
        Assert.Contains("o G55 passou de", Card(w), StringComparison.Ordinal);
        Photo(w, "z5-centro-mudou");
        CamRotaryCenter.Set(job, "A", now.Horizontal, now.Z, confirmed: true);

        await Press(w, "Um zero só");
        Assert.Equal(one, w.Get<JobBuild>("_build").Program); // o mesmo programa de antes
        Assert.NotEmpty(job.Sides);
        w.Close();
    });

    /// <summary>Teste no .exe: com o centro digitado e ainda por confirmar, a tabela seguia com o valor do centro antigo.</summary>
    [Fact]
    public Task Centro_por_confirmar_nao_mostra_o_valor_antigo() => RealWindow.Run(async () =>
    {
        CamJob job = Cube();
        job.SideZeros = true;
        job.Sides = [.. CamJobSides.Missing(job).Select((m, i) => new JobSide(m.Axis, 55 + i, m.Angle, ZeroPoint.Center))];
        RealWindow w = await B2<Task<RealWindow>>("Open", job, B2<MachineProfile>("Machine", -25.0));
        typeof(LoteB2ViewTests).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w]);
        await Task.Delay(800);
        string Z() => w.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 5).Children.OfType<TextBlock>().ElementAt(14).Text!;
        string before = Z();
        Assert.StartsWith("+", before, StringComparison.Ordinal);

        TextBox z = w.Get<StackPanel>("OpPanel").GetVisualDescendants().OfType<TextBox>().First(b => b.Text == "-25");
        z.Text = "-25,2";
        z.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });
        await Task.Delay(1200);
        Assert.Equal("–", Z());

        await Press(w, "Confirmar Y0 Z-25,2");
        Assert.StartsWith("+", Z(), StringComparison.Ordinal);
        Assert.NotEqual(before, Z());
        w.Close();
    });
}
