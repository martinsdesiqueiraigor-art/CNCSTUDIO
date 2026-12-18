namespace CncStudio.App.Account;

/// <summary>
/// LICENCA-DESK-01 S5: um só ponto que diz se a ação pode seguir. Sem licença (teste encerrado, sem conta, offline há mais de
/// 7 dias...) o app fica só leitura: abre e mostra, mas não simula, salva, gera nem exporta. Nunca apaga nem trava arquivo.
/// </summary>
public static class LicenseGate
{
    private static bool _wasFullThisSession;

    /// <summary>Simular, gerar, exportar, salvar liberados agora.</summary>
    public static bool FullAccess => AccountService.Current.Status.FullAccess;

    /// <summary>Mostra o aviso do motivo (posto pela janela principal). Recebe o nome da ação ("simular", "salvar"...).</summary>
    public static Action<string>? ShowBlocked { get; set; }

    /// <summary>Marca que esta abertura do app já teve acesso completo (para deixar salvar o que estava aberto).</summary>
    public static void Observe()
    {
        if (FullAccess)
        {
            _wasFullThisSession = true;
        }
    }

    /// <summary>true se pode seguir; senão mostra o aviso e devolve false.</summary>
    public static bool Check(string action)
    {
        if (FullAccess)
        {
            return true;
        }

        ShowBlocked?.Invoke(action);
        return false;
    }

    /// <summary>
    /// LICENCA-FIX-01 S1: igual a <see cref="Check"/>, mas o aviso sai no máximo uma vez a cada 3 s
    /// (arrastar a barra gera dezenas de pedidos seguidos).
    /// </summary>
    public static bool CheckThrottled(string action) => CheckThrottled(action, DateTime.UtcNow);

    internal static bool CheckThrottled(string action, DateTime now)
    {
        if (FullAccess)
        {
            return true;
        }

        if (now - _lastBlockedAt >= TimeSpan.FromSeconds(3))
        {
            _lastBlockedAt = now;
            ShowBlocked?.Invoke(action);
        }

        return false;
    }

    private static DateTime _lastBlockedAt = DateTime.MinValue;

    /// <summary>Salvar: se o teste venceu durante o uso, ainda deixa salvar o trabalho desta abertura (nada se perde).</summary>
    public static bool CheckSave() => _wasFullThisSession || Check("salvar");

    /// <summary>Módulos só com licença no .exe: Assist, Otimizador e Macro (Code e CAM abrem para ver).</summary>
    public static bool ModuleLocked(string id) => !FullAccess && id is "assist" or "otimizador" or "macro";
}
