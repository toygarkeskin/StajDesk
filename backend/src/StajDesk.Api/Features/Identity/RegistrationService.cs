using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

public record RegisterRequest(string FirstName, string LastName, string Email, string Password);
public record RegistrationInfo(bool Enabled, string? EmailDomain);

public class RegisterValidator : AbstractValidator<RegisterRequest>
{
    public RegisterValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().WithMessage("Ad zorunludur.").MaximumLength(60);
        RuleFor(x => x.LastName).NotEmpty().WithMessage("Soyad zorunludur.").MaximumLength(60);
        RuleFor(x => x.Email).NotEmpty().WithMessage("E-posta zorunludur.").EmailAddress().WithMessage("Geçerli bir e-posta adresi giriniz.").MaximumLength(200);
        RuleFor(x => x.Password).Must(PasswordPolicy.IsValid).WithMessage(PasswordPolicy.Message);
    }
}

/// <summary>
/// Kendi kendine kayıt. Varsayılan olarak KAPALIDIR (<c>Auth:SelfRegistration:Enabled</c>). Açıldığında yalnızca izinli
/// e-posta alan adından, yalnızca Çalışan rolüyle hesap açılır; oturum açılmaz, kullanıcı normal giriş akışından geçer.
/// </summary>
public class RegistrationService(AppDbContext db, IPasswordHasher<User> hasher, IConfiguration config, ILogger<RegistrationService> logger)
{
    public RegistrationInfo Info()
    {
        var domain = config["Auth:SelfRegistration:EmailDomain"]?.Trim().TrimStart('@').ToLowerInvariant();
        // Alan adı tanımlı değilse kayıt açılmaz: herkese açık kurum içi portal istemiyoruz.
        // Herkese açık demoda da açılmaz: ziyaretçi veritabanına hesap ve ad yazamamalı.
        return new(config.GetValue("Auth:SelfRegistration:Enabled", false) && !config.GetValue("Demo:Enabled", false) && !string.IsNullOrEmpty(domain), domain);
    }

    public async Task RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var info = Info();
        if (!info.Enabled) throw AppException.Forbidden("Dışarıdan kayıt kapalıdır. İnsan Kaynakları ile iletişime geçiniz.");
        var email = req.Email.Trim().ToLowerInvariant();
        if (!email.EndsWith("@" + info.EmailDomain)) throw AppException.BadRequest($"Yalnızca @{info.EmailDomain} adresiyle kayıt olabilirsiniz.");
        if (await db.Users.AnyAsync(u => u.Email == email, ct)) throw AppException.Conflict("Bu e-posta adresiyle kayıtlı bir hesap bulunmaktadır.");

        var role = await db.Roles.FirstAsync(r => r.Code == RoleCodes.Employee, ct);
        var user = new User { FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), Email = email };
        user.PasswordHash = hasher.HashPassword(user, req.Password);
        user.Roles.Add(new UserRole { Role = role, User = user });
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Kendi kendine kayıt {UserId}", user.Id);
    }
}
