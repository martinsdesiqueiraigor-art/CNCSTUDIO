using CncStudio.Core.Cam;
using CncStudio.Core.Simulation;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-T1-01 fatia c: o Code abre o <c>T1.nc</c> pela rota do desktop e simula até o fim; a barra que sobra tem os Ø da peça.
/// </summary>
public class T1CodeTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static (float Outer, float Inner) At(TurningStock bar, double z)
    {
        int i = Math.Clamp((int)Math.Floor((z - bar.MinZ) / bar.SliceLength), 0, bar.Slices - 1);
        return (bar.Outer[i], bar.Inner[i]);
    }

    [Fact]
    public void Code_simula_o_T1_ate_o_fim_e_a_barra_fica_com_os_diametros_da_peca()
    {
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        ToolBank bank = ToolBankJson.Parse(T1Part.Read("T1.casillas-ferramentas")).Bank!;
        string program = T1Part.Read("T1.nc");
        T1Sim sim = T1Sim.Run(program, CamHandoff.CreateLathe(job, program, null, bank));
        Assert.Equal(0, sim.Analysis.ErrorCount);
        Assert.True(sim.Simulator.IsFinished);
        TurningStock bar = sim.Simulator.Stock;
        output.WriteLine($"barra Ø{2 * bar.Radius:0.##}, Z {bar.MinZ:0.##} a {bar.MaxZ:0.##}");

        // Ø no fim, longe das arestas: Ø40, cone no meio (Ø43), Ø46 e fundo do canal Ø27 (tolerância 0,1 no Ø). O canal só no
        // começo (Z−24,5): o pacote do torno não leva a largura do bedame e o simulador corta só no ponto programado (achado 4). No cone, 0,4: o
        // simulador corta a fatia da ponta com a largura do raio dela no mesmo raio, e no cone isso rebaixa um pouco a fatia de trás
        // TORNO-TNR-01 (autorizado na ficha): com a compensação no computador o programa leva a ponta teórica, que no cone fica dentro
        // do perfil; o simulador corta só pela ponta programada (achado 1, CODE-TORNO-01), então o cone simulado fica menor: Ø42,73
        // antes da TNR-01, Ø42,53 agora (tolerância 0,4 → 0,6). Na máquina a pastilha R0,4 deixa o cone em Ø43.
        // CODE-TORNO-02 (autorizado pelo Igor em 14/12): o bedame passou a ser programado pelo canto do lado da placa; o ponto
        // programado do canal (Z−21 a −25) foi de Z−21…−22 para Z−24…−25, e a conferência do fundo foi de Z−21,5 para Z−24,5.
        (double Z, double D, double Tol)[] outer = [(-35, 40, 0.1), (-50, 43, 0.6), (-62, 46, 0.1), (-24.5, 27, 0.1)];
        foreach ((double z, double d, double tol) in outer)
        {
            double got = 2 * At(bar, z).Outer;
            output.WriteLine($"Z{z}: Ø{got:0.###} (peça Ø{d})");
            Assert.InRange(got, d - tol, d + tol);
        }

        // TORNO-PERFIL-01 (autorizado na ficha): o interno Ø18 × 15 (trechos 1 a 3 do furo) e o Ø12 da broca depois dele
        double bore18 = 2 * At(bar, -8).Inner;
        output.WriteLine($"interno em Z−8: Ø{bore18:0.###}");
        Assert.InRange(bore18, 17.5, 18.1);
        double bore = 2 * At(bar, -20).Inner;
        output.WriteLine($"furo em Z−20: Ø{bore:0.###}");
        Assert.InRange(bore, 11.9, 12.1);

        // a rosca tira material do Ø30 (fundo da rosca Ø28,16 no programa)
        double thread = 2 * At(bar, -10).Outer;
        output.WriteLine($"rosca em Z−10: Ø{thread:0.###}");
        Assert.True(thread < 30 - 0.5, $"a rosca não cortou: Ø{thread:0.###}");
    }

    /// <summary>
    /// Achado 3 da TESTE-T1-01, resolvido na TORNO-FERR-01 (Skip tirado, autorizado na ficha): levado sozinho (sem o .casillas-cam), o
    /// programa traz a barra com a posição da face (`(BRUTO D50 X 90 EM Z1)`) e o Code monta a barra Ø50 × 90 no lugar certo.
    /// </summary>
    [Fact]
    public void Code_abre_o_T1_sem_pacote()
    {
        T1Sim sim = T1Sim.Run(T1Part.Read("T1.nc"));
        Assert.True(sim.Simulator.IsFinished);
        Assert.Equal((50.0, 90.0, -89.0), (sim.Package.Stock!.Diameter, sim.Package.Stock.Height, sim.Package.Stock.Z));
        LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!;
        Assert.Equal(CamHandoff.LatheStockInProgram(job), sim.Package.Stock);
    }
}
