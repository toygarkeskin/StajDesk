using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;

namespace StajDesk.Tests;

public class LoginRateLimiterTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class BrokenStore : ILoginCounterStore
    {
        public Task<(long Count, TimeSpan? Ttl)> GetAsync(string key) => throw new TimeoutException("kapalı");
        public Task<long> IncrementAsync(string key, TimeSpan window) => throw new TimeoutException("kapalı");
        public Task DeleteAsync(string key) => throw new TimeoutException("kapalı");
    }

    private static (LoginRateLimiter Limiter, Clock Clock) Make(ILoginCounterStore? primary = null)
    {
        var clock = new Clock();
        var memory = new MemoryLoginCounterStore(clock);
        return (new LoginRateLimiter(primary ?? memory, new MemoryLoginCounterStore(clock), NullLogger<LoginRateLimiter>.Instance), clock);
    }

    private static async Task Fail(LoginRateLimiter l, string email, string? ip, int times)
    {
        for (var i = 0; i < times; i++) await l.RegisterFailureAsync(email, ip);
    }

    [Fact]
    public async Task Bes_hatadan_sonra_ayni_eposta_ve_ip_kilitlenir()
    {
        var (l, _) = Make();
        await Fail(l, "a@x.com", "1.1.1.1", LoginRateLimiter.MaxAttempts - 1);
        Assert.Null(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1"));
        await Fail(l, "a@x.com", "1.1.1.1", 1);
        Assert.True(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1") > 0);
    }

    [Fact]
    public async Task Saldirganin_ip_si_hesap_sahibini_kilitlemez()
    {
        var (l, _) = Make();
        await Fail(l, "kurban@x.com", "6.6.6.6", LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync("kurban@x.com", "6.6.6.6"));
        Assert.Null(await l.GetLockSecondsAsync("kurban@x.com", "2.2.2.2"));
    }

    [Fact]
    public async Task Tek_ip_cok_hesap_denerse_ip_kilitlenir()
    {
        var (l, _) = Make();
        for (var i = 0; i < LoginRateLimiter.MaxAttemptsPerIp; i++) await l.RegisterFailureAsync($"u{i}@x.com", "9.9.9.9");
        Assert.NotNull(await l.GetLockSecondsAsync("yeni@x.com", "9.9.9.9"));
        Assert.Null(await l.GetLockSecondsAsync("yeni@x.com", "3.3.3.3"));
    }

    [Fact]
    public async Task Ip_siniri_sifirsa_kapalidir_ve_ortak_ip_herkesi_kilitlemez()
    {
        var clock = new Clock();
        var l = new LoginRateLimiter(new MemoryLoginCounterStore(clock), new MemoryLoginCounterStore(clock), NullLogger<LoginRateLimiter>.Instance, maxAttemptsPerIp: 0);
        // Docker geliştirme: herkes aynı ağ geçidi IP'sinden görünür
        for (var i = 0; i < LoginRateLimiter.MaxAttemptsPerIp * 2; i++) await l.RegisterFailureAsync($"u{i}@x.com", "172.18.0.1");
        Assert.Null(await l.GetLockSecondsAsync("masum@x.com", "172.18.0.1"));
        // e-posta+IP sayacı yine çalışır
        await Fail(l, "hedef@x.com", "172.18.0.1", LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync("hedef@x.com", "172.18.0.1"));
    }

    [Fact]
    public async Task Dagitik_denemede_hesap_ust_sinirda_kilitlenir()
    {
        var (l, _) = Make();
        for (var i = 0; i < LoginRateLimiter.MaxAttemptsPerEmail; i++) await l.RegisterFailureAsync("a@x.com", $"10.0.0.{i}");
        Assert.NotNull(await l.GetLockSecondsAsync("a@x.com", "10.0.1.1"));
    }

    [Fact]
    public async Task Basarili_giris_yalnizca_o_kisinin_sayacini_sifirlar()
    {
        var (l, _) = Make();
        await Fail(l, "a@x.com", "1.1.1.1", LoginRateLimiter.MaxAttempts);
        await l.ResetAsync("a@x.com", "1.1.1.1");
        Assert.Null(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public async Task Sure_dolunca_kilit_acilir()
    {
        var (l, clock) = Make();
        await Fail(l, "a@x.com", "1.1.1.1", LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1"));
        clock.Now += LoginRateLimiter.Window + TimeSpan.FromSeconds(1);
        Assert.Null(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public async Task Eposta_buyuk_kucuk_harf_ve_bosluktan_etkilenmez()
    {
        var (l, _) = Make();
        await Fail(l, "A@X.com", "1.1.1.1", LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync(" a@x.COM ", "1.1.1.1"));
    }

    [Fact]
    public async Task Redis_kapaliyken_sinir_bellekte_calismaya_devam_eder()
    {
        var (l, _) = Make(new BrokenStore());
        await Fail(l, "a@x.com", "1.1.1.1", LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync("a@x.com", "1.1.1.1"));
    }

    [Fact]
    public async Task Ip_bilinmiyorsa_ortak_kovaya_yazilir()
    {
        var (l, _) = Make();
        await Fail(l, "a@x.com", null, LoginRateLimiter.MaxAttempts);
        Assert.NotNull(await l.GetLockSecondsAsync("a@x.com", null));
    }
}
