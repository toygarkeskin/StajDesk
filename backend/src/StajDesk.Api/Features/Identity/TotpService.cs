using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Security;

namespace StajDesk.Api.Features;

public record TotpStatusDto(bool Enabled, DateTime? ConfirmedAt, int RecoveryCodesLeft);

/// <summary>Kurulum bilgisi: anahtar yalnızca bu yanıtta görünür.</summary>
public record TotpSetupDto(string Secret, string Uri);

/// <summary>Yedek kodlar yalnızca üretildikleri yanıtta düz görünür.</summary>
public record TotpRecoveryCodesDto(IReadOnlyList<string> Codes);

public record TotpPasswordRequest(string CurrentPassword);

public record TotpConfirmRequest(string Code);

/// <summary>
/// Doğrulama uygulaması (TOTP) ile iki adımlı giriş. Açıkken girişin ikinci adımında e-posta kodu yerine uygulama kodu istenir.
/// Kurallar: açma, kapatma ve yedek kod yenileme mevcut parolayı ister; bir kod yalnızca bir kez kullanılır;
/// hatalı denemeler hem giriş adımı hem kullanıcı bazında sınırlıdır; yedek kodların yalnızca özeti saklanır.
/// </summary>
public class TotpService(AppDbContext db, IPasswordHasher<User> hasher, LoginRateLimiter limiter, TimeProvider clock, ILogger<TotpService> logger)
{
    public const int RecoveryCodeCount = 10;
    private const int RecoveryCodeBytes = 10; // 80 bit: özetin kaba kuvvetle çözülmesi pratik değildir
    private const int MaxAttempts = 5;
    private static readonly TimeSpan SetupTtl = TimeSpan.FromMinutes(15), ChallengeTtl = TimeSpan.FromMinutes(5);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<TotpStatusDto> StatusAsync(Guid userId, CancellationToken ct)
    {
        var confirmedAt = await db.TotpCredentials.AsNoTracking().Where(t => t.UserId == userId).Select(t => t.ConfirmedAt).FirstOrDefaultAsync(ct);
        var left = confirmedAt is null ? 0 : await db.TotpRecoveryCodes.CountAsync(c => c.UserId == userId, ct);
        return new TotpStatusDto(confirmedAt is not null, confirmedAt, left);
    }

    public Task<bool> IsEnabledAsync(Guid userId, CancellationToken ct) =>
        db.TotpCredentials.AnyAsync(t => t.UserId == userId && t.ConfirmedAt != null, ct);

    // ------------------------------------------------------------------ kurulum
    public async Task<TotpSetupDto> BeginAsync(Guid userId, string password, string? ip, CancellationToken ct)
    {
        var user = await RequirePasswordAsync(userId, password, ip, ct);
        var existing = await db.TotpCredentials.FirstOrDefaultAsync(t => t.UserId == userId, ct);
        if (existing?.ConfirmedAt is not null) throw AppException.Conflict("Doğrulama uygulaması zaten açık. Telefon değiştirmek için önce kapatınız.");
        var secret = TotpCode.NewSecret();
        if (existing is null) db.TotpCredentials.Add(new TotpCredential { UserId = userId, Secret = secret, CreatedAt = Now });
        else { existing.Secret = secret; existing.CreatedAt = Now; }
        await db.SaveChangesAsync(ct);
        return new TotpSetupDto(secret,
            $"otpauth://totp/StajDesk:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer=StajDesk&algorithm=SHA1&digits={TotpCode.Digits}&period={TotpCode.StepSeconds}");
    }

    /// <summary>Uygulamanın ürettiği ilk kod doğruysa özelliği açar ve yedek kodları döner.</summary>
    public async Task<TotpRecoveryCodesDto> ConfirmAsync(Guid userId, string code, string? ip, CancellationToken ct)
    {
        var t = await db.TotpCredentials.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (t is null || t.ConfirmedAt is not null || t.CreatedAt.Add(SetupTtl) < Now)
            throw AppException.BadRequest("Kurulum süresi doldu. Lütfen baştan başlayınız.");
        await EnsureNotLockedAsync(CodeKey(userId), ip);
        if (TotpCode.Match(t.Secret, code.Trim(), Now, t.LastUsedStep) is not { } step)
        {
            await limiter.RegisterFailureAsync(CodeKey(userId), ip);
            throw new ValidationAppException(new() { ["code"] = ["Kod hatalı. Telefonunuzun saatinin otomatik ayarlandığından emin olunuz."] });
        }
        t.ConfirmedAt = Now;
        t.LastUsedStep = step;
        // Açılmadan önce gönderilmiş e-posta kodlarıyla ikinci adım atlatılamasın
        foreach (var c in await db.LoginChallenges.Where(c => c.UserId == userId && c.ConsumedAt == null && c.ExpiresAt > Now).ToListAsync(ct)) c.ExpiresAt = Now;
        var codes = await ReplaceRecoveryCodesAsync(userId, ct);
        await AuditAsync(userId, "TotpEnabled", ip, ct);
        await db.SaveChangesAsync(ct);
        await limiter.ResetAsync(CodeKey(userId), ip);
        logger.LogInformation("Doğrulama uygulaması açıldı {UserId}", userId);
        return codes;
    }

