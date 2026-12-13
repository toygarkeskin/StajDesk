using System.Collections.Concurrent;
using StackExchange.Redis;

namespace StajDesk.Api.Common;

/// <summary>Hatalı giriş sayaçlarının deposu (Redis; Redis yokken süreç içi bellek).</summary>
public interface ILoginCounterStore
{
    Task<(long Count, TimeSpan? Ttl)> GetAsync(string key);
    /// <summary>Sayacı artırır; ilk artışta süreyi başlatır.</summary>
    Task<long> IncrementAsync(string key, TimeSpan window);
    Task DeleteAsync(string key);
}

public sealed class RedisLoginCounterStore(IConnectionMultiplexer redis) : ILoginCounterStore
{
    public async Task<(long Count, TimeSpan? Ttl)> GetAsync(string key)
    {
        var db = redis.GetDatabase();
        var count = (long?)await db.StringGetAsync(key) ?? 0;
        return (count, count == 0 ? null : await db.KeyTimeToLiveAsync(key));
    }

    public async Task<long> IncrementAsync(string key, TimeSpan window)
    {
        var db = redis.GetDatabase();
        var count = await db.StringIncrementAsync(key);
        // Yalnızca süresi olmayan anahtara süre verilir: ilk artışta süre yazılamadıysa sonraki deneme onarır,
        // yoksa sayaç hiç silinmez ve kilit kalıcı olurdu.
        await db.KeyExpireAsync(key, window, ExpireWhen.HasNoExpiry);
        return count;
    }

    public Task DeleteAsync(string key) => redis.GetDatabase().KeyDeleteAsync(key);
}

/// <summary>Tek süreçlik sayaç; Redis erişilemezken koruma tamamen kalkmasın diye yedek olarak kullanılır.</summary>
public sealed class MemoryLoginCounterStore(TimeProvider clock) : ILoginCounterStore
{
    private readonly ConcurrentDictionary<string, (long Count, DateTimeOffset Expires)> items = new();

    public Task<(long Count, TimeSpan? Ttl)> GetAsync(string key)
    {
        var now = clock.GetUtcNow();
        if (items.TryGetValue(key, out var v) && v.Expires > now) return Task.FromResult((v.Count, (TimeSpan?)(v.Expires - now)));
        items.TryRemove(key, out _);
        return Task.FromResult((0L, (TimeSpan?)null));
    }

    public Task<long> IncrementAsync(string key, TimeSpan window)
    {
        var now = clock.GetUtcNow();
        if (items.Count > 10_000)
            foreach (var k in items.Where(i => i.Value.Expires <= now).Select(i => i.Key).ToList()) items.TryRemove(k, out _);
        var updated = items.AddOrUpdate(key, _ => (1, now + window), (_, old) => old.Expires > now ? (old.Count + 1, old.Expires) : (1, now + window));
        return Task.FromResult(updated.Count);
    }

    public Task DeleteAsync(string key)
    {
        items.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Hatalı giriş sınırı, üç sayaçla:
/// <list type="bullet">
/// <item>e-posta + IP: 5 dakikada 5 hata. Saldırgan yalnızca kendi IP'sinden o hesaba girişi kapatır; hesap sahibi etkilenmez.</item>
/// <item>IP: 5 dakikada 30 hata (<c>Auth:RateLimit:MaxAttemptsPerIp</c>; 0 = kapalı). Tek adresten birçok hesabı denemeyi (parola püskürtme) keser.
/// İstemci IP'si çözülemeyen kurulumda (ör. Docker geliştirme: herkes ağ geçidi adresinden görünür) herkes tek sayaç paylaşır; orada 0 verilir.</item>
/// <item>e-posta (tüm IP'ler): 15 dakikada 25 hata. Dağıtık denemeye karşı üst sınır; eşiği yüksek tutulur ki tek kişi başkasını kolayca kilitleyemesin.</item>
/// </list>
/// Redis erişilemezse sayaçlar süreç içi belleğe düşer (koruma kalkmaz, yalnızca çok kopyalı kurulumda kopya başına sayılır).
/// </summary>
public class LoginRateLimiter(ILoginCounterStore primary, ILoginCounterStore fallback, ILogger<LoginRateLimiter> logger, int maxAttemptsPerIp = LoginRateLimiter.MaxAttemptsPerIp)
{
    public const int MaxAttempts = 5;
    public const int MaxAttemptsPerIp = 30;
    public const int MaxAttemptsPerEmail = 25;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan EmailWindow = TimeSpan.FromMinutes(15);

    private const string Prefix = "stajdesk:ratelimit:login:";
    private static string Norm(string email) => email.Trim().ToLowerInvariant();
    private static string NormIp(string? ip) => string.IsNullOrWhiteSpace(ip) ? "unknown" : ip.Trim();
    private static string PairKey(string email, string? ip) => $"{Prefix}pair:{Norm(email)}|{NormIp(ip)}";
    private static string IpKey(string? ip) => $"{Prefix}ip:{NormIp(ip)}";
    private static string EmailKey(string email) => $"{Prefix}{Norm(email)}";

    public async Task<int?> GetLockSecondsAsync(string email, string? ip)
    {
        int? longest = null;
        foreach (var (key, max, window) in Counters(email, ip))
        {
            var (count, ttl) = await RunAsync(s => s.GetAsync(key));
            if (count < max) continue;
            var secs = (int)Math.Ceiling((ttl ?? window).TotalSeconds);
            longest = Math.Max(longest ?? 0, secs);
        }
        return longest;
    }

    /// <summary>Üç sayacı da artırır; e-posta + IP sayacını döner.</summary>
    public async Task<long> RegisterFailureAsync(string email, string? ip)
    {
        long pair = 0;
        foreach (var (key, _, window) in Counters(email, ip))
        {
            var n = await RunAsync(s => s.IncrementAsync(key, window));
            if (pair == 0) pair = n; // ilk sayaç e-posta + IP
        }
        return pair;
    }

    /// <summary>Başarılı girişte yalnızca bu kişinin e-posta + IP sayacı sıfırlanır; IP ve hesap sayaçları süreyle düşer.</summary>
    public async Task ResetAsync(string email, string? ip)
    {
        var key = PairKey(email, ip);
        await RunAsync(async s => { await s.DeleteAsync(key); return 0; });
    }

    private IEnumerable<(string Key, int Max, TimeSpan Window)> Counters(string email, string? ip)
    {
        yield return (PairKey(email, ip), MaxAttempts, Window); // her zaman ilk: RegisterFailureAsync bunu döner
        if (maxAttemptsPerIp > 0) yield return (IpKey(ip), maxAttemptsPerIp, Window);
        yield return (EmailKey(email), MaxAttemptsPerEmail, EmailWindow);
    }

    private async Task<T> RunAsync<T>(Func<ILoginCounterStore, Task<T>> op)
    {
        try { return await op(primary); }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Giriş sayaçları Redis yerine bellekte tutuluyor (Redis erişilemiyor): {Error}", ex.Message);
            return await op(fallback);
        }
    }
}
