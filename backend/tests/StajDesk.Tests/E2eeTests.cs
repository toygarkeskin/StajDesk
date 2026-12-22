using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>
/// Sunucu tarafı E2EE kuralları. İçerik şifrelemesinin kendisi istemcide (Olm) yapılır ve istemci testlerinde doğrulanır;
/// burada sunucunun içeriği görmeden yalnızca dağıtım, kapsam, sahiplik ve tek kullanımlık anahtar kurallarını doğru uyguladığı sınanır.
/// </summary>
public class E2eeTests
{
    private readonly TestWorld w = new();
    private E2eeService Svc => new(w.Db, w.Events, new NullTime(), NullLogger<E2eeService>.Instance);
    private sealed class NullTime : TimeProvider { }

    private static string Key(int n) => new string((char)('A' + n % 26), 43);

    private async Task<DeviceDto> Device(User u, int n, string? name = null) =>
        await Svc.RegisterDeviceAsync(TestWorld.Ctx(u), new RegisterDeviceRequest(name ?? "Tarayıcı", Key(n), Key(n + 100)), default);

    private static SendE2eeRequest Msg(Guid to, Guid from, params Guid[] targets) =>
        new(to, from, targets.Select(t => new EnvelopeRequest(t, 1, "cipher")).ToList());

    [Fact]
    public async Task Cihaz_kaydi_anahtar_bicimini_benzersizligi_ve_siniri_dogrular()
    {
        await Assert.ThrowsAsync<AppException>(() => Svc.RegisterDeviceAsync(w.EmployeeCtx, new RegisterDeviceRequest("x", "kisa", Key(1)), default));
        await Device(w.Employee, 1);
        await Assert.ThrowsAsync<AppException>(() => Svc.RegisterDeviceAsync(w.AgentCtx, new RegisterDeviceRequest("x", Key(1), Key(2)), default)); // aynı kimlik anahtarı
        for (var i = 2; i <= 10; i++) await Device(w.Employee, i);
        await Assert.ThrowsAsync<AppException>(() => Device(w.Employee, 11)); // 10 sınırı
    }

