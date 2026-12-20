namespace CncStudio.Core.Account;

/// <summary>
/// LICENCA-FIX-01 S2: número da sessão da conta. Sair ou entrar com outra conta avança o número; uma conferência que
/// começou antes (e ainda esperava o servidor) vê que o número mudou e descarta o resultado, sem liberar nada de novo.
/// </summary>
public sealed class SessionGeneration
{
    private int _value;

    /// <summary>Número atual: guarde antes de esperar o servidor.</summary>
    public int Current => Volatile.Read(ref _value);

    /// <summary>A sessão mudou (saiu, entrou, foi revogada).</summary>
    public void Advance() => Interlocked.Increment(ref _value);

    /// <summary>true se nada mudou desde que <paramref name="token"/> foi lido.</summary>
    public bool IsCurrent(int token) => token == Current;
}
