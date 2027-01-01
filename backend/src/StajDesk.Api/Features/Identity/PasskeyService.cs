using System.Text;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

public record PasskeyDto(Guid Id, string Name, DateTime CreatedAt, DateTime? LastUsedAt);

public record PasskeyBegin(Guid ChallengeId, object Options);

/// <summary>Kaydı başlatmak mevcut parolayı ister: açık kalmış bir oturumdan hesaba kalıcı giriş anahtarı eklenemesin.</summary>
public record PasskeyRegisterBegin(string CurrentPassword);

public record PasskeyRegisterFinish(Guid ChallengeId, string? Name, AuthenticatorAttestationRawResponse Response);

public record PasskeyLoginFinish(Guid ChallengeId, AuthenticatorAssertionRawResponse Response);

/// <summary>
/// Passkey (WebAuthn) kayıt ve giriş. Güvenlik kuralları:
/// meydan okuma sunucuda üretilir/saklanır, 5 dakika geçerlidir ve tek kullanımlıktır;
/// kaynak (origin) ve RP kimliği (domain) Fido2 kütüphanesince doğrulanır (yapılandırılmış değerlere karşı);
/// kullanıcı doğrulaması (biyometrik/PIN, cihazda) zorunludur; imza sayacı geriye gidemez (klon tespiti).
/// Sunucuya yalnızca açık anahtar gelir; biyometrik veri cihazdan çıkmaz. Yeni passkey eklemek mevcut parolayı ister.
/// </summary>
public class PasskeyService(AppDbContext db, IFido2 fido2, IPasswordHasher<User> hasher, LoginRateLimiter limiter, TimeProvider clock, ILogger<PasskeyService> logger)
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private const int MaxPerUser = 10;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<List<PasskeyDto>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.PasskeyCredentials.AsNoTracking().Where(p => p.UserId == userId).OrderBy(p => p.CreatedAt)
            .Select(p => new PasskeyDto(p.Id, p.Name, p.CreatedAt, p.LastUsedAt)).ToListAsync(ct);

    // ------------------------------------------------------------------ kayıt
    public async Task<PasskeyBegin> BeginRegisterAsync(Guid userId, string password, string? ip, CancellationToken ct)
    {
        var user = await PasswordCheck.RequireAsync(db, hasher, limiter, userId, password, ip, ct);
        var existing = await db.PasskeyCredentials.AsNoTracking().Where(p => p.UserId == userId).Select(p => p.CredentialId).ToListAsync(ct);
        if (existing.Count >= MaxPerUser) throw AppException.BadRequest($"En fazla {MaxPerUser} passkey kaydedebilirsiniz.");

        var options = fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User { Id = user.Id.ToByteArray(), Name = user.Email, DisplayName = user.FullName },
            ExcludeCredentials = existing.Select(id => new PublicKeyCredentialDescriptor(id)).ToList(),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,       // kullanıcı adı yazmadan girişe izin verir
                UserVerification = UserVerificationRequirement.Required, // biyometrik/PIN zorunlu
            },
            AttestationPreference = AttestationConveyancePreference.None, // cihaz kimliği toplanmaz (gizlilik)
        });
        var challenge = await StoreAsync(userId, PasskeyPurpose.Register, options.ToJson(), ct);
        return new PasskeyBegin(challenge.Id, options);
    }

    public async Task<PasskeyDto> FinishRegisterAsync(Guid userId, PasskeyRegisterFinish req, CancellationToken ct)
    {
        var challenge = await ConsumeAsync(req.ChallengeId, PasskeyPurpose.Register, userId, ct);
        var options = CredentialCreateOptions.FromJson(challenge.OptionsJson);
        RegisteredPublicKeyCredential result;
        try
        {
            result = await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = req.Response,
                OriginalOptions = options,
                IsCredentialIdUniqueToUserCallback = async (p, token) => !await db.PasskeyCredentials.AnyAsync(c => c.CredentialId == p.CredentialId, token),
            }, ct);
        }
        catch (Fido2VerificationException ex)
        {
            logger.LogWarning(ex, "Passkey kaydı doğrulanamadı {UserId}", userId);
            throw AppException.BadRequest("Passkey doğrulanamadı. Lütfen tekrar deneyiniz.");
        }
        var name = string.IsNullOrWhiteSpace(req.Name) ? "Passkey" : req.Name.Trim();
        var cred = new PasskeyCredential
        {
            UserId = userId, CredentialId = result.Id, PublicKey = result.PublicKey, SignCount = result.SignCount, AaGuid = result.AaGuid,
            Name = name.Length > 80 ? name[..80] : name, CreatedAt = Now,
        };
        db.PasskeyCredentials.Add(cred);
        db.AuditLogs.Add(new AuditLog { UserId = userId, Action = "PasskeyAdded", EntityType = nameof(PasskeyCredential), EntityId = cred.Id.ToString(), CreatedAt = Now });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Passkey eklendi {UserId}", userId);
        return new PasskeyDto(cred.Id, cred.Name, cred.CreatedAt, null);
    }

    public async Task RemoveAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var cred = await db.PasskeyCredentials.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct) ?? throw AppException.NotFound("Passkey");
        db.PasskeyCredentials.Remove(cred);
        db.AuditLogs.Add(new AuditLog { UserId = userId, Action = "PasskeyRemoved", EntityType = nameof(PasskeyCredential), EntityId = id.ToString(), CreatedAt = Now });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Passkey silindi {UserId}", userId);
    }

    // ------------------------------------------------------------------ giriş (kullanıcı adı gerektirmez)
    public async Task<PasskeyBegin> BeginLoginAsync(CancellationToken ct)
    {
        var options = fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = [], // keşfedilebilir kimlik bilgisi: hesap listesi sızdırılmaz
            UserVerification = UserVerificationRequirement.Required,
        });
        var challenge = await StoreAsync(null, PasskeyPurpose.Login, options.ToJson(), ct);
        return new PasskeyBegin(challenge.Id, options);
    }

    /// <summary>Doğrulanmış kullanıcıyı döner; oturumu açmak çağıranın işidir (AuthService).</summary>
    public async Task<User> FinishLoginAsync(PasskeyLoginFinish req, CancellationToken ct)
    {
        var challenge = await ConsumeAsync(req.ChallengeId, PasskeyPurpose.Login, null, ct);
        var options = AssertionOptions.FromJson(challenge.OptionsJson);
        var credId = req.Response.RawId;
        var cred = await db.PasskeyCredentials.Include(c => c.User).FirstOrDefaultAsync(c => c.CredentialId == credId, ct)
                   ?? throw AppException.Unauthorized("Passkey doğrulanamadı.");
        try
        {
            var result = await fido2.MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = req.Response,
                OriginalOptions = options,
                StoredPublicKey = cred.PublicKey,
                StoredSignatureCounter = cred.SignCount,
                IsUserHandleOwnerOfCredentialIdCallback = (p, _) => Task.FromResult(p.UserHandle is { Length: 16 } h && new Guid(h) == cred.UserId),
            }, ct);
            cred.SignCount = result.SignCount;
        }
        catch (Fido2VerificationException ex)
        {
            logger.LogWarning(ex, "Passkey girişi doğrulanamadı {UserId}", cred.UserId);
            throw AppException.Unauthorized("Passkey doğrulanamadı.");
        }
        if (!cred.User.IsActive)
            throw new AppException(System.Net.HttpStatusCode.Forbidden, "Hesabınız devre dışı bırakılmıştır. Lütfen İnsan Kaynakları ile iletişime geçiniz.", "ACCOUNT_DISABLED");
        cred.LastUsedAt = Now;
        cred.User.FailedLoginCount = 0;
        await db.SaveChangesAsync(ct);
        return cred.User;
    }

    // ------------------------------------------------------------------ meydan okuma yaşam döngüsü
    private async Task<PasskeyChallenge> StoreAsync(Guid? userId, PasskeyPurpose purpose, string json, CancellationToken ct)
    {
        // Süresi dolmuşları temizle: tablo büyümez.
        var cutoff = Now.AddHours(-1);
        db.PasskeyChallenges.RemoveRange(await db.PasskeyChallenges.Where(c => c.ExpiresAt < cutoff).ToListAsync(ct));
        var c = new PasskeyChallenge { UserId = userId, Purpose = purpose, OptionsJson = json, CreatedAt = Now, ExpiresAt = Now.Add(Ttl) };
        db.PasskeyChallenges.Add(c);
        await db.SaveChangesAsync(ct);
        return c;
    }

    /// <summary>Tek kullanımlık: ilk doğrulama denemesinde (başarılı olsun olmasın) tüketilir; tekrar oynatma (replay) mümkün değildir.</summary>
    private async Task<PasskeyChallenge> ConsumeAsync(Guid id, PasskeyPurpose purpose, Guid? userId, CancellationToken ct)
    {
        var c = await db.PasskeyChallenges.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null || c.Purpose != purpose || c.UserId != userId || c.ConsumedAt is not null || c.ExpiresAt < Now)
            throw AppException.BadRequest("Doğrulama süresi doldu. Lütfen tekrar deneyiniz.");
        c.ConsumedAt = Now;
        await db.SaveChangesAsync(ct);
        return c;
    }
}