    [Fact]
    public async Task Tek_kullanimlik_anahtar_yalnizca_bir_kez_verilir()
    {
        var d = await Device(w.Employee, 1);
        await Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("k1", Key(20)), new("k2", Key(21))]), default);
        var a = (await Svc.ClaimAsync(w.AgentCtx, w.Employee.Id, null, default)).Single();
        var b = (await Svc.ClaimAsync(w.AgentCtx, w.Employee.Id, null, default)).Single();
        var c = (await Svc.ClaimAsync(w.AgentCtx, w.Employee.Id, null, default)).Single();
        Assert.NotNull(a.OneTimeKey);
        Assert.NotNull(b.OneTimeKey);
        Assert.NotEqual(a.OneTimeKey!.KeyId, b.OneTimeKey!.KeyId);
        Assert.Null(c.OneTimeKey); // tükendi
        Assert.Equal(0, await Svc.KeyCountAsync(w.EmployeeCtx, d.Id, default));
    }

    [Fact]
    public async Task Baskasinin_cihazina_anahtar_yuklenemez_ve_yinelenen_kimlik_reddedilir()
    {
        var d = await Device(w.Employee, 1);
        await Assert.ThrowsAsync<AppException>(() => Svc.UploadKeysAsync(w.AgentCtx, d.Id, new UploadKeysRequest([new("k", Key(30))]), default));
        await Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("k", Key(30))]), default);
        await Assert.ThrowsAsync<AppException>(() => Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("k", Key(31))]), default));
        await Assert.ThrowsAsync<AppException>(() => Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("z", "gecersiz")]), default));
    }

    [Fact]
    public async Task Yaniti_kaybolan_anahtar_yuklemesi_ayni_anahtarlarla_yinelenebilir()
    {
        var d = await Device(w.Employee, 1);
        await Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("k1", Key(30)), new("k2", Key(31))]), default);
        await Svc.ClaimAsync(w.AgentCtx, w.Employee.Id, null, default); // biri bu arada kullanıldı

        var count = await Svc.UploadKeysAsync(w.EmployeeCtx, d.Id, new UploadKeysRequest([new("k1", Key(30)), new("k2", Key(31)), new("k3", Key(32))]), default);

        Assert.Equal(2, count); // kullanılan anahtar geri gelmez, yalnızca k3 eklenir
        Assert.Equal(2, await Svc.KeyCountAsync(w.EmployeeCtx, d.Id, default));
    }

    [Fact]
    public async Task Gonderim_alicinin_ve_gondericinin_tum_cihazlarini_kapsamak_zorundadir()
    {
        var me1 = await Device(w.Employee, 1);
        var me2 = await Device(w.Employee, 2);
        var r1 = await Device(w.Agent, 3);
        var r2 = await Device(w.Agent, 4);
        // Alıcının r2 cihazı eksik: reddedilir (sessizce atlanmaz)
        var ex = await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, me2.Id), default));
        Assert.Equal("E2EE_DEVICES_CHANGED", ex.Code);
        // Göndericinin diğer cihazı (me2) eksik
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, r2.Id), default));
        // Tam kapsam
        var sent = await Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, r2.Id, me2.Id), default);
        Assert.True(sent.Id > 0);
        Assert.Equal(3, await w.Db.E2eeEnvelopes.CountAsync());
        // Bildirimde içerik yok
        Assert.DoesNotContain(w.Events.Events.OfType<StajDesk.Infrastructure.Messaging.DirectNotificationEvent>(), e => e.Message.Contains("cipher"));
    }

    [Fact]
    public async Task Gonderim_yabanci_cihaza_kendi_cihazi_olmayan_gondericiye_ve_yinelenen_zarfa_izin_vermez()
    {
        var me1 = await Device(w.Employee, 1);
        var r1 = await Device(w.Agent, 3);
        var other = await Device(w.OtherEmployee, 5);
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, other.Id), default)); // üçüncü kişinin cihazı
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, r1.Id, r1.Id), default));              // başkasının cihazıyla gönderim
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, r1.Id), default));     // yinelenen zarf
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, Msg(w.Employee.Id, me1.Id, r1.Id), default));         // kendine
        await Assert.ThrowsAsync<AppException>(() => Svc.SendAsync(w.EmployeeCtx, new SendE2eeRequest(w.Agent.Id, me1.Id, [new EnvelopeRequest(r1.Id, 7, "x")]), default)); // geçersiz tür
        Assert.Empty(await w.Db.E2eeMessages.ToListAsync());
    }

    [Fact]
    public async Task Gelen_kutusu_yalnizca_o_cihaza_sifrelenen_zarflari_gosterir_okundu_ve_okunmamis_sayisi_calisir()
    {
        var me1 = await Device(w.Employee, 1);
        var r1 = await Device(w.Agent, 3);
        var r2 = await Device(w.Agent, 4);
        await Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id, r2.Id), default);

        var onR1 = await Svc.InboxAsync(w.AgentCtx, r1.Id, w.Employee.Id, 0, default);
        Assert.Single(onR1);
        Assert.Equal(Key(1), onR1[0].SenderIdentityKey);
        // r2 kendi zarfını görür; Employee r1'in cihazından okuyamaz
        Assert.Single(await Svc.InboxAsync(w.AgentCtx, r2.Id, w.Employee.Id, 0, default));
        await Assert.ThrowsAsync<AppException>(() => Svc.InboxAsync(w.EmployeeCtx, r1.Id, w.Agent.Id, 0, default));
        // Üçüncü kişi konuşmayı göremez
        var o = await Device(w.OtherEmployee, 9);
        Assert.Empty(await Svc.InboxAsync(TestWorld.Ctx(w.OtherEmployee), o.Id, w.Employee.Id, 0, default));
        // after filtresi
        Assert.Empty(await Svc.InboxAsync(w.AgentCtx, r1.Id, w.Employee.Id, onR1[0].Id, default));

        Assert.Equal(1, await Svc.UnreadAsync(w.Agent.Id, default));
        Assert.Equal(1, (await Svc.ConversationsAsync(w.AgentCtx, default)).Single().Unread);
        await Svc.MarkReadAsync(w.AgentCtx, w.Employee.Id, default);
        Assert.Equal(0, await Svc.UnreadAsync(w.Agent.Id, default));
    }

    [Fact]
    public async Task Kaldirilan_cihaz_kapsamdan_cikar_ve_anahtarlari_silinir()
    {
        var me1 = await Device(w.Employee, 1);
        var r1 = await Device(w.Agent, 3);
        var r2 = await Device(w.Agent, 4);
        await Svc.UploadKeysAsync(w.AgentCtx, r2.Id, new UploadKeysRequest([new("k", Key(40))]), default);
        await Svc.RevokeDeviceAsync(w.AgentCtx, r2.Id, default);
        await Assert.ThrowsAsync<AppException>(() => Svc.RevokeDeviceAsync(w.EmployeeCtx, r1.Id, default)); // başkasının cihazı
        Assert.Empty(await w.Db.E2eeOneTimeKeys.ToListAsync());
        await Svc.SendAsync(w.EmployeeCtx, Msg(w.Agent.Id, me1.Id, r1.Id), default); // r2 artık gerekli değil
        Assert.Single(await Svc.DevicesOfAsync(w.Agent.Id, default));
    }

    [Fact]
    public async Task Duz_metin_gonderim_kapali()
    {
        var svc = new CollaborationService(w.Db, w.Events, new NullCache(), w.Clock);
        var ex = await Assert.ThrowsAsync<AppException>(() => svc.SendAsync(new SendMessageRequest(w.Agent.Id, "merhaba"), w.EmployeeCtx, default));
        Assert.Equal("PLAINTEXT_DISABLED", ex.Code);
    }
}
