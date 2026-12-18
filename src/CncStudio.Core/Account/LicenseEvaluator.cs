using System.Globalization;

namespace CncStudio.Core.Account;

/// <summary>Situação da conta neste PC, como o .exe mostra e aplica.</summary>
public enum LicenseKind
{
    /// <summary>Sem sessão: pede Entrar.</summary>
    SignedOut,
    Licensed,
    Trial,
    /// <summary>Teste ou licença vencidos: só leitura.</summary>
    Expired,
    DeviceLimit,
    DeviceRevoked,
    /// <summary>Sem internet e sem nenhuma confirmação guardada.</summary>
    NeverConfirmed,
    /// <summary>Sem internet há mais de 7 dias.</summary>
    OfflineTooLong,
    /// <summary>Relógio do Windows voltou para trás da maior hora já vista.</summary>
    ClockBack,
}

/// <summary>Cor do selo no rodapé: verde (ok), amarelo (pendência), vermelho (bloqueio), azul (informação).</summary>
public enum LicenseTone
{
    Ok,
    Warn,
    Blocked,
    Info,
}

/// <summary>Resultado da avaliação: o que liberar e o que escrever.</summary>
public sealed record LicenseStatus(
    LicenseKind Kind,
    bool FullAccess,
    bool Offline,
    bool Perpetual,
    DateTimeOffset? ValidUntil,
    int? OfflineDaysLeft,
    int? DevicesLimit,
    int? DevicesUsed)
{
    /// <summary>Só leitura: abre e mostra, mas não simula, salva, gera, exporta nem envia (decisão do Igor, 18/12).</summary>
    public bool ReadOnly => !FullAccess;
}

/// <summary>
/// LICENCA-DESK-01: decide a situação do .exe a partir da última resposta do servidor.
/// Regras: o servidor decide teste e licença; sem internet vale a última confirmação por 7 dias,
/// recalculando os vencimentos pelo relógio (como a web); relógio voltado pede conexão.
/// Todos os módulos do desktop (Code, CAM, Assist, Otimizador, Macro) seguem o módulo <c>code</c> do servidor (decisão do Igor, 18/12).
/// </summary>
public static class LicenseEvaluator
{
    public const string GateModule = "code";
    public static readonly TimeSpan OfflineLimit = TimeSpan.FromDays(7);

    /// <summary>Folga para o relógio voltar sem ser acusado (acerto de horário do Windows, fuso).</summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(10);

    /// <param name="signedIn">Há sessão guardada.</param>
    /// <param name="snapshot">Última situação (a de agora, se online; a do cache, se offline).</param>
    /// <param name="online">A situação acabou de vir do servidor.</param>
    public static LicenseStatus Evaluate(bool signedIn, AccessSnapshot? snapshot, bool online, DateTimeOffset nowUtc)
    {
        if (!signedIn)
        {
            return new LicenseStatus(LicenseKind.SignedOut, false, !online, false, null, null, null, null);
        }

        if (snapshot is null)
        {
            return new LicenseStatus(online ? LicenseKind.Expired : LicenseKind.NeverConfirmed, false, !online, false, null, null, null, null);
        }

        int? offlineDaysLeft = null;
        if (!online)
        {
            if (nowUtc + ClockTolerance < snapshot.MaxSeen)
            {
                return Blocked(LicenseKind.ClockBack, snapshot);
            }

            TimeSpan left = snapshot.CheckedAt + OfflineLimit - nowUtc;
            if (left <= TimeSpan.Zero)
            {
                return Blocked(LicenseKind.OfflineTooLong, snapshot);
            }

            offlineDaysLeft = (int)Math.Ceiling(left.TotalDays);
        }

        snapshot.Modules.TryGetValue(GateModule, out ModuleSnapshot? m);
        ServerModuleState state = m?.State ?? ServerModuleState.Expired;

        // Teste e assinatura vencem mesmo sem internet (e entre uma conferência e outra)
        if (state is ServerModuleState.Valid or ServerModuleState.Trial && m!.ValidUntil is { } until && until <= nowUtc)
        {
            state = ServerModuleState.Expired;
        }

        DateTimeOffset? validUntil = state == ServerModuleState.Trial ? m!.ValidUntil ?? snapshot.TrialEndsAt : m?.ValidUntil;
        if (state == ServerModuleState.Trial && validUntil is { } trialEnd && trialEnd <= nowUtc)
        {
            state = ServerModuleState.Expired;
        }

        LicenseKind kind = state switch
        {
            ServerModuleState.Valid => LicenseKind.Licensed,
            ServerModuleState.Trial => LicenseKind.Trial,
            ServerModuleState.DeviceLimit => LicenseKind.DeviceLimit,
            ServerModuleState.DeviceRevoked => LicenseKind.DeviceRevoked,
            _ => LicenseKind.Expired,
        };

        bool full = kind is LicenseKind.Licensed or LicenseKind.Trial;
        bool perpetual = kind == LicenseKind.Licensed && m!.ValidUntil is null;
        return new LicenseStatus(kind, full, !online, perpetual, validUntil, offlineDaysLeft, snapshot.DevicesLimit, snapshot.DevicesUsed);
    }

    private static LicenseStatus Blocked(LicenseKind kind, AccessSnapshot s) =>
        new(kind, false, true, false, null, 0, s.DevicesLimit, s.DevicesUsed);

    /// <summary>Dias de teste que faltam, arredondados para cima (igual à web).</summary>
    public static int DaysLeft(DateTimeOffset until, DateTimeOffset nowUtc) =>
        Math.Max(0, (int)Math.Ceiling((until - nowUtc).TotalDays));

    /// <summary>Texto do selo do rodapé (mesmas palavras da web).</summary>
    public static string Summary(LicenseStatus s, DateTimeOffset nowUtc, TimeZoneInfo zone)
    {
        switch (s.Kind)
        {
            case LicenseKind.SignedOut:
                return "sem conta";
            case LicenseKind.Licensed:
                return s.Perpetual || s.ValidUntil is null ? "licença vitalícia" : "assinatura até " + LocalDate(s.ValidUntil.Value, zone);
            case LicenseKind.Trial:
                int d = s.ValidUntil is { } u ? DaysLeft(u, nowUtc) : 0;
                return "teste: " + (d <= 1 ? "último dia" : d.ToString(CultureInfo.InvariantCulture) + " dias");
            case LicenseKind.DeviceLimit:
                return "limite de aparelhos";
            case LicenseKind.DeviceRevoked:
                return "aparelho bloqueado";
            case LicenseKind.NeverConfirmed:
            case LicenseKind.OfflineTooLong:
            case LicenseKind.ClockBack:
                return "conecte para confirmar · só leitura";
            default:
                return "teste encerrado · só leitura";
        }
    }

    /// <summary>Segunda informação, quando sem internet: "sem internet · confirmar em N dias"; senão vazio.</summary>
    public static string OfflineNote(LicenseStatus s)
    {
        if (!s.Offline || s.Kind == LicenseKind.SignedOut || s.OfflineDaysLeft is not { } d || d <= 0)
        {
            return "";
        }

        return "sem internet · confirmar em " + (d == 1 ? "1 dia" : d.ToString(CultureInfo.InvariantCulture) + " dias");
    }

    public static LicenseTone Tone(LicenseStatus s) => s.Kind switch
    {
        LicenseKind.Licensed => LicenseTone.Ok,
        LicenseKind.Trial => LicenseTone.Warn,
        LicenseKind.SignedOut => LicenseTone.Info,
        _ => LicenseTone.Blocked,
    };

    public static string LocalDate(DateTimeOffset utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(utc, zone).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
