using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace CncStudio.App.Account;

/// <summary>Sem conexão com o servidor (rede, DNS, tempo esgotado).</summary>
public sealed class AccountOfflineException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>O servidor respondeu com erro (senha errada, e-mail não confirmado, sessão vencida...).</summary>
public sealed class AccountApiException(int status, string message, string? code) : Exception(message)
{
    public int Status { get; } = status;
    public string? Code { get; } = code;
}

/// <summary>Sessão da conta: tokens do Supabase. Nunca guarda a senha.</summary>
public sealed record AccountSession(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt, string Email);

/// <summary>
/// LICENCA-DESK-01: fala com o Supabase "Casillas", o mesmo da web (account.js): mesmas rotas, mesma chave
/// publicável (pública, pode ficar no app). Nenhuma chave secreta aqui: quem decide teste e licença é o servidor.
/// </summary>
public sealed class AccountApi(HttpClient http)
{
    public const string BaseUrl = "https://maayjshlsxvxtrgjpcep.supabase.co"; // projeto "Casillas": conta única da plataforma
    public const string PublishableKey = "sb_publishable_1p4-6-tNmiBhz0edN-UQDQ_sbwJwABo"; // chave pública (a mesma do account.js)

    /// <summary>Onde o link do e-mail (confirmar conta, senha nova) leva: o Code web, que já trata os dois casos.</summary>
    public const string WebReturnUrl = "https://code.casillas.com.br/";

