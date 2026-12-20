using CncStudio.Core.Account;
using CncStudio.Core.Diagnostics;

namespace CncStudio.Core.Tests;

/// <summary>LICENCA-FIX-01: achados da revisão na licença e no aviso de erro.</summary>
public class LicencaFix01Tests
{
    [Fact]
    public void ConferenciaIniciadaAntesDeSairFicaVelha()
    {
        var gen = new SessionGeneration();
        int token = gen.Current;
        Assert.True(gen.IsCurrent(token));

        gen.Advance(); // saiu da conta enquanto a conferência esperava o servidor

        Assert.False(gen.IsCurrent(token));
        Assert.True(gen.IsCurrent(gen.Current));
    }

    [Fact]
    public void ErroQueRepeteACadaDoisSegundosVoltaAAparecerACadaJanela()
    {
        var filter = new ErrorBurstFilter();
        var t = new DateTime(2026, 12, 18, 6, 0, 0);
        var shown = new List<int>();
        for (int s = 0; s <= 12; s += 2)
        {
            if (filter.ShouldShow("A", t.AddSeconds(s)))
            {
                shown.Add(s);
            }
        }

        Assert.Equal([0, 6, 12], shown);
    }
}
