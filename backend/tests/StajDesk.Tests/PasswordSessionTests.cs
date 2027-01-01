using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>
/// Parola değişince ya da yönetici sıfırlayınca yalnızca refresh token'lar değil, süresi dolmamış erişim belirteçleri de düşer.
/// Aksi halde çalınmış bir belirteç parola değişse bile en çok erişim belirteci ömrü (15 dk) boyunca çalışmaya devam ederdi.
/// </summary>
public class PasswordSessionTests
{
    private readonly TestWorld w = new();
    private readonly FakeSessions sessions = new();
    private readonly PasswordHasher<User> hasher = new();

    private AuthService Auth(MutableClock clock)
    {
        var jwtOptions = Options.Create(new JwtOptions { Key = new string('k', 48) });
        var memory = new MemoryLoginCounterStore(clock);
        return new AuthService(w.Db, hasher, new JwtTokenService(jwtOptions, clock), new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance),
            jwtOptions, clock, new LoginCodeService(w.Db, new FakeEmailSender(false), Options.Create(new LoginCodeOptions()), clock, NullLogger<LoginCodeService>.Instance),
            null!, new TotpService(w.Db, hasher, null!, clock, NullLogger<TotpService>.Instance), sessions, NullLogger<AuthService>.Instance); // PasskeyService bu testlerde kullanılmaz
    }

    private UserService Users => new(w.Db, hasher, w.Events, new NullCache(), sessions, new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    [Fact]
    public async Task Parola_degisince_eski_erisim_belirteci_duser_yeni_verilen_calisir()
    {
        var clock = new MutableClock(TestWorld.Now);
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, "Eski-Parola-1");
        await w.Db.SaveChangesAsync();

        var eskiBelirtecAni = clock.Now;            // değişimden önce verilmiş (belki çalınmış) belirteç
        clock.Now = clock.Now.AddMinutes(5);
        await Auth(clock).ChangePasswordAsync(w.EmployeeCtx, new ChangePasswordRequest("Eski-Parola-1", "Yeni-Parola-2"), "1.1.1.1", default);

        Assert.True(await sessions.IsRevokedAsync(w.Employee.Id, eskiBelirtecAni));
        Assert.False(await sessions.IsRevokedAsync(w.Employee.Id, clock.Now), "Aynı istekte verilen yeni belirteç düşmemeli");
        Assert.False(sessions.Revoked.ContainsKey(w.OtherEmployee.Id), "Başka kullanıcının oturumu etkilenmemeli");
    }

    [Fact]
    public async Task Yanlis_mevcut_parola_hicbir_oturumu_iptal_etmez()
    {
        var clock = new MutableClock(TestWorld.Now);
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, "Eski-Parola-1");
        await w.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<AppException>(() =>
            Auth(clock).ChangePasswordAsync(w.EmployeeCtx, new ChangePasswordRequest("Yanlis-Parola-9", "Yeni-Parola-2"), "1.1.1.1", default));

        Assert.Empty(sessions.Revoked);
        Assert.Empty(await w.Db.RefreshTokens.Where(t => t.RevokedAt != null).ToListAsync());
    }

    [Fact]
    public async Task Yonetici_sifirlayinca_hedef_kullanicinin_erisim_belirteci_ve_refresh_tokeni_duser()
    {
        w.Db.RefreshTokens.Add(new RefreshToken { UserId = w.Employee.Id, TokenHash = "h1", ExpiresAt = TestWorld.Now.AddDays(7), CreatedAt = TestWorld.Now });
        await w.Db.SaveChangesAsync();

        var temp = await Users.ResetPasswordAsync(w.Employee.Id, w.ManagerCtx, default);

        Assert.False(string.IsNullOrEmpty(temp));
        Assert.True(await sessions.IsRevokedAsync(w.Employee.Id, TestWorld.Now.AddMinutes(-10)), "Sıfırlamadan önce verilmiş erişim belirteci düşmeli");
        Assert.All(await w.Db.RefreshTokens.Where(t => t.UserId == w.Employee.Id).ToListAsync(), t => Assert.NotNull(t.RevokedAt));
        Assert.True((await w.Db.Users.FindAsync(w.Employee.Id))!.MustChangePassword);
        Assert.False(sessions.Revoked.ContainsKey(w.OtherEmployee.Id), "Başka kullanıcının oturumu etkilenmemeli");
    }
}
