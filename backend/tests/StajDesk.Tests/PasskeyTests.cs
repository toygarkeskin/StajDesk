using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>
/// Passkey güvenlik kuralları: meydan okuma tek kullanımlık, kısa ömürlü ve amaca/kullanıcıya bağlıdır;
/// sahte yanıt reddedilir ve meydan okumayı tüketir (tekrar oynatma yok). Gerçek kriptografik doğrulamayı Fido2NetLib yapar.
/// </summary>
public class PasskeyTests
{
    private const string Password = "Dogru-Parola-1";
    private readonly TestWorld w = new();
    private readonly PasswordHasher<User> hasher = new();
    private readonly LoginRateLimiter limiter;

    public PasskeyTests()
    {
        var memory = new MemoryLoginCounterStore(w.Clock);
        limiter = new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance);
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, Password);
        w.Db.SaveChanges();
    }

    private PasskeyService Service(TimeProvider? clock = null) => new(w.Db,
        new Fido2(new Fido2Configuration { RPID = "localhost", RPName = "StajDesk", Origins = new HashSet<string> { "http://localhost:3100" } }),
        hasher, limiter, clock ?? w.Clock, NullLogger<PasskeyService>.Instance);

    private static JsonElement Json(object o) => JsonSerializer.SerializeToElement(o, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public async Task Kayit_secenekleri_kullanici_dogrulamasini_ve_kesfedilebilir_kimligi_zorunlu_kilar()
    {
        var begin = await Service().BeginRegisterAsync(w.Employee.Id, Password, "1.1.1.1", default);
        var o = (CredentialCreateOptions)begin.Options;
        Assert.Equal("localhost", o.Rp.Id);
        Assert.Equal(UserVerificationRequirement.Required, o.AuthenticatorSelection!.UserVerification);
        Assert.Equal(ResidentKeyRequirement.Required, o.AuthenticatorSelection.ResidentKey);
        Assert.Equal(AttestationConveyancePreference.None, o.Attestation);
        Assert.NotEmpty(o.Challenge);
        var stored = await w.Db.PasskeyChallenges.SingleAsync();
        Assert.Equal(PasskeyPurpose.Register, stored.Purpose);
        Assert.Equal(w.Employee.Id, stored.UserId);
    }

    [Fact]
    public async Task Kayit_mevcut_parolayi_ister_ve_denemeler_sinirlidir()
    {
        var s = Service();
        for (var i = 0; i < 5; i++)
        {
            var wrong = await Assert.ThrowsAsync<ValidationAppException>(() => s.BeginRegisterAsync(w.Employee.Id, "Yanlis-Parola-9", "1.1.1.1", default));
            Assert.True(wrong.Errors.ContainsKey("currentPassword"));
        }
        // Kilitlendikten sonra doğru parola da beklemeye takılır
        var locked = await Assert.ThrowsAsync<AppException>(() => s.BeginRegisterAsync(w.Employee.Id, Password, "1.1.1.1", default));
        Assert.Equal("TOO_MANY_ATTEMPTS", locked.Code);
        Assert.Empty(await w.Db.PasskeyChallenges.ToListAsync());
    }

    [Fact]
    public async Task Giris_secenekleri_hesap_listesi_sizdirmaz_ve_dogrulama_ister()
    {
        var begin = await Service().BeginLoginAsync(default);
        var o = (AssertionOptions)begin.Options;
        Assert.True(o.AllowCredentials is null or { Count: 0 });
        Assert.Equal(UserVerificationRequirement.Required, o.UserVerification);
        Assert.Equal("localhost", o.RpId);
    }

    [Fact]
    public async Task Sahte_giris_yaniti_reddedilir_ve_meydan_okuma_tekrar_kullanilamaz()
    {
        var s = Service();
        var begin = await s.BeginLoginAsync(default);
        var fake = new AuthenticatorAssertionRawResponse { Id = "AQID", RawId = [1, 2, 3], Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = [0], ClientDataJson = [0], Signature = [0] } };
        // Bilinmeyen kimlik bilgisi: 401
        await Assert.ThrowsAsync<AppException>(() => s.FinishLoginAsync(new PasskeyLoginFinish(begin.ChallengeId, fake), default));
        // Aynı meydan okuma ikinci kez kullanılamaz (başarısız olsa bile tüketilmiştir)
        var ex = await Assert.ThrowsAsync<AppException>(() => s.FinishLoginAsync(new PasskeyLoginFinish(begin.ChallengeId, fake), default));
        Assert.Contains("süresi doldu", ex.Message);
        Assert.NotNull((await w.Db.PasskeyChallenges.SingleAsync()).ConsumedAt);
    }

    [Fact]
    public async Task Meydan_okuma_5_dakika_sonra_gecersizdir()
    {
        var begin = await Service().BeginLoginAsync(default);
        var late = Service(new FixedClock(TestWorld.Now.AddMinutes(6)));
        var fake = new AuthenticatorAssertionRawResponse { Id = "AQ", RawId = [1], Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = [0], ClientDataJson = [0], Signature = [0] } };
        var ex = await Assert.ThrowsAsync<AppException>(() => late.FinishLoginAsync(new PasskeyLoginFinish(begin.ChallengeId, fake), default));
        Assert.Contains("süresi doldu", ex.Message);
    }

    [Fact]
    public async Task Kayit_meydan_okumasi_baska_kullanici_veya_baska_amacla_kullanilamaz()
    {
        var s = Service();
        var begin = await s.BeginRegisterAsync(w.Employee.Id, Password, "1.1.1.1", default);
        var fake = new AuthenticatorAttestationRawResponse { Id = "AQ", RawId = [1], Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse { AttestationObject = [0], ClientDataJson = [0] } };
        // Başka kullanıcı
        await Assert.ThrowsAsync<AppException>(() => s.FinishRegisterAsync(w.OtherEmployee.Id, new PasskeyRegisterFinish(begin.ChallengeId, "x", fake), default));
        // Giriş akışıyla (anonim) kayıt meydan okuması tüketilemez
        await Assert.ThrowsAsync<AppException>(() => s.FinishLoginAsync(new PasskeyLoginFinish(begin.ChallengeId, new AuthenticatorAssertionRawResponse { RawId = [1] }), default));
        Assert.Empty(await w.Db.PasskeyCredentials.ToListAsync());
    }

    [Fact]
    public async Task Silme_yalnizca_kendi_passkeyini_siler_ve_en_fazla_10_kayit_olur()
    {
        var mine = new PasskeyCredential { UserId = w.Employee.Id, CredentialId = [1], PublicKey = [1], Name = "A", CreatedAt = TestWorld.Now };
        w.Db.PasskeyCredentials.Add(mine);
        await w.Db.SaveChangesAsync();
        var s = Service();
        await Assert.ThrowsAsync<AppException>(() => s.RemoveAsync(w.OtherEmployee.Id, mine.Id, default));
        await s.RemoveAsync(w.Employee.Id, mine.Id, default);
        Assert.Empty(await w.Db.PasskeyCredentials.ToListAsync());

        for (var i = 0; i < 10; i++) w.Db.PasskeyCredentials.Add(new PasskeyCredential { UserId = w.Employee.Id, CredentialId = [(byte)(i + 10)], PublicKey = [1], Name = "k", CreatedAt = TestWorld.Now });
        await w.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<AppException>(() => s.BeginRegisterAsync(w.Employee.Id, Password, "1.1.1.1", default));
    }
}
