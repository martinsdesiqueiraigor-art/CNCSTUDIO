using CncStudio.Core.Account;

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
}
