using CncStudio.Core.Account;

namespace CncStudio.Core.Tests;

/// <summary>LICENCA-DESK-01 S1: situação da licença no .exe a partir da resposta de platform_access_v1.</summary>
public class LicenseEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static string Server(string codeState, string? validUntil, string? trialEnds = "2027-01-17T12:00:00Z") =>
        "{\"modules\":{\"code\":{\"state\":\"" + codeState + "\",\"has_access\":true"
        + (validUntil is null ? "" : ",\"valid_until\":\"" + validUntil + "\"")
        + "},\"academy\":{\"state\":\"EXPIRED\"}},"
        + (trialEnds is null ? "" : "\"trial\":{\"ends_at\":\"" + trialEnds + "\"},")
        + "\"devices\":{\"limit\":2,\"used\":1}}";

    private static LicenseStatus Online(string json) =>
        LicenseEvaluator.Evaluate(true, AccessSnapshot.FromServerJson(json, Now), online: true, Now);

    [Fact]
    public void TrialShowsDaysLeftAndFullAccess()
    {
        LicenseStatus s = Online(Server("TRIAL", "2027-01-17T12:00:00Z"));
        Assert.Equal(LicenseKind.Trial, s.Kind);
        Assert.True(s.FullAccess);
        Assert.Equal("teste: 30 dias", LicenseEvaluator.Summary(s, Now, Utc));
        Assert.Equal(LicenseTone.Warn, LicenseEvaluator.Tone(s));
        Assert.Equal(2, s.DevicesLimit);
        Assert.Equal(1, s.DevicesUsed);
    }

    [Fact]
    public void TrialWithoutModuleDateUsesTrialEnd()
    {
        LicenseStatus s = Online(Server("TRIAL", null, "2026-12-19T06:00:00Z"));
        Assert.Equal(LicenseKind.Trial, s.Kind);
        Assert.Equal("teste: último dia", LicenseEvaluator.Summary(s, Now, Utc));
    }

    [Fact]
    public void PerpetualLicenseIsLifetime()
    {
        LicenseStatus s = Online(Server("VALID", null));
        Assert.Equal(LicenseKind.Licensed, s.Kind);
        Assert.True(s.Perpetual);
        Assert.Equal("licença vitalícia", LicenseEvaluator.Summary(s, Now, Utc));
        Assert.Equal(LicenseTone.Ok, LicenseEvaluator.Tone(s));
    }

    [Fact]
    public void SubscriptionShowsEndDate()
    {
        LicenseStatus s = Online(Server("VALID", "2027-06-30T03:00:00Z"));
        Assert.False(s.Perpetual);
        Assert.Equal("assinatura até 30/06/2027", LicenseEvaluator.Summary(s, Now, Utc));
    }

    [Fact]
    public void ExpiredIsReadOnly()
    {
        LicenseStatus s = Online(Server("EXPIRED", null));
        Assert.Equal(LicenseKind.Expired, s.Kind);
        Assert.True(s.ReadOnly);
        Assert.Equal("teste encerrado · só leitura", LicenseEvaluator.Summary(s, Now, Utc));
    }

    [Fact]
    public void UnknownStateOrMissingCodeModuleDoesNotUnlock()
    {
        Assert.True(Online(Server("ALGO_NOVO", null)).ReadOnly);
        LicenseStatus s = Online("{\"modules\":{\"academy\":{\"state\":\"VALID\"}}}");
        Assert.Equal(LicenseKind.Expired, s.Kind);
    }

    [Fact]
    public void DeviceLimitAndRevokedBlock()
    {
        LicenseStatus limit = Online(Server("DEVICE_LIMIT", null));
        Assert.Equal(LicenseKind.DeviceLimit, limit.Kind);
        Assert.True(limit.ReadOnly);
        Assert.Equal("limite de aparelhos", LicenseEvaluator.Summary(limit, Now, Utc));
        Assert.Equal(LicenseKind.DeviceRevoked, Online(Server("DEVICE_REVOKED", null)).Kind);
    }

    [Fact]
    public void SignedOutHasNoAccess()
    {
        LicenseStatus s = LicenseEvaluator.Evaluate(false, null, online: true, Now);
        Assert.Equal(LicenseKind.SignedOut, s.Kind);
        Assert.True(s.ReadOnly);
        Assert.Equal("sem conta", LicenseEvaluator.Summary(s, Now, Utc));
    }

    [Fact]
    public void OfflineWithinSevenDaysKeepsAccessAndCountsDown()
    {
        AccessSnapshot cached = AccessSnapshot.FromServerJson(Server("VALID", null), Now);
        DateTimeOffset later = Now.AddDays(2).AddHours(1);
        LicenseStatus s = LicenseEvaluator.Evaluate(true, cached, online: false, later);
        Assert.Equal(LicenseKind.Licensed, s.Kind);
        Assert.True(s.FullAccess);
        Assert.True(s.Offline);
        Assert.Equal("sem internet · confirmar em 5 dias", LicenseEvaluator.OfflineNote(s));
    }

    [Fact]
    public void OfflineMoreThanSevenDaysIsReadOnly()
    {
        AccessSnapshot cached = AccessSnapshot.FromServerJson(Server("VALID", null), Now);
        LicenseStatus s = LicenseEvaluator.Evaluate(true, cached, online: false, Now.AddDays(7).AddMinutes(1));
        Assert.Equal(LicenseKind.OfflineTooLong, s.Kind);
        Assert.True(s.ReadOnly);
        Assert.Equal("conecte para confirmar · só leitura", LicenseEvaluator.Summary(s, Now, Utc));
    }

    [Fact]
    public void TrialExpiresWhileOffline()
    {
        AccessSnapshot cached = AccessSnapshot.FromServerJson(Server("TRIAL", "2026-12-20T12:00:00Z"), Now);
        LicenseStatus s = LicenseEvaluator.Evaluate(true, cached, online: false, Now.AddDays(3));
        Assert.Equal(LicenseKind.Expired, s.Kind);
    }

    [Fact]
    public void ClockTurnedBackAsksForConnection()
    {
        AccessSnapshot cached = AccessSnapshot.FromServerJson(Server("VALID", null), Now).Seen(Now.AddDays(3));
        LicenseStatus s = LicenseEvaluator.Evaluate(true, cached, online: false, Now.AddDays(1));
        Assert.Equal(LicenseKind.ClockBack, s.Kind);
        Assert.True(s.ReadOnly);

        // Poucos minutos para trás (acerto do relógio) não acusam
        Assert.Equal(LicenseKind.Licensed, LicenseEvaluator.Evaluate(true, cached, online: false, Now.AddDays(3).AddMinutes(-5)).Kind);
    }

    [Fact]
    public void OfflineWithoutCacheIsNeverConfirmed()
    {
        LicenseStatus s = LicenseEvaluator.Evaluate(true, null, online: false, Now);
        Assert.Equal(LicenseKind.NeverConfirmed, s.Kind);
        Assert.True(s.ReadOnly);
    }

    [Fact]
    public void SeenNeverGoesBack()
    {
        AccessSnapshot a = AccessSnapshot.FromServerJson(Server("VALID", null), Now).Seen(Now.AddDays(2));
        Assert.Equal(Now.AddDays(2), a.Seen(Now.AddDays(1)).MaxSeen);
    }

    [Fact]
    public void CacheRoundTrips()
    {
        AccessSnapshot a = AccessSnapshot.FromServerJson(Server("TRIAL", "2027-01-17T12:00:00Z"), Now).Seen(Now.AddHours(5));
        AccessSnapshot? b = AccessSnapshot.FromCacheJson(a.ToCacheJson());
        Assert.NotNull(b);
        Assert.Equal(a.CheckedAt, b.CheckedAt);
        Assert.Equal(a.MaxSeen, b.MaxSeen);
        Assert.Equal(a.TrialEndsAt, b.TrialEndsAt);
        Assert.Equal(a.DevicesLimit, b.DevicesLimit);
        Assert.Equal(a.Modules["code"], b.Modules["code"]);
        Assert.Equal(ServerModuleState.Expired, b.Modules["academy"].State);
    }

    [Theory]
    [InlineData("")]
    [InlineData("lixo")]
    [InlineData("{\"v\":1}")]
    [InlineData("{\"v\":2,\"checked_at\":\"2026-12-18T12:00:00Z\",\"max_seen\":\"2026-12-18T12:00:00Z\"}")]
    public void BrokenCacheIsIgnored(string json) => Assert.Null(AccessSnapshot.FromCacheJson(json));
}

/// <summary>LICENCA-DESK-01 S2: o registro de erros nunca leva token nem senha.</summary>
public class SecretRedactorTests
{
    [Fact]
    public void HidesJwtBearerAndJsonSecrets()
    {
        string text = "Authorization: Bearer abc.def.ghi\n"
            + "token eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NSJ9.c2lnbmF0dXJh fim\n"
            + "{\"email\":\"a@b.com\",\"password\":\"segredo123\",\"refresh_token\":\"r-xyz\"}";
        string r = SecretRedactor.Redact(text);
        Assert.DoesNotContain("abc.def.ghi", r);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", r);
        Assert.DoesNotContain("segredo123", r);
        Assert.DoesNotContain("r-xyz", r);
        Assert.Contains("a@b.com", r);
        Assert.Contains(" fim", r);
    }

    [Fact]
    public void OrdinaryTextIsUnchanged()
    {
        const string text = "NullReferenceException em LatheJobView.ValidarProps\n  em CncStudio.App.Modules.LatheJobView.BuildProps()";
        Assert.Equal(text, SecretRedactor.Redact(text));
    }
}
