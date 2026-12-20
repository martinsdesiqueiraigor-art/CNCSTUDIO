using CncStudio.Core.Account;

namespace CncStudio.App.Account;

/// <summary>
/// LICENCA-DESK-01: situação da conta no .exe. Confere no servidor ao abrir e a cada 6 h; sem internet usa a última
/// confirmação (até 7 dias). Falha de rede nunca interrompe o trabalho: só muda o que fica liberado.
/// </summary>
public sealed class AccountService(AccountApi api, SessionVault vault, Func<DateTimeOffset>? clock = null)
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);
    private AccountSession? _session;
    private bool _loaded;
    private readonly SessionGeneration _generation = new(); // LICENCA-FIX-01 S2

    public static AccountService Current { get; set; } = new(AccountApi.CreateDefault(), SessionVault.CreateDefault());

    public AccountApi Api => api;
    public SessionVault Vault => vault;

    /// <summary>Última avaliação (antes da primeira conferência: sem conta).</summary>
    public LicenseStatus Status { get; private set; } = LicenseEvaluator.Evaluate(false, null, true, DateTimeOffset.UtcNow);

    public string Email => Session?.Email ?? "";
    public DateTimeOffset? LastConfirmed { get; private set; }

    /// <summary>Avisa a tela quando a situação muda (sempre na thread que chamou CheckAsync).</summary>
    public event Action<LicenseStatus>? Changed;

    public string DeviceId => DeviceIdentity.Get(vault.Folder);

    public bool SignedIn => Session is not null;

    private AccountSession? Session
    {
        get
        {
            if (!_loaded)
            {
                _session = vault.LoadSession();
                _loaded = true;
            }

            return _session;
        }
    }

    public string Summary => LicenseEvaluator.Summary(Status, _now(), TimeZoneInfo.Local);
    public string OfflineNote => LicenseEvaluator.OfflineNote(Status);

    /// <summary>Guarda a sessão depois de Entrar ou Criar conta e confere a situação.</summary>
    public async Task<LicenseStatus> SignedInAsync(AccountSession s)
    {
        _generation.Advance(); // conferência antiga (de outra sessão) não vale mais
        _session = s;
        _loaded = true;
        vault.SaveSession(s);
        vault.LastEmail = s.Email;
        return await CheckAsync();
    }

    /// <summary>Confere no servidor; sem internet, avalia a última confirmação guardada.</summary>
    public async Task<LicenseStatus> CheckAsync()
    {
        DateTimeOffset now = _now();
        AccountSession? s = Session;
        int generation = _generation.Current; // LICENCA-FIX-01 S2: se saiu/entrou durante a espera, descarta
        if (s is null)
        {
            return Set(LicenseEvaluator.Evaluate(false, null, true, now));
        }

        try
        {
            if (s.ExpiresAt - TimeSpan.FromMinutes(1) <= now)
            {
                s = await api.RefreshAsync(s);
                if (!_generation.IsCurrent(generation))
                {
                    return Status;
                }

                _session = s;
                vault.SaveSession(s);
            }

            string json = await api.AccessAsync(s, DeviceId);
            if (!_generation.IsCurrent(generation))
            {
                return Status; // saiu da conta enquanto esperava: não grava nem libera nada
            }

            AccessSnapshot? previous = vault.LoadSnapshot();
            AccessSnapshot snap = AccessSnapshot.FromServerJson(json, now);
            if (previous is not null && previous.MaxSeen > snap.MaxSeen)
            {
                snap = snap with { MaxSeen = now }; // o servidor confirmou agora: zera a marca de relógio
            }

            vault.SaveSnapshot(snap);
            LastConfirmed = now;
            return Set(LicenseEvaluator.Evaluate(true, snap, true, now));
        }
        catch (AccountOfflineException) when (!_generation.IsCurrent(generation))
        {
            return Status;
        }
        catch (AccountApiException) when (!_generation.IsCurrent(generation))
        {
            return Status;
        }
        catch (AccountOfflineException)
        {
            AccessSnapshot? cached = vault.LoadSnapshot();
            LicenseStatus st = LicenseEvaluator.Evaluate(true, cached, false, now);
            if (cached is not null && st.Kind != LicenseKind.ClockBack)
            {
                vault.SaveSnapshot(cached.Seen(now));
            }

            LastConfirmed = cached?.CheckedAt;
            return Set(st);
        }
        catch (AccountApiException ex) when (ex.Status is 400 or 401 or 403)
        {
            // Sessão revogada ou vencida de vez: volta para Entrar (o arquivo aberto continua)
            ForgetSession();
            return Set(LicenseEvaluator.Evaluate(false, null, true, now));
        }
        catch (AccountApiException)
        {
            // Erro do servidor que não é de rede: na dúvida não libera, mas guarda a sessão
            return Set(LicenseEvaluator.Evaluate(true, null, true, now));
        }
    }

    /// <summary>Sair da conta: libera a vaga no servidor (se houver internet) e apaga a sessão deste PC.</summary>
    public async Task SignOutAsync()
    {
        if (Session is { } s)
        {
            try
            {
                if (s.ExpiresAt - TimeSpan.FromMinutes(1) <= _now())
                {
                    s = await api.RefreshAsync(s);
                }

                await api.SignOutAsync(s, DeviceId);
            }
            catch (Exception ex) when (ex is AccountOfflineException or AccountApiException)
            {
                // sem internet a vaga continua presa; o suporte libera pelo painel
            }
        }

        ForgetSession();
        Set(LicenseEvaluator.Evaluate(false, null, true, _now()));
    }

    /// <summary>Ativa um código de licença com a sessão atual e confere de novo.</summary>
    public async Task<string> ActivateAsync(string code)
    {
        AccountSession s = Session ?? throw new AccountApiException(401, "sem conta", null);
        if (s.ExpiresAt - TimeSpan.FromMinutes(1) <= _now())
        {
            s = await api.RefreshAsync(s);
            _session = s;
            vault.SaveSession(s);
        }

        (string result, int? retry) = await api.ActivateAsync(s, code, DeviceId);
        if (result == "SUCCESS")
        {
            await CheckAsync();
            return "";
        }

        return result switch
        {
            "ACTIVATION_DENIED" => "Código não encontrado ou já usado. Confira os caracteres.",
            "INVALID_REQUEST" => "Código em formato inválido.",
            "ALREADY_ACTIVE" => "Você já tem licença vitalícia.",
            "RATE_LIMITED" => "Muitas tentativas. Tente de novo em " + Math.Ceiling((retry ?? 60) / 60.0) + " min.",
            _ => "Não foi possível ativar o código.",
        };
    }

    private void ForgetSession()
    {
        _generation.Advance();
        _session = null;
        _loaded = true;
        vault.Clear();
        LastConfirmed = null;
    }

    private LicenseStatus Set(LicenseStatus st)
    {
        Status = st;
        Changed?.Invoke(st);
        return st;
    }
}
