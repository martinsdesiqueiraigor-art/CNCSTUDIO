using System.Diagnostics;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;

namespace CncStudio.App.Tests;

/// <summary>STEP-PRECISAO-01: a leitura fina do STEP roda fora da tela e o programa espera por ela.</summary>
public class StepPrecisao01ViewTests
{
    private static string File(string name) => Path.Combine(AppContext.BaseDirectory, "pecas", name);

    [Fact]
    public Task Programa_espera_a_leitura_fina_e_sai_sem_mexer_na_tela() => RealWindow.Run(async () =>
    {
        ToolBank bank = ToolBankJson.Parse(System.IO.File.ReadAllText(File("F1.casillas-ferramentas"))).Bank!;
        var view = new JobView { BanksSource = () => [bank], ActiveBankId = () => bank.Id, StockSteps = true };
        var window = new RealWindow(view);
        CamJob f1 = CamJobJson.FromJson(System.IO.File.ReadAllText(File("F1.casillas-job"))).Job!;
        f1.PartStep = f1.PartStep! with { Path = File("F1.step") };
        for (int i = 0; i < f1.Operations.Count; i++)
        {
            f1.Operations[i] = f1.Operations[i] with { Enabled = f1.Operations[i].Kind == JobOpKind.Finish3D };
        }

        Assert.Null(view.OpenText(CamJobJson.ToJson(f1)));
        CamJob job = window.Get<CamJob>("_job");
        JobBuild Now() => window.Get<JobBuild>("_build");
        bool waited = false;
        await RealWindow.Until(() =>
        {
            waited |= Now().Items.Any(CamJobBuilder.WaitsFine);
            return Now().Ok && Now().Program.Length > 0;
        }, "programa");
        Assert.True(waited);
        Assert.NotNull(job.FinePart!.Find(CamFinePart.DeflectionFor(job.Operations.First(o => o.Enabled).Surface3D!.Tolerance)));

        // outra tolerância: a tela não espera o cálculo e nada sai até ele voltar
        int op = job.Operations.FindIndex(o => o.Enabled);
        job.Operations[op] = job.Operations[op] with { Surface3D = job.Operations[op].Surface3D! with { Tolerance = 0.012 } };
        var clock = Stopwatch.StartNew();
        window.Call("Refresh", null, true, true, null);
        Assert.True(clock.ElapsedMilliseconds < 1500, $"{clock.ElapsedMilliseconds} ms");
        Assert.Contains(Now().Items, CamJobBuilder.WaitsFine);
        Assert.True(view.CheckFresh());
        Assert.DoesNotContain(window.Get<IReadOnlyList<CamWarning>>("_warnings"), w => w.Level == CamWarningLevel.Missing && w.Operation == op);
        await RealWindow.Until(() => Now().Program.Length > 0, "programa na tolerância nova");
        Assert.Contains(CamFinePart.DeflectionFor(0.012), CamFinePart.Used(job));

        // peça trocada: as leituras de antes não valem
        window.Call("ForgetPartMesh");
        Assert.Null(job.FinePart);
        window.Close();
    });
}
