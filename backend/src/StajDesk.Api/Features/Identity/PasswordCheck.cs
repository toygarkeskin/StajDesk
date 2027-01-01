using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>
/// Oturum açıkken giriş yöntemini değiştiren işlemlerden (doğrulama uygulaması, passkey) önce mevcut parolayı sorar.
/// Deneme sayacı parola değiştirmeyle ortaktır: açık kalmış bir oturumdan parola denenerek bulunamaz.
/// </summary>
public static class PasswordCheck
{
    public static async Task<User> RequireAsync(AppDbContext db, IPasswordHasher<User> hasher, LoginRateLimiter limiter, Guid userId, string password, string? ip, CancellationToken ct)
    {
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var key = AuthService.PasswordCheckKey(userId);
        if (await limiter.GetLockSecondsAsync(key, ip) is { } wait)
            throw new AppException(HttpStatusCode.TooManyRequests, "Çok fazla deneme yaptınız, lütfen birkaç dakika sonra tekrar deneyiniz.", "TOO_MANY_ATTEMPTS") { RetryAfterSeconds = wait };
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            await limiter.RegisterFailureAsync(key, ip);
            throw new ValidationAppException(new() { ["currentPassword"] = ["Mevcut parolanız hatalıdır."] });
        }
        await limiter.ResetAsync(key, ip);
        return user;
    }
}