    public static AccountApi CreateDefault() => new(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });

    public async Task<AccountSession> SignInAsync(string email, string password)
    {
        JsonNode data = await CallAsync("/auth/v1/token?grant_type=password", new JsonObject { ["email"] = email, ["password"] = password });
        return ToSession(data, email);
    }

    /// <summary>Cria a conta. Devolve a sessão se o servidor já entrou; null se falta confirmar o e-mail.</summary>
    public async Task<AccountSession?> SignUpAsync(string email, string password, string fullName)
    {
        JsonNode data = await CallAsync("/auth/v1/signup?redirect_to=" + Uri.EscapeDataString(WebReturnUrl), new JsonObject
        {
            ["email"] = email,
            ["password"] = password,
            ["data"] = new JsonObject { ["full_name"] = fullName },
        });
        return data["access_token"] is null ? null : ToSession(data, email);
    }

    /// <summary>Reenvia o e-mail de confirmação.</summary>
    public Task ResendConfirmationAsync(string email) =>
        CallAsync("/auth/v1/resend?redirect_to=" + Uri.EscapeDataString(WebReturnUrl), new JsonObject { ["type"] = "signup", ["email"] = email });

    /// <summary>"Esqueci a senha": o link do e-mail abre o Code web, onde a senha nova é criada.</summary>
    public Task RecoverAsync(string email) =>
        CallAsync("/auth/v1/recover?redirect_to=" + Uri.EscapeDataString(WebReturnUrl), new JsonObject { ["email"] = email });

    public async Task<AccountSession> RefreshAsync(AccountSession s)
    {
        JsonNode data = await CallAsync("/auth/v1/token?grant_type=refresh_token", new JsonObject { ["refresh_token"] = s.RefreshToken });
        return ToSession(data, s.Email);
    }

    /// <summary>Situação da conta neste aparelho (registra o aparelho se houver vaga). Devolve o JSON cru.</summary>
    public async Task<string> AccessAsync(AccountSession s, string deviceId) =>
        (await CallAsync("/rest/v1/rpc/platform_access_v1", new JsonObject { ["p_device_id"] = deviceId }, s.AccessToken)).ToJsonString();

    /// <summary>Ativa um código de licença. Devolve o resultado do servidor (SUCCESS, ACTIVATION_DENIED...).</summary>
    public async Task<(string Result, int? RetryAfterSeconds)> ActivateAsync(AccountSession s, string code, string deviceId)
    {
        JsonNode r = await CallAsync("/rest/v1/rpc/platform_activate_v1", new JsonObject { ["p_license_code"] = code, ["p_device_id"] = deviceId }, s.AccessToken);
        string result = r["result"] is JsonValue v && v.TryGetValue(out string? t) ? t : "";
        int? retry = r["retry_after_seconds"] is JsonValue w && w.TryGetValue(out int sec) ? sec : null;
        return (result, retry);
    }

    /// <summary>"Sair da conta": libera a vaga deste aparelho e encerra a sessão no servidor.</summary>
    public async Task SignOutAsync(AccountSession s, string deviceId)
    {
        await CallAsync("/rest/v1/rpc/platform_release_device_v1", new JsonObject { ["p_device_id"] = deviceId }, s.AccessToken);
        try
        {
            await CallAsync("/auth/v1/logout", null, s.AccessToken);
        }
        catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
        {
            // a vaga já foi liberada; a sessão some do PC de qualquer jeito (LICENCA-FIX-01: também sem internet)
        }
    }

    private static AccountSession ToSession(JsonNode data, string email)
    {
        string access = (string?)data["access_token"] ?? throw new AccountApiException(0, "resposta sem token", null);
        string refresh = (string?)data["refresh_token"] ?? throw new AccountApiException(0, "resposta sem token", null);
        DateTimeOffset expires = data["expires_at"] is JsonValue e && e.TryGetValue(out long at)
            ? DateTimeOffset.FromUnixTimeSeconds(at)
            : DateTimeOffset.UtcNow.AddSeconds(data["expires_in"] is JsonValue i && i.TryGetValue(out int sec) ? sec : 3600);
        return new AccountSession(access, refresh, expires, email);
    }

    private async Task<JsonNode> CallAsync(string path, JsonObject? body, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + path);
        request.Headers.Add("apikey", PublishableKey);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Content = new StringContent(body?.ToJsonString() ?? "{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        string text;
        try
        {
            response = await http.SendAsync(request);
            text = await response.Content.ReadAsStringAsync();
        }
        catch (HttpRequestException ex)
        {
            throw new AccountOfflineException("sem conexão", ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new AccountOfflineException("sem resposta do servidor", ex);
        }

        using (response)
        {
            JsonNode? data = null;
            try
            {
                data = text.Length == 0 ? null : JsonNode.Parse(text);
            }
            catch (System.Text.Json.JsonException)
            {
                // resposta não é JSON: fica a mensagem genérica
            }

            if (!response.IsSuccessStatusCode)
            {
                string message = Text(data, "msg") ?? Text(data, "error_description") ?? Text(data, "message") ?? Text(data, "error") ?? "erro " + (int)response.StatusCode;
                string? code = Text(data, "error_code") ?? Text(data, "code");
                if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
                {
                    throw new AccountOfflineException("servidor indisponível");
                }

                throw new AccountApiException((int)response.StatusCode, message, code);
            }

            return data ?? new JsonObject();
        }
    }

    private static string? Text(JsonNode? n, string key) =>
        n is JsonObject o && o[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    /// <summary>Mensagem em português para a tela (mesmas frases da web).</summary>
    public static string Translate(Exception error)
    {
        if (error is AccountOfflineException)
        {
            return "Sem conexão com a internet. Tente de novo quando estiver on-line.";
        }

        string m = error.Message.ToLowerInvariant();
        int status = error is AccountApiException a ? a.Status : 0;
        if (m.Contains("invalid login", StringComparison.Ordinal)) return "E-mail ou senha incorretos.";
        if (m.Contains("not confirmed", StringComparison.Ordinal)) return "Falta confirmar o e-mail: abra a mensagem que enviamos e toque no link.";
        if (m.Contains("already registered", StringComparison.Ordinal) || m.Contains("already been registered", StringComparison.Ordinal)) return "Este e-mail já tem conta. Use \"Entrar\".";
        if (m.Contains("password should be", StringComparison.Ordinal) || m.Contains("weak", StringComparison.Ordinal)) return "A senha precisa ter pelo menos 6 caracteres.";
        if (m.Contains("rate limit", StringComparison.Ordinal) || m.Contains("too many", StringComparison.Ordinal) || status == 429) return "Muitas tentativas seguidas. Espere alguns minutos e tente de novo.";
        if (m.Contains("valid email", StringComparison.Ordinal) || m.Contains("invalid email", StringComparison.Ordinal)) return "Confira o e-mail digitado.";
        return "Não deu certo: " + error.Message;
    }
}
