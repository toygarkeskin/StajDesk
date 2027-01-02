using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace StajDesk.Api.Common;

/// <summary>
/// Devre dışı bırakılan kullanıcının henüz süresi dolmamış erişim belirteçlerini (JWT) anında geçersiz kılar.
/// Refresh token'lar zaten veritabanında iptal edilir; bu, erişim belirtecinin ömrü (varsayılan 15 dk) boyunca açık kalan pencereyi kapatır.
/// </summary>
public interface ISessionRevocation
{
    /// <summary>Bu kullanıcı için <paramref name="at"/> anından önce üretilmiş tüm belirteçler geçersizdir.</summary>
    Task RevokeAsync(Guid userId, DateTime at);
    /// <summary>Hesap yeniden etkinleştirildi: işareti kaldırır (yeni girişlerin belirteçleri zaten işaretten sonradır).</summary>
    Task ClearAsync(Guid userId);
    /// <summary>Belirteç, iptal anından önce mi üretilmiş? İşaret yoksa false.</summary>
    Task<bool> IsRevokedAsync(Guid userId, DateTime issuedAt);
}

/// <summary>Redis uygulaması. İşaret, bir erişim belirtecinin en uzun ömründen biraz uzun yaşar; sonra kendiliğinden silinir. Redis erişilemezse istek engellenmez (uyarı günlüğe yazılır): refresh token iptali yine geçerlidir.</summary>
public sealed class RedisSessionRevocation(IConnectionMultiplexer redis, IOptions<JwtOptions> jwt, ILogger<RedisSessionRevocation> logger) : ISessionRevocation
{
    /// <summary>İptal, açık anlık bildirim bağlantılarını da kapatsın diye bu kanaldan bütün API kopyalarına duyurulur.</summary>
    public const string Channel = "stajdesk:session-revoked";

    private static string Key(Guid id) => $"stajdesk:session:revoked:{id:N}";
    private TimeSpan Ttl => TimeSpan.FromMinutes(jwt.Value.AccessTokenMinutes + 2);

    public async Task RevokeAsync(Guid userId, DateTime at)
    {
        var until = new DateTimeOffset(at, TimeSpan.Zero).ToUnixTimeSeconds();
        try
        {
            await redis.GetDatabase().StringSetAsync(Key(userId), until, Ttl);
            await redis.GetSubscriber().PublishAsync(RedisChannel.Literal(Channel), $"{userId:N}:{until}");
        }
        catch (Exception e) { logger.LogWarning(e, "Oturum iptal işareti yazılamadı {UserId}", userId); }
    }

    public async Task ClearAsync(Guid userId)
    {
        try { await redis.GetDatabase().KeyDeleteAsync(Key(userId)); }
        catch (Exception e) { logger.LogWarning(e, "Oturum iptal işareti silinemedi {UserId}", userId); }
    }

    public async Task<bool> IsRevokedAsync(Guid userId, DateTime issuedAt)
    {
        try
        {
            var v = await redis.GetDatabase().StringGetAsync(Key(userId));
            // iat saniye hassasiyetindedir: iptalle aynı saniyede üretilen belirteç de geçersiz sayılır (güvenli taraf).
            // Hesap yeniden etkinleştirilince işaret silindiği için yeni girişler bundan etkilenmez.
            return v.HasValue && (long)v >= new DateTimeOffset(issuedAt, TimeSpan.Zero).ToUnixTimeSeconds();
        }
        catch (Exception e) { logger.LogWarning(e, "Oturum iptal işareti okunamadı {UserId}", userId); return false; }
    }
}
