using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CncStudio.Core.Account;

/// <summary>Estado de um módulo como o servidor devolve (platform_access_v1).</summary>
public enum ServerModuleState
{
    Valid,
    Trial,
    Expired,
    DeviceLimit,
    DeviceRevoked,
}

/// <summary>Um módulo na resposta do servidor: estado e datas (null = sem fim ou não informado).</summary>
public sealed record ModuleSnapshot(ServerModuleState State, DateTimeOffset? ValidUntil, DateTimeOffset? UpdatesUntil);

/// <summary>
/// LICENCA-DESK-01: última situação da conta confirmada pelo servidor, com a hora em que foi confirmada
/// (relógio deste PC) e a maior hora já vista (para notar relógio voltado para trás).
/// Lê a resposta de <c>platform_access_v1</c>, a mesma que a web usa, e grava/lê o cache local.
/// </summary>
public sealed record AccessSnapshot(
    IReadOnlyDictionary<string, ModuleSnapshot> Modules,
    DateTimeOffset? TrialEndsAt,
    int? DevicesLimit,
    int? DevicesUsed,
    DateTimeOffset CheckedAt,
    DateTimeOffset MaxSeen)
{
    /// <summary>Lê a resposta de platform_access_v1. Campo ausente fica ausente (null), sem valor inventado.</summary>
    public static AccessSnapshot FromServerJson(string json, DateTimeOffset nowUtc)
    {
        JsonNode? root = JsonNode.Parse(json);
        var modules = new Dictionary<string, ModuleSnapshot>(StringComparer.Ordinal);
        if (root?["modules"] is JsonObject mods)
        {
            foreach ((string slug, JsonNode? m) in mods)
            {
                if (m is JsonObject o)
                {
                    modules[slug] = new ModuleSnapshot(
                        ParseState(Str(o["state"])),
                        Date(o["valid_until"]),
                        Date(o["updates_until"]));
                }
            }
        }

        return new AccessSnapshot(
            modules,
            Date(root?["trial"]?["ends_at"]),
            Int(root?["devices"]?["limit"]),
            Int(root?["devices"]?["used"]),
            nowUtc,
            nowUtc);
    }

    /// <summary>Estado desconhecido vira Expired: na dúvida, não libera.</summary>
    public static ServerModuleState ParseState(string? s) => s switch
    {
        "VALID" => ServerModuleState.Valid,
        "TRIAL" => ServerModuleState.Trial,
        "DEVICE_LIMIT" => ServerModuleState.DeviceLimit,
        "DEVICE_REVOKED" => ServerModuleState.DeviceRevoked,
        _ => ServerModuleState.Expired,
    };

    /// <summary>Mesma situação, com a maior hora já vista atualizada (nunca diminui).</summary>
    public AccessSnapshot Seen(DateTimeOffset nowUtc) => nowUtc > MaxSeen ? this with { MaxSeen = nowUtc } : this;

    // ───────────── Cache local (o App cifra este texto com DPAPI) ─────────────

    public string ToCacheJson()
    {
        var mods = new JsonObject();
        foreach ((string slug, ModuleSnapshot m) in Modules)
        {
            mods[slug] = new JsonObject
            {
                ["state"] = StateName(m.State),
                ["valid_until"] = Iso(m.ValidUntil),
                ["updates_until"] = Iso(m.UpdatesUntil),
            };
        }

        var root = new JsonObject
        {
            ["v"] = 1,
            ["modules"] = mods,
            ["trial_ends_at"] = Iso(TrialEndsAt),
            ["devices_limit"] = DevicesLimit,
            ["devices_used"] = DevicesUsed,
            ["checked_at"] = Iso(CheckedAt),
            ["max_seen"] = Iso(MaxSeen),
        };
        return root.ToJsonString();
    }

    /// <summary>Lê o cache; null se estiver ilegível ou incompleto (aí vale como "nunca confirmado").</summary>
    public static AccessSnapshot? FromCacheJson(string json)
    {
        try
        {
            JsonNode? root = JsonNode.Parse(json);
            if (root is null || Int(root["v"]) != 1 || Date(root["checked_at"]) is not { } checkedAt || Date(root["max_seen"]) is not { } maxSeen)
            {
                return null;
            }

            var modules = new Dictionary<string, ModuleSnapshot>(StringComparer.Ordinal);
            if (root["modules"] is JsonObject mods)
            {
                foreach ((string slug, JsonNode? m) in mods)
                {
                    if (m is JsonObject o)
                    {
                        modules[slug] = new ModuleSnapshot(ParseState(Str(o["state"])), Date(o["valid_until"]), Date(o["updates_until"]));
                    }
                }
            }

            return new AccessSnapshot(modules, Date(root["trial_ends_at"]), Int(root["devices_limit"]), Int(root["devices_used"]), checkedAt, maxSeen);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string StateName(ServerModuleState s) => s switch
    {
        ServerModuleState.Valid => "VALID",
        ServerModuleState.Trial => "TRIAL",
        ServerModuleState.DeviceLimit => "DEVICE_LIMIT",
        ServerModuleState.DeviceRevoked => "DEVICE_REVOKED",
        _ => "EXPIRED",
    };

    private static string? Str(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static int? Int(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue(out int i) ? i : null;

    private static DateTimeOffset? Date(JsonNode? n) =>
        Str(n) is { } s && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset d)
            ? d.ToUniversalTime()
            : null;

    private static string? Iso(DateTimeOffset? d) => d?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
}
