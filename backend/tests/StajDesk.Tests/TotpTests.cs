using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Security;

namespace StajDesk.Tests;

public class TotpTests
{
    private const string Password = "Dogru-Parola-1";
    private readonly TestWorld w = new();
    private readonly MutableClock clock = new(TestWorld.Now);
    private readonly PasswordHasher<User> hasher = new();
    private readonly FakeEmailSender mail = new();
    private readonly LoginRateLimiter limiter;
    private readonly TotpService totp;
    private readonly LoginCodeService emailCodes;
    private readonly AuthService auth;

    public TotpTests()
    {
        var jwt = Options.Create(new JwtOptions { Key = new string('k', 48) });
        var memory = new MemoryLoginCounterStore(clock);
        limiter = new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance);
        totp = new TotpService(w.Db, hasher, limiter, clock, NullLogger<TotpService>.Instance);
        emailCodes = new LoginCodeService(w.Db, mail, Options.Create(new LoginCodeOptions()), clock, NullLogger<LoginCodeService>.Instance);
        auth = new AuthService(w.Db, hasher, new JwtTokenService(jwt, clock), limiter, jwt, clock, emailCodes, null!, totp, new FakeSessions(), NullLogger<AuthService>.Instance);
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, Password);
        w.Db.SaveChanges();
    }

    private string Code(string secret, int offset = 0) => TotpCode.Compute(secret, TotpCode.StepAt(clock.Now) + offset);

    /// <summary>Özelliği açar ve saati bir sonraki koda ilerletir.</summary>
    private async Task<(string Secret, IReadOnlyList<string> Recovery)> EnableAsync()
    {
        var setup = await totp.BeginAsync(w.Employee.Id, Password, "1.1.1.1", default);
        var codes = await totp.ConfirmAsync(w.Employee.Id, Code(setup.Secret), "1.1.1.1", default);
        clock.Now = clock.Now.AddMinutes(1);
        return (setup.Secret, codes.Codes);
    }

    private async Task<LoginChallengeDto> LoginAsync()
    {
        var (res, refresh) = await auth.LoginAsync(new LoginRequest(w.Employee.Email, Password), "1.1.1.1", default);
        Assert.Null(refresh);
        Assert.Null(res.Auth);
        return res.Challenge!;
    }

    private Task<(AuthResponse Response, string RefreshToken)> Verify(LoginChallengeDto c, string code, string ip = "1.1.1.1") =>
        auth.VerifyLoginCodeAsync(new VerifyLoginCodeRequest(c.ChallengeId, code), ip, default);

    [Theory] // RFC 6238 Ek B (SHA-1), son 6 hane
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void Kodlar_RFC_6238_ornekleriyle_ayni(long unix, string expected)
    {
        var secret = TotpCode.ToBase32(Encoding.ASCII.GetBytes("12345678901234567890"));
        Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", secret);
        Assert.Equal(expected, TotpCode.Compute(secret, unix / 30));
    }

    [Fact]
    public async Task Acikken_giris_uygulama_kodu_ister_ve_eposta_gondermez()
    {
        var (secret, _) = await EnableAsync();
        var c = await LoginAsync();
        Assert.True(c.UsesApp);
        Assert.Empty(mail.Sent);
        var (res, refresh) = await Verify(c, Code(secret));
        Assert.Equal(w.Employee.Id, res.User.Id);
        Assert.NotEmpty(refresh);
    }

    [Fact]
    public async Task Kurulum_onaylanmadan_eposta_kodu_surer()
    {
        await totp.BeginAsync(w.Employee.Id, Password, null, default);
        var c = await LoginAsync();
        Assert.False(c.UsesApp);
        Assert.Single(mail.Sent);
    }

    [Fact]
    public async Task Ayni_kod_ikinci_kez_kabul_edilmez()
    {
        var (secret, _) = await EnableAsync();
        var code = Code(secret);
        await Verify(await LoginAsync(), code);
        var second = await LoginAsync();
        await Assert.ThrowsAsync<ValidationAppException>(() => Verify(second, code));
        clock.Now = clock.Now.AddSeconds(30);
        await Verify(second, Code(secret));
    }

    [Fact]
    public async Task Saat_sapmasi_bir_adim_kabul_edilir_iki_adim_edilmez()
    {
        var (secret, _) = await EnableAsync();
        clock.Now = clock.Now.AddMinutes(5);
        var c = await LoginAsync();
        await Assert.ThrowsAsync<ValidationAppException>(() => Verify(c, Code(secret, -2)));
        await Assert.ThrowsAsync<ValidationAppException>(() => Verify(c, Code(secret, 2)));
        await Verify(c, Code(secret, -1));
    }

    [Fact]
    public async Task Uygulama_adimi_eposta_koduna_dusurulemez()
    {
        // Açılmadan önce alınmış e-posta kodu da sonradan işe yaramamalı
        var old = await LoginAsync();
        var oldCode = mail.LastCode;
        await EnableAsync();
        await Assert.ThrowsAsync<AppException>(() => Verify(old, oldCode));

        var c = await LoginAsync();
        clock.Now = clock.Now.AddMinutes(1);
        var ex = await Assert.ThrowsAsync<AppException>(() => auth.ResendLoginCodeAsync(c.ChallengeId, default));
        Assert.Equal("CODE_EXPIRED", ex.Code);
        Assert.Single(mail.Sent);
        await Assert.ThrowsAsync<AppException>(() => emailCodes.VerifyAsync(new VerifyLoginCodeRequest(c.ChallengeId, "000000"), default));
    }

    [Fact]
    public async Task Hatali_denemeler_yeni_girisle_sifirlanmaz()
    {
        var (secret, _) = await EnableAsync();
        var c = await LoginAsync();
        var wrong = Enumerable.Range(0, 10).Select(i => i.ToString("D6")).First(x => Enumerable.Range(-1, 3).All(o => Code(secret, o) != x));
        for (var i = 0; i < 4; i++) await Assert.ThrowsAsync<ValidationAppException>(() => Verify(c, wrong));
        Assert.Equal("TOO_MANY_ATTEMPTS", (await Assert.ThrowsAsync<AppException>(() => Verify(c, wrong))).Code);

        var fresh = await LoginAsync(); // parola doğru: yeni adım açılır ama kod hakkı açılmaz
        Assert.Equal("TOO_MANY_ATTEMPTS", (await Assert.ThrowsAsync<AppException>(() => Verify(fresh, Code(secret)))).Code);

        clock.Now = clock.Now.AddMinutes(6);
        await Verify(await LoginAsync(), Code(secret));
    }

    [Fact]
    public async Task Yedek_kod_bir_kez_calisir_duz_saklanmaz_ve_kaydedilir()
    {
        var (_, recovery) = await EnableAsync();
        Assert.Equal(TotpService.RecoveryCodeCount, recovery.Distinct().Count());
        Assert.Matches("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$", recovery[0]);
        Assert.DoesNotContain(await w.Db.TotpRecoveryCodes.ToListAsync(), r => recovery.Contains(r.CodeHash));

        await Verify(await LoginAsync(), recovery[0].ToLowerInvariant().Replace("-", " "));
        Assert.Equal(9, (await totp.StatusAsync(w.Employee.Id, default)).RecoveryCodesLeft);
        Assert.Single(await w.Db.AuditLogs.Where(a => a.Action == "TotpRecoveryUsed").ToListAsync());
        var again = await LoginAsync();
        await Assert.ThrowsAsync<ValidationAppException>(() => Verify(again, recovery[0]));
    }

    [Fact]
    public async Task Acma_kapatma_ve_yenileme_parola_ister()
    {
        await Assert.ThrowsAsync<ValidationAppException>(() => totp.BeginAsync(w.Employee.Id, "yanlis", "1.1.1.1", default));
        var (_, recovery) = await EnableAsync();
        await Assert.ThrowsAsync<ValidationAppException>(() => totp.DisableAsync(w.Employee.Id, "yanlis", "1.1.1.1", default));
        await Assert.ThrowsAsync<ValidationAppException>(() => totp.RenewRecoveryCodesAsync(w.Employee.Id, "yanlis", "1.1.1.1", default));
        await Assert.ThrowsAsync<AppException>(() => totp.BeginAsync(w.Employee.Id, Password, "1.1.1.1", default)); // açıkken anahtar değişmez

        var renewed = await totp.RenewRecoveryCodesAsync(w.Employee.Id, Password, "1.1.1.1", default);
        Assert.Empty(renewed.Codes.Intersect(recovery));
        Assert.Equal(10, await w.Db.TotpRecoveryCodes.CountAsync());

        await totp.DisableAsync(w.Employee.Id, Password, "1.1.1.1", default);
        Assert.Empty(await w.Db.TotpRecoveryCodes.ToListAsync());
        Assert.False((await LoginAsync()).UsesApp);
    }

    [Fact]
    public async Task Yarim_kurulum_15_dakika_sonra_onaylanamaz()
    {
        var setup = await totp.BeginAsync(w.Employee.Id, Password, null, default);
        clock.Now = clock.Now.AddMinutes(16);
        await Assert.ThrowsAsync<AppException>(() => totp.ConfirmAsync(w.Employee.Id, Code(setup.Secret), null, default));
        Assert.False(await totp.IsEnabledAsync(w.Employee.Id, default));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Parola_sifirlama_ve_hesap_kapatma_kaydi_siler(bool reset)
    {
        await EnableAsync();
        var users = new UserService(w.Db, hasher, w.Events, new NullCache(), new FakeSessions(), new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);
        if (reset) await users.ResetPasswordAsync(w.Employee.Id, w.ManagerCtx, default);
        else await users.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x"), w.ManagerCtx, default);
        Assert.Empty(await w.Db.TotpCredentials.ToListAsync());
        Assert.Empty(await w.Db.TotpRecoveryCodes.ToListAsync());
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData(" 123456 ", true)]
    [InlineData("ABCD-EFGH-2345-abcd", true)]
    [InlineData("ABCDEFGH2345ABCD", true)]
    [InlineData("12345a", false)]
    [InlineData("ABCD-EFGH", false)]
    public void Giris_kodu_bicimi(string code, bool valid) =>
        Assert.Equal(valid, new VerifyLoginCodeValidator().Validate(new VerifyLoginCodeRequest(Guid.NewGuid(), code)).IsValid);
}
