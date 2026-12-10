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
            File.WriteAllText(T1Part.PathOf("T1.dxf"), T1Part.Dxf());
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

    /// <summary>O DXF do .exe dá o mesmo perfil do trabalho (rota do "Abrir DXF" do torno); o STL da peça é uma malha fechada.</summary>
    [Fact]
    public void Dxf_e_stl_da_peca()
    {
        Assert.Equal(T1Part.Read("T1.dxf"), T1Part.Dxf());
        // TORNO-PERFIL-01 (autorizado pelo Igor em 29/11): o "Abrir DXF" lê as camadas FORA, FURO e FACE (LatheContours)
        LatheContourSet set = LatheContours.FromDxf(T1Part.Read("T1.dxf"), false, out string? error)!;
        Assert.Null(error);
        foreach ((LatheProfile expected, LatheProfile? fromDxf) in new[] { (T1Part.Profile(), set.Outside), (T1Part.BoreProfile(), set.Bore), (T1Part.FaceProfile(), set.Face) })
        {
            Assert.NotNull(fromDxf);
            Assert.Equal(expected.Segments.Count, fromDxf!.Segments.Count);
            for (int i = 0; i < expected.Segments.Count; i++)
            {
                Segment2 a = expected.Segments[i], b = fromDxf.Segments[i];
                Assert.True(a.Start.DistanceTo(b.Start) < 1e-6 && a.End.DistanceTo(b.End) < 1e-6 && a.IsArc == b.IsArc, $"trecho {i + 1} diferente");
            }
        }

        Cam3D.TriangleMesh mesh = Cam3D.StlReader.Read(File.ReadAllBytes(T1Part.PathOf("T1.stl"))).Mesh!;
        Assert.True(mesh.IsClosed);
        output.WriteLine($"STL: {mesh.TriangleCount} triângulos, volume {mesh.Volume:0} mm³");
        // TORNO-3D-01 (Igor autorizou em 10/12): T1.stl refeito com o raio R2 do perfil de hoje, 75.965 mm³ (antes 75.345)
        Assert.InRange(mesh.Volume, 75700, 76200);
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
