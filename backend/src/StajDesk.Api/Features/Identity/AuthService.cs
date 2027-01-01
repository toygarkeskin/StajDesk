using Microsoft.AspNetCore.RateLimiting;
using System.Net;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Api.Features;

public class AuthService(AppDbContext db, IPasswordHasher<User> hasher, JwtTokenService jwt, LoginRateLimiter limiter,
    IOptions<JwtOptions> jwtOptions, TimeProvider clock, LoginCodeService loginCodes, PasskeyService passkeys, TotpService totp, ISessionRevocation sessions, ILogger<AuthService> logger,
    IOptions<DemoOptions>? demoOptions = null)
{
    private readonly DemoOptions demo = demoOptions?.Value ?? new DemoOptions();

    /// <summary>Demo oturumu kısa ömürlüdür: ziyaretçi sayısı kadar kayıt birikmesin.</summary>
    public static readonly TimeSpan DemoSessionLifetime = TimeSpan.FromHours(12);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Döndürmeden bu kadar sonra gelen eski refresh token, çalıntı değil eşzamanlı yenileme (ör. iki sekme) sayılır.</summary>
    public static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(10);
    public const string RefreshInProgress = "REFRESH_IN_PROGRESS";

    /// <summary>Oturum içinde mevcut parola sorulan işlemlerin ortak deneme sayacı.</summary>
    public static string PasswordCheckKey(Guid userId) => $"change-password:{userId:N}";

    private static readonly User DummyUser = new() { FirstName = "-", LastName = "-", Email = "-" };
    private static string? dummyHash;
    private string DummyHash => dummyHash ??= hasher.HashPassword(DummyUser, Guid.NewGuid().ToString("N"));

    /// <summary>
    /// 1. adım: e-posta + parola. Kullanıcı doğrulama uygulaması açtıysa uygulama kodu istenir. Yoksa doğrulama kodu açıksa oturum açılmaz, e-postaya kod gönderilip meydan okuma döner;
    /// kapalıysa (ör. SMTP tanımsız) doğrudan oturum açılır.
    /// </summary>
    public async Task<(LoginResult Result, string? RefreshToken)> LoginAsync(LoginRequest req, string? ip, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await limiter.GetLockSecondsAsync(email, ip) is { } wait)
            throw new AppException(HttpStatusCode.TooManyRequests, "Çok fazla deneme yaptınız, lütfen birkaç dakika sonra tekrar deneyiniz.", "TOO_MANY_ATTEMPTS") { RetryAfterSeconds = wait };

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        // Hesap yoksa da bir parola karması hesaplanır: yanıt süresi hesabın var olup olmadığını belli etmesin
        if (user is null) hasher.VerifyHashedPassword(DummyUser, DummyHash, req.Password);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
        {
            var attempts = await limiter.RegisterFailureAsync(email, ip);
            logger.LogWarning("Hatalı giriş denemesi ({Attempt}/{Max}) IP {Ip}", attempts, LoginRateLimiter.MaxAttempts, ip);
            if (user is not null) { user.FailedLoginCount++; await db.SaveChangesAsync(ct); }
            throw AppException.Unauthorized("E-posta adresiniz veya parolanız hatalıdır.");
        }
        if (!user.IsActive)
        {
            logger.LogWarning("Pasif hesapla giriş denemesi {UserId}", user.Id);
            throw new AppException(HttpStatusCode.Forbidden, "Hesabınız devre dışı bırakılmıştır. Lütfen İnsan Kaynakları ile iletişime geçiniz.", "ACCOUNT_DISABLED");
        }

        await limiter.ResetAsync(email, ip);
        user.FailedLoginCount = 0;
        if (await totp.IsEnabledAsync(user.Id, ct))
        {
            await db.SaveChangesAsync(ct);
            return (new LoginResult(true, await totp.CreateChallengeAsync(user, ip, ct), null), null);
        }
        if (loginCodes.IsActive)
        {
            await db.SaveChangesAsync(ct);
            return (new LoginResult(true, await loginCodes.CreateAsync(user, ip, ct), null), null);
        }
        var (auth, refresh) = await CompleteLoginAsync(user, ip, ct);
        return (new LoginResult(false, null, auth), refresh);
    }

    /// <summary>2. adım: e-postaya gelen ya da uygulamanın ürettiği kod doğrulanınca oturum açılır.</summary>
    public async Task<(AuthResponse Response, string RefreshToken)> VerifyLoginCodeAsync(VerifyLoginCodeRequest req, string? ip, CancellationToken ct)
    {
        var user = await totp.OwnsChallengeAsync(req.ChallengeId, ct) ? await totp.VerifyLoginAsync(req, ip, ct) : await loginCodes.VerifyAsync(req, ct);
        return await CompleteLoginAsync(user, ip, ct);
    }

    public Task<LoginChallengeDto> ResendLoginCodeAsync(Guid challengeId, CancellationToken ct) => loginCodes.ResendAsync(challengeId, ct);

    /// <summary>
    /// Passkey ile giriş: kimlik doğrulama (sahiplik + cihazda biyometrik/PIN) PasskeyService'te tamamlanmıştır;
    /// bu ikinci bir faktör sayıldığından e-posta doğrulama kodu istenmez.
    /// </summary>
    public async Task<(AuthResponse Response, string RefreshToken)> LoginWithPasskeyAsync(PasskeyLoginFinish req, string? ip, CancellationToken ct) =>
        await CompleteLoginAsync(await passkeys.FinishLoginAsync(req, ct), ip, ct);

    /// <summary>
    /// Parolasız demo girişi. Hesap yalnızca Çalışan rolündeyse açılır: ayar yanlışlıkla yetkili bir hesabı gösterse bile
    /// o hesabın verisi herkese açılmaz. Ziyaretçinin IP adresi kaydedilmez, denetim kaydı ve son giriş zamanı yazılmaz.
    /// </summary>
    public async Task<(AuthResponse Response, string RefreshToken)> DemoLoginAsync(CancellationToken ct)
    {
        if (!demo.Enabled) throw AppException.NotFound("Sayfa");
        if (await FindDemoUserAsync(ct) is not { } user)
        {
            logger.LogWarning("Demo hesabı kullanıma uygun değil: etkin, parolası belirlenmiş ve yalnızca Çalışan rolünde olmalı");
            throw new AppException(HttpStatusCode.ServiceUnavailable, "Demo girişi şu anda kullanılamıyor.", "DEMO_UNAVAILABLE");
        }
        if (db.Database.IsRelational()) await db.RefreshTokens.Where(t => t.UserId == user.Id && t.ExpiresAt < Now).ExecuteDeleteAsync(ct);
        var refresh = IssueRefreshToken(user, null, out _);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Demo oturumu açıldı");
        return (await BuildAsync(user.Id, ct), refresh);
    }

    /// <summary>Demo düğmesi yalnızca giriş gerçekten açılabilecekse gösterilir (ör. örnek verisiz kurulumda hesap yoktur).</summary>
    public async Task<bool> IsDemoAvailableAsync(CancellationToken ct) => demo.Enabled && await FindDemoUserAsync(ct) is not null;

    private async Task<User?> FindDemoUserAsync(CancellationToken ct)
    {
        var email = demo.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().Include(u => u.Roles).ThenInclude(r => r.Role).FirstOrDefaultAsync(u => u.Email == email, ct);
        return user is null || !user.IsActive || user.MustChangePassword || user.Roles.Count == 0 || user.Roles.Any(r => r.Role.Code != RoleCodes.Employee) ? null : user;
    }

    private async Task<(AuthResponse Response, string RefreshToken)> CompleteLoginAsync(User user, string? ip, CancellationToken ct)
    {
        user.LastLoginAt = Now;
        db.AuditLogs.Add(new AuditLog { UserId = user.Id, UserName = user.FullName, Action = "Login", EntityType = nameof(User), EntityId = user.Id.ToString(), IpAddress = ip, CreatedAt = Now });
        var refresh = IssueRefreshToken(user, ip, out _);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Kullanıcı giriş yaptı {UserId}", user.Id);
        return (await BuildAsync(user.Id, ct), refresh);
    }

    public async Task<(AuthResponse Response, string RefreshToken)> RefreshAsync(string? raw, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw AppException.Unauthorized("Oturumunuz sona erdi. Lütfen tekrar giriş yapınız.");
        var hash = JwtTokenService.HashToken(raw);
        var token = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                    ?? throw AppException.Unauthorized("Oturumunuz sona erdi. Lütfen tekrar giriş yapınız.");

        // Parolasız açılan demo oturumu, demo kapatılınca ya da başka hesaba geçince yazma yetkili gerçek oturuma dönüşmemeli.
        if (token.IsDemo && !demo.IsDemo(token.User)) throw AppException.Unauthorized("Demo sona erdi.");

        if (token.RevokedAt is not null)
        {
            // Döndürmenin hemen ardından gelen istek: iki sekme aynı çerezle aynı anda yeniliyor olabilir. Kazanan yanıtı çerezi
            // yeniledi; istemci kısa süre sonra yeni çerezle tekrar dener. Oturumlar kapatılmaz.
            if (token.ReplacedByHash is not null && Now - token.RevokedAt.Value < RotationGrace)
                throw new AppException(HttpStatusCode.Unauthorized, "Oturum yenileniyor, lütfen tekrar deneyiniz.", RefreshInProgress);
            // Demo hesabını bütün ziyaretçiler paylaşır: birinin eski çerezi diğerlerinin oturumunu kapatmamalı.
            if (demo.IsDemo(token.User)) throw AppException.Unauthorized("Oturumunuz sona erdi. Lütfen tekrar giriş yapınız.");
            // Daha önce kullanılmış (döndürülmüş) bir token tekrar geldi: çalınmış olabilir, tüm oturumları kapat.
            logger.LogWarning("Refresh token yeniden kullanımı tespit edildi {UserId}; tüm oturumlar kapatıldı", token.UserId);
            await RevokeAllAsync(token.UserId, ct);
            throw AppException.Unauthorized("Güvenlik nedeniyle oturumunuz kapatıldı. Lütfen tekrar giriş yapınız.");
        }
        if (!token.IsActive(Now) || !token.User.IsActive) throw AppException.Unauthorized("Oturumunuz sona erdi. Lütfen tekrar giriş yapınız.");

        var newRaw = IssueRefreshToken(token.User, ip, out var newHash);
        // Tek atomik adımda "sahiplen": aynı token ile eşzamanlı iki istekten yalnızca biri satırı döndürebilir
        if (!await ClaimAsync(token, newHash, ct))
            throw new AppException(HttpStatusCode.Unauthorized, "Oturum yenileniyor, lütfen tekrar deneyiniz.", RefreshInProgress);
        await db.SaveChangesAsync(ct); // yeni token kaydı
        return (await BuildAsync(token.UserId, ct), newRaw);
    }

    public async Task LogoutAsync(string? raw, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        var hash = JwtTokenService.HashToken(raw);
        await db.RefreshTokens.Where(t => t.TokenHash == hash && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now), ct);
    }

    public async Task<(AuthResponse Response, string RefreshToken)> ChangePasswordAsync(UserContext me, ChangePasswordRequest req, string? ip, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == me.Id, ct);
        // Açık kalmış bir oturumdan mevcut parola denenerek bulunamasın. Sayaç girişinkinden ayrıdır: buradaki hatalar girişi kilitlemez.
        var attemptKey = PasswordCheckKey(user.Id);
        if (await limiter.GetLockSecondsAsync(attemptKey, ip) is { } wait)
            throw new AppException(HttpStatusCode.TooManyRequests, "Çok fazla deneme yaptınız, lütfen birkaç dakika sonra tekrar deneyiniz.", "TOO_MANY_ATTEMPTS") { RetryAfterSeconds = wait };
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, req.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            await limiter.RegisterFailureAsync(attemptKey, ip);
            throw AppException.BadRequest("Mevcut parolanız hatalıdır.");
        }
        await limiter.ResetAsync(attemptKey, ip);
        user.PasswordHash = hasher.HashPassword(user, req.NewPassword);
        user.MustChangePassword = false;
        await RevokeAllAsync(user.Id, ct);
        // Passkey parolasız ve ikinci adımsız girer: hesabına başkasının eriştiğinden şüphelenen kişi onları da kapatabilmeli
        var removed = req.RemovePasskeys ? await db.PasskeyCredentials.Where(p => p.UserId == user.Id).ToListAsync(ct) : [];
        db.PasskeyCredentials.RemoveRange(removed);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id, UserName = user.FullName, Action = "PasswordChanged", EntityType = nameof(User), EntityId = user.Id.ToString(), IpAddress = ip, CreatedAt = Now,
            Changes = System.Text.Json.JsonSerializer.Serialize(new { passkeys = removed.Count }), // sütun jsonb
        });
        var refresh = IssueRefreshToken(user, ip, out _);
        await db.SaveChangesAsync(ct);
        // Parola değişince çalınmış olabilecek açık erişim belirteçleri de düşer (yalnızca refresh token iptali 15 dk boşluk bırakırdı).
        // İşaret bir saniye geriye yazılır: aşağıda bu istekte verilen yeni belirteç aynı saniyede üretilir ve etkilenmemelidir.
        await sessions.RevokeAsync(user.Id, Now.AddSeconds(-1));
        logger.LogInformation("Parola değiştirildi {UserId}", user.Id);
        return (await BuildAsync(user.Id, ct), refresh);
    }

    public async Task<MeDto> UpdateProfileAsync(UserContext me, UpdateProfileRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == me.Id, ct);
        user.Phone = req.Phone?.Trim();
        user.Location = req.Location?.Trim();
        user.Bio = req.Bio?.Trim() is { Length: > 500 } b ? b[..500] : req.Bio?.Trim();
        await db.SaveChangesAsync(ct);
        return await MeAsync(me.Id, ct);
    }

    public async Task<MeDto> MeAsync(Guid id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Include(x => x.Department).Include(x => x.JobTitle).Include(x => x.Manager)
                    .Include(x => x.Roles).ThenInclude(r => r.Role).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw AppException.Unauthorized("Oturum geçersiz.");
        var perms = u.Roles.SelectMany(r => r.Role.Permissions).Distinct().OrderBy(p => p).ToList();
        return new MeDto(u.Id, u.FirstName, u.LastName, u.FullName, u.Email, u.EmployeeNo,
            u.Department is null ? null : new DeptRef(u.Department.Id, u.Department.Name), u.JobTitle?.Name,
            u.Manager is null ? null : new Ref(u.Manager.Id, u.Manager.FullName), u.Phone, u.BirthDate, u.HireDate, u.Location, u.Bio, u.EmploymentType,
            u.Roles.Select(r => new RoleRef(r.Role.Code, r.Role.Name)).ToList(), perms, u.MustChangePassword, u.PhotoFileId, demo.IsDemo(u));
    }

    private async Task<AuthResponse> BuildAsync(Guid userId, CancellationToken ct)
    {
        var me = await MeAsync(userId, ct);
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var (token, expires) = jwt.CreateAccessToken(user, me.Roles.Select(r => r.Code), me.Permissions, me.IsDemo);
        return new AuthResponse(token, expires, me);
    }

    private string IssueRefreshToken(User user, string? ip, out string hash)
    {
        var (raw, h) = JwtTokenService.CreateRefreshToken();
        hash = h;
        var isDemo = demo.IsDemo(user);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = h, CreatedAt = Now, IsDemo = isDemo,
            ExpiresAt = isDemo ? Now + DemoSessionLifetime : Now.AddDays(jwtOptions.Value.RefreshTokenDays),
            CreatedByIp = isDemo ? null : ip, // ziyaretçinin IP adresi saklanmaz
        });
        return raw;
    }

    /// <summary>
    /// Token'ı döndürülmek üzere tek atomik adımda sahiplenir (UPDATE ... WHERE RevokedAt IS NULL); eşzamanlı iki istekten yalnızca biri true alır.
    /// Bellek-içi sağlayıcı (yalnızca testler) ExecuteUpdate desteklemez; orada izlenen kayıt güncellenir.
    /// </summary>
    private async Task<bool> ClaimAsync(RefreshToken token, string newHash, CancellationToken ct)
    {
        if (db.Database.IsRelational())
            return await db.RefreshTokens.Where(t => t.Id == token.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now).SetProperty(t => t.ReplacedByHash, newHash), ct) == 1;
        token.RevokedAt = Now;
        token.ReplacedByHash = newHash;
        return true;
    }

    private async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        if (db.Database.IsRelational())
        {
            await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now), ct);
            return;
        }
        foreach (var t in await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct)) t.RevokedAt = Now;
        await db.SaveChangesAsync(ct);
    }
}