    public async Task DisableAsync(Guid userId, string password, string? ip, CancellationToken ct)
    {
        await RequirePasswordAsync(userId, password, ip, ct);
        if (!await RemoveAsync(db, userId, ct)) throw AppException.BadRequest("Doğrulama uygulaması açık değil.");
        await AuditAsync(userId, "TotpDisabled", ip, ct);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Doğrulama uygulaması kapatıldı {UserId}", userId);
    }

    public async Task<TotpRecoveryCodesDto> RenewRecoveryCodesAsync(Guid userId, string password, string? ip, CancellationToken ct)
    {
        await RequirePasswordAsync(userId, password, ip, ct);
        if (!await IsEnabledAsync(userId, ct)) throw AppException.BadRequest("Doğrulama uygulaması açık değil.");
        var codes = await ReplaceRecoveryCodesAsync(userId, ct);
        await AuditAsync(userId, "TotpRecoveryRenewed", ip, ct);
        await db.SaveChangesAsync(ct);
        return codes;
    }

    /// <summary>Kaydı ve yedek kodları silinmek üzere işaretler (kaydetmek çağıranın işidir). Onaylı bir kayıt varsa true döner.</summary>
    public static async Task<bool> RemoveAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        db.TotpRecoveryCodes.RemoveRange(await db.TotpRecoveryCodes.Where(c => c.UserId == userId).ToListAsync(ct));
        var t = await db.TotpCredentials.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (t is null) return false;
        db.TotpCredentials.Remove(t);
        return t.ConfirmedAt is not null;
    }

    // ------------------------------------------------------------------ giriş, 2. adım
    public async Task<LoginChallengeDto> CreateChallengeAsync(User user, string? ip, CancellationToken ct)
    {
        foreach (var p in await db.LoginChallenges.Where(c => c.UserId == user.Id && c.ConsumedAt == null && c.ExpiresAt > Now).ToListAsync(ct)) p.ExpiresAt = Now;
        var c = new LoginChallenge { UserId = user.Id, CodeHash = "", UsesApp = true, SendCount = 0, CreatedAt = Now, LastSentAt = Now, ExpiresAt = Now.Add(ChallengeTtl), Ip = ip };
        db.LoginChallenges.Add(c);
        await db.SaveChangesAsync(ct);
        return new LoginChallengeDto(c.Id, LoginCodeService.MaskEmail(user.Email), c.ExpiresAt, 0, TotpCode.Digits, null, UsesApp: true);
    }

    public Task<bool> OwnsChallengeAsync(Guid challengeId, CancellationToken ct) => db.LoginChallenges.AnyAsync(c => c.Id == challengeId && c.UsesApp, ct);

    /// <summary>Uygulama kodunu ya da bir yedek kodu doğrular ve kullanıcıyı döner; oturumu açmak çağıranın işidir (AuthService).</summary>
    public async Task<User> VerifyLoginAsync(VerifyLoginCodeRequest req, string? ip, CancellationToken ct)
    {
        var c = await db.LoginChallenges.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == req.ChallengeId && x.UsesApp, ct);
        var t = c is null ? null : await db.TotpCredentials.FirstOrDefaultAsync(x => x.UserId == c.UserId && x.ConfirmedAt != null, ct);
        if (c is null || t is null || c.ConsumedAt is not null || c.ExpiresAt <= Now)
            throw new AppException(HttpStatusCode.BadRequest, "Doğrulama süresi doldu. Lütfen yeniden giriş yapınız.", "CODE_EXPIRED");
        // Parolayı bilen biri her girişte yeni deneme hakkı alamasın: sayaç kullanıcıya bağlıdır
        await EnsureNotLockedAsync(CodeKey(c.UserId), ip);

        var code = req.Code.Trim();
        var recovery = false;
        var ok = false;
        if (TotpCode.Match(t.Secret, code, Now, t.LastUsedStep) is { } step) { t.LastUsedStep = step; ok = true; }
        else if (NormalizeRecovery(code) is { } normalized)
        {
            var hash = HashRecovery(c.UserId, normalized);
            if (await db.TotpRecoveryCodes.FirstOrDefaultAsync(r => r.UserId == c.UserId && r.CodeHash == hash, ct) is { } used)
            {
                db.TotpRecoveryCodes.Remove(used);
                ok = recovery = true;
            }
        }
        if (!ok) throw await FailAsync(c, ip, ct);
        if (!c.User.IsActive)
            throw new AppException(HttpStatusCode.Forbidden, "Hesabınız devre dışı bırakılmıştır. Lütfen İnsan Kaynakları ile iletişime geçiniz.", "ACCOUNT_DISABLED");

        c.ConsumedAt = Now;
        if (recovery) await AuditAsync(c.UserId, "TotpRecoveryUsed", ip, ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            // Aynı kod aynı anda iki kez gönderildi: yalnızca biri geçer
            throw new AppException(HttpStatusCode.BadRequest, "Bu kod az önce kullanıldı. Lütfen yeniden giriş yapınız.", "CODE_EXPIRED");
        }
        await limiter.ResetAsync(CodeKey(c.UserId), ip);
        return c.User;
    }

    private async Task<AppException> FailAsync(LoginChallenge c, string? ip, CancellationToken ct)
    {
        await limiter.RegisterFailureAsync(CodeKey(c.UserId), ip);
        c.Attempts++;
        var left = MaxAttempts - c.Attempts;
        if (left <= 0) c.ExpiresAt = Now;
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Hatalı uygulama kodu {UserId} ({Attempt}/{Max})", c.UserId, c.Attempts, MaxAttempts);
        return left <= 0
            ? new AppException(HttpStatusCode.TooManyRequests, "Çok fazla hatalı deneme yapıldı. Lütfen birkaç dakika sonra yeniden giriş yapınız.", "TOO_MANY_ATTEMPTS")
            : new ValidationAppException(new() { ["code"] = [$"Kod hatalı ya da daha önce kullanılmış. Kalan deneme hakkı: {left}."] });
    }

    // ------------------------------------------------------------------ yardımcılar
    private static string CodeKey(Guid userId) => $"totp:{userId:N}";

    private async Task EnsureNotLockedAsync(string key, string? ip)
    {
        if (await limiter.GetLockSecondsAsync(key, ip) is { } wait)
            throw new AppException(HttpStatusCode.TooManyRequests, "Çok fazla deneme yaptınız, lütfen birkaç dakika sonra tekrar deneyiniz.", "TOO_MANY_ATTEMPTS") { RetryAfterSeconds = wait };
    }

    /// <summary>Açık kalmış bir oturumdan ikinci adım değiştirilemesin. Sayaç parola değiştirmeyle ortaktır.</summary>
    private async Task<User> RequirePasswordAsync(Guid userId, string password, string? ip, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var key = AuthService.PasswordCheckKey(userId);
        await EnsureNotLockedAsync(key, ip);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            await limiter.RegisterFailureAsync(key, ip);
            throw new ValidationAppException(new() { ["currentPassword"] = ["Mevcut parolanız hatalıdır."] });
        }
        await limiter.ResetAsync(key, ip);
        return user;
    }

    private async Task<TotpRecoveryCodesDto> ReplaceRecoveryCodesAsync(Guid userId, CancellationToken ct)
    {
        db.TotpRecoveryCodes.RemoveRange(await db.TotpRecoveryCodes.Where(c => c.UserId == userId).ToListAsync(ct));
        var codes = Enumerable.Range(0, RecoveryCodeCount).Select(_ => TotpCode.ToBase32(RandomNumberGenerator.GetBytes(RecoveryCodeBytes))).ToList();
        db.TotpRecoveryCodes.AddRange(codes.Select(c => new TotpRecoveryCode { UserId = userId, CodeHash = HashRecovery(userId, c) }));
        return new TotpRecoveryCodesDto([.. codes.Select(c => string.Join('-', c.Chunk(4).Select(p => new string(p))))]);
    }

    /// <summary>Boşluk, tire ve küçük harf yazımını düzeltir; yedek kod biçiminde değilse null.</summary>
    private static string? NormalizeRecovery(string code)
    {
        var s = code.Replace("-", "").Replace(" ", "").ToUpperInvariant();
        return s.Length == RecoveryCodeBytes * 8 / 5 ? s : null;
    }

    private static string HashRecovery(Guid userId, string normalized) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{normalized}")));

    private async Task AuditAsync(Guid userId, string action, string? ip, CancellationToken ct)
    {
        var u = await db.Users.FirstAsync(x => x.Id == userId, ct);
        db.AuditLogs.Add(new AuditLog { UserId = userId, UserName = u.FullName, Action = action, EntityType = nameof(User), EntityId = userId.ToString(), IpAddress = ip, CreatedAt = Now });
    }
}
