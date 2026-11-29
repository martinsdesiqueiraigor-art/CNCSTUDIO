using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-T1-01 fatia a: a peça-teste de torno CASILLAS-T1 programada de ponta a ponta. O trabalho salvo gera o mesmo programa Fanuc
/// da referência; a simulação do programa na barra do bruto não acusa rápido no material (achado 1: em Skip).
/// </summary>
public class T1Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Trabalho_T1_gera_igual_a_referencia()
    {
        LatheJob built = T1Part.Job();
        ToolBank bank = T1Part.Bank();
        if (T1Part.Rewrite)
        {
            File.WriteAllText(T1Part.PathOf("T1.casillas-ferramentas"), ToolBankJson.ToJson(bank));
            File.WriteAllText(T1Part.PathOf("T1.casillas-job"), LatheJobJson.ToJson(built));
        }

        string json = T1Part.Read("T1.casillas-job");
        Assert.Equal(json, LatheJobJson.ToJson(built).Replace("\r\n", "\n"));
        ToolBankReadResult read = ToolBankJson.Parse(T1Part.Read("T1.casillas-ferramentas"));
        Assert.True(read.Bank is not null, read.Error);
        bank = read.Bank!;

        LatheLoadResult loaded = LatheJobJson.FromJson(json);
        Assert.True(loaded.Ok, loaded.Error);
        LatheBuild build = LatheJobBuilder.Build(loaded.Job!, null, bank);
        Assert.True(build.Ok, string.Join("; ", build.Errors));
        foreach (string w in build.Warnings)
        {
            output.WriteLine("aviso: " + w);
        }

        if (T1Part.Rewrite)
        {
            File.WriteAllText(T1Part.PathOf("T1.nc"), build.Program);
        }

        string[] e = T1Part.Read("T1.nc").Split('\n'), a = build.Program.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < Math.Min(e.Length, a.Length); i++)
        {
            Assert.True(e[i] == a[i], $"Linha {i + 1} diferente.\nEsperado: {e[i]}\nGerado:   {a[i]}");
        }

        Assert.Equal(e.Length, a.Length);

    }

    /// <summary>
    /// Rápido no material: o programa simulado na barra do bruto, com o pacote que o CAM grava junto (como o Code faz). Achado 1 da
    /// TESTE-T1-01: o simulador do torno só tira material na fatia da ponta da ferramenta; o faceamento de 1 mm em Z0 deixa a camada de
    /// Z0 a Z+1 na barra simulada e o recuo em rápido em Z+0,5 (linha 27, `G00 X54. Z0.5`) conta como rápido no material.
    /// </summary>
    [Fact(Skip = "Achado 1 da TESTE-T1-01: o simulador do torno só corta na fatia da ponta (faceamento deixa a camada da frente).")]
    public void Trabalho_T1_sem_rapido_no_material()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        ToolBank bank = ToolBankJson.Parse(T1Part.Read("T1.casillas-ferramentas")).Bank!;
        string program = T1Part.Read("T1.nc");
        T1Sim sim = T1Sim.Run(program, CamHandoff.CreateLathe(job, program, null, bank));
        foreach (string n in sim.RapidNotes)
        {
            output.WriteLine(n);
        }

        Assert.Empty(sim.RapidNotes);
    }
}
