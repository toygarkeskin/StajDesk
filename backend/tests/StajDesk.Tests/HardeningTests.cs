using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

public class HardeningTests
{
    private sealed class CountingHasher : IPasswordHasher<User>
    {
        public int Verifies;
        public string HashPassword(User user, string password) => "hash:" + password;
        public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
        {
            Verifies++;
            return hashedPassword == "hash:" + providedPassword ? PasswordVerificationResult.Success : PasswordVerificationResult.Failed;
        }
    }

    private static (TestWorld W, AuthService Auth, MutableClock Clock, CountingHasher Hasher) Setup()
    {
        var w = new TestWorld();
        var clock = new MutableClock(TestWorld.Now);
        var hasher = new CountingHasher();
        var jwtOptions = Options.Create(new JwtOptions { Key = new string('k', 48) });
        var memory = new MemoryLoginCounterStore(clock);
        var auth = new AuthService(w.Db, hasher, new JwtTokenService(jwtOptions, clock), new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance),
            jwtOptions, clock, new LoginCodeService(w.Db, new FakeEmailSender(false), Options.Create(new LoginCodeOptions()), clock, NullLogger<LoginCodeService>.Instance),
            null!, new TotpService(w.Db, hasher, null!, clock, NullLogger<TotpService>.Instance), new FakeSessions(), NullLogger<AuthService>.Instance); // PasskeyService bu testlerde kullanılmaz
        return (w, auth, clock, hasher);
    }

    private static async Task<string> IssueAsync(TestWorld w, MutableClock clock)
    {
        var (raw, hash) = JwtTokenService.CreateRefreshToken();
        w.Db.RefreshTokens.Add(new RefreshToken { UserId = w.Employee.Id, TokenHash = hash, ExpiresAt = clock.Now.AddDays(7), CreatedAt = clock.Now });
        await w.Db.SaveChangesAsync();
        return raw;
    }

    [Fact]
    public async Task Refresh_eski_tokeni_kapatir_yenisini_verir()
    {
        var (w, auth, clock, _) = Setup();
        var raw = await IssueAsync(w, clock);

        var (_, newRaw) = await auth.RefreshAsync(raw, "1.1.1.1", default);

        Assert.NotEqual(raw, newRaw);
        var old = await w.Db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == JwtTokenService.HashToken(raw));
        Assert.NotNull(old.RevokedAt);
        Assert.Equal(JwtTokenService.HashToken(newRaw), old.ReplacedByHash);
        Assert.Equal(1, await w.Db.RefreshTokens.AsNoTracking().CountAsync(t => t.RevokedAt == null));
    }

    [Fact]
    public async Task Refresh_hemen_ardindan_gelen_eski_token_oturumlari_kapatmaz()
    {
        var (w, auth, clock, _) = Setup();
        var raw = await IssueAsync(w, clock);
        var (_, newRaw) = await auth.RefreshAsync(raw, null, default);

        clock.Now += TimeSpan.FromSeconds(2); // ikinci sekmenin aynı çerezle gelen isteği
        var ex = await Assert.ThrowsAsync<AppException>(() => auth.RefreshAsync(raw, null, default));

        Assert.Equal(AuthService.RefreshInProgress, ex.Code);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        // kazanan sekmenin yeni token'ı hâlâ geçerli ve kullanılabilir
        await auth.RefreshAsync(newRaw, null, default);
    }

    [Fact]
    public async Task Refresh_sure_gectikten_sonra_eski_token_calinti_sayilir_ve_tum_oturumlar_kapanir()
    {
        var (w, auth, clock, _) = Setup();
        var raw = await IssueAsync(w, clock);
        var (_, newRaw) = await auth.RefreshAsync(raw, null, default);

        clock.Now += AuthService.RotationGrace + TimeSpan.FromSeconds(1);
        var ex = await Assert.ThrowsAsync<AppException>(() => auth.RefreshAsync(raw, null, default));

        Assert.NotEqual(AuthService.RefreshInProgress, ex.Code);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        Assert.Equal(0, await w.Db.RefreshTokens.AsNoTracking().CountAsync(t => t.RevokedAt == null));
        await Assert.ThrowsAsync<AppException>(() => auth.RefreshAsync(newRaw, null, default));
    }

    [Fact]
    public async Task Olmayan_hesapta_da_parola_karmasi_hesaplanir_ayni_hata_doner()
    {
        var (w, auth, _, hasher) = Setup();
        w.Employee.PasswordHash = "hash:dogru";
        await w.Db.SaveChangesAsync();

        var yok = await Assert.ThrowsAsync<AppException>(() => auth.LoginAsync(new LoginRequest("yok@test", "x"), "1.1.1.1", default));
        var verifiesAfterUnknown = hasher.Verifies;
        var yanlis = await Assert.ThrowsAsync<AppException>(() => auth.LoginAsync(new LoginRequest(w.Employee.Email, "yanlis"), "1.1.1.1", default));

        Assert.Equal(1, verifiesAfterUnknown);          // hesap yokken de bir doğrulama maliyeti ödendi
        Assert.Equal(2, hasher.Verifies);
        Assert.Equal(yok.Message, yanlis.Message);       // iki durumda aynı mesaj
        Assert.Equal(HttpStatusCode.Unauthorized, yok.Status);
    }

    [Theory]
    [InlineData("2026-12/abc.pdf", true)]
    [InlineData("../uploads-evil/x.pdf", false)]
    [InlineData("../../etc/passwd", false)]
    [InlineData("..", false)]
    public void Dosya_yolu_kok_klasorun_disina_cikamaz(string rel, bool inside)
    {
        rel = rel.Replace('/', Path.DirectorySeparatorChar); // Windows ve Linux'ta aynı sonucu versin
        var root = Path.Combine(Path.GetTempPath(), "stajdesk-uploads");
        var storage = new FileStorage(Options.Create(new FileStorageOptions { Root = root }), new TestWorld().Db, NullLogger<FileStorage>.Instance);

        var full = storage.Resolve(rel);

        Assert.Equal(inside, full is not null);
        if (inside) Assert.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, full);
    }

    [Fact]
    public void Kardes_klasor_ayni_onekle_baslasa_bile_reddedilir()
    {
        var root = Path.Combine(Path.GetTempPath(), "uploads");
        var storage = new FileStorage(Options.Create(new FileStorageOptions { Root = root }), new TestWorld().Db, NullLogger<FileStorage>.Instance);

        Assert.Null(storage.Resolve(Path.Combine("..", "uploads-evil", "x.pdf")));
    }
}
