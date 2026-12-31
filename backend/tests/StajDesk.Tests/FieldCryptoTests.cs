using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Security;

namespace StajDesk.Tests;

public class FieldCryptoTests
{
    private static byte[] Key(byte seed) => Enumerable.Range(0, 32).Select(i => (byte)(seed + i)).ToArray();
    private static FieldCrypto Crypto(int current = 1, params int[] versions) =>
        new(versions.DefaultIfEmpty(1).ToDictionary(v => v, v => Key((byte)(v * 10))), current);

    [Fact]
    public void Sifreler_ve_cozer_ayni_deger_her_seferinde_farkli_sifreli_metin_uretir()
    {
        var c = Crypto();
        var a = c.Encrypt("0532 111 22 33", "User.Phone");
        var b = c.Encrypt("0532 111 22 33", "User.Phone");
        Assert.StartsWith("enc:v1:", a);
        Assert.NotEqual(a, b); // rastgele nonce
        Assert.DoesNotContain("0532", a);
        Assert.Equal("0532 111 22 33", c.Decrypt(a, "User.Phone"));
        Assert.Equal("Türkçe ğüşiöç 🙂", c.Decrypt(c.Encrypt("Türkçe ğüşiöç 🙂", "User.Bio"), "User.Bio"));
    }

    [Fact]
    public void Baska_alanin_baglaminda_cozulmez()
    {
        var c = Crypto();
        var enc = c.Encrypt("secret", "User.Phone");
        Assert.ThrowsAny<CryptographicException>(() => c.Decrypt(enc, "User.Bio"));
    }

    [Fact]
    public void Kurcalanan_veya_yanlis_anahtarli_deger_cozulmez()
    {
        var c = Crypto();
        var enc = c.Encrypt("secret", "User.Phone");
        var tampered = enc[..^3] + (enc.EndsWith("AAA") ? "BBB" : "AAA");
        Assert.ThrowsAny<Exception>(() => c.Decrypt(tampered, "User.Phone"));
        var other = new FieldCrypto(new Dictionary<int, byte[]> { [1] = Key(99) }, 1);
        Assert.ThrowsAny<CryptographicException>(() => other.Decrypt(enc, "User.Phone"));
    }

    [Fact]
    public void Duz_metin_eski_kayit_olarak_aynen_okunur_ve_donusum_gerektirir()
    {
        var c = Crypto();
        Assert.Equal("0532", c.Decrypt("0532", "User.Phone"));
        Assert.True(c.NeedsRotation("0532"));
        Assert.False(c.NeedsRotation(c.Encrypt("x", "User.Phone")));
        Assert.False(c.NeedsRotation(null));
    }

    [Fact]
    public void Anahtar_dondurme_eski_surumu_okur_yenisiyle_yazar()
    {
        var old = Crypto(1, 1).Encrypt("eski", "User.Bio");
        var both = Crypto(2, 1, 2);
        Assert.Equal("eski", both.Decrypt(old, "User.Bio"));
        Assert.True(both.NeedsRotation(old));
        var fresh = both.Encrypt("eski", "User.Bio");
        Assert.StartsWith("enc:v2:", fresh);
        Assert.False(both.NeedsRotation(fresh));
        // v1 anahtarı kaldırılırsa eski veri açık bir hatayla reddedilir (sessizce bozuk veri dönmez)
        Assert.Throws<CryptographicException>(() => Crypto(2, 2).Decrypt(old, "User.Bio"));
    }

    [Fact]
    public void Blind_index_deterministik_normalize_ve_baglama_ozeldir()
    {
        var c = Crypto();
        Assert.Equal(c.BlindIndex("Ali@Test.com ", "User.Email"), c.BlindIndex("ali@test.com", "User.Email"));
        Assert.NotEqual(c.BlindIndex("ali@test.com", "User.Email"), c.BlindIndex("ali@test.com", "User.Phone"));
        Assert.DoesNotContain("ali", c.BlindIndex("ali@test.com", "User.Email"));
    }

    [Fact]
    public void Gecersiz_anahtar_yapilandirmasi_acikca_reddedilir()
    {
        Assert.Throws<InvalidOperationException>(() => new FieldCrypto(new Dictionary<int, byte[]>(), 1));
        Assert.Throws<InvalidOperationException>(() => new FieldCrypto(new Dictionary<int, byte[]> { [1] = new byte[16] }, 1));
        Assert.Throws<InvalidOperationException>(() => new FieldCrypto(new Dictionary<int, byte[]> { [1] = Key(1) }, 2));
        Assert.Throws<InvalidOperationException>(() => FieldCrypto.FromConfig(new Dictionary<string, string?> { ["1"] = "###" }, 1));
        var ok = FieldCrypto.FromConfig(new Dictionary<string, string?> { ["1"] = Convert.ToBase64String(Key(1)), ["2"] = "" }, 1);
        Assert.Equal(1, ok.CurrentVersion);
    }

    [Fact]
    public void Kullanici_kisisel_alanlari_veritabanina_sifreli_yazilir_ve_okununca_cozulur()
    {
        var w = new TestWorld();
        var model = w.Db.Model.FindEntityType(typeof(User))!;
        foreach (var (prop, plain) in new (string, object)[] { ("Phone", "0532 000 00 00"), ("Bio", "Merhaba"), ("BirthDate", new DateOnly(1990, 5, 17)) })
        {
            var conv = model.FindProperty(prop)!.GetValueConverter()!;
            var stored = (string)conv.ConvertToProvider(plain)!;
            Assert.StartsWith("enc:v1:", stored);
            Assert.Equal(plain, conv.ConvertFromProvider(stored));
        }
        // Şifrelemeden önce yazılmış düz değerler (ve düz tarih metni) hâlâ okunur
        Assert.Equal(new DateOnly(1990, 5, 17), model.FindProperty("BirthDate")!.GetValueConverter()!.ConvertFromProvider("1990-05-17"));
        Assert.Equal("0532", model.FindProperty("Phone")!.GetValueConverter()!.ConvertFromProvider("0532"));
        // Şifrelenmeyen alanlar dönüştürücü almaz
        Assert.Null(model.FindProperty("Location")!.GetValueConverter());
    }

    [Fact]
    public async Task Denetim_gunlugu_sifreli_alanlarin_degerini_yazmaz()
    {
        _ = new TestWorld(); // sağlayıcıyı yapılandırır
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditInterceptor(new NullUser(), TimeProvider.System)).Options);
        db.Users.Add(new User { FirstName = "A", LastName = "B", Email = "a@b", Phone = "05321112233", Bio = "gizli not", BirthDate = new DateOnly(1991, 1, 2) });
        await db.SaveChangesAsync();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(User));
        Assert.DoesNotContain("05321112233", log.Changes);
        Assert.DoesNotContain("gizli not", log.Changes);
        Assert.DoesNotContain("1991", log.Changes);
        Assert.Contains("(encrypted)", log.Changes);
    }

    [Fact]
    public async Task Denetim_gunlugu_form_icerigini_ve_telefonlari_yazmaz()
    {
        _ = new TestWorld(); // sağlayıcıyı yapılandırır
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditInterceptor(new NullUser(), TimeProvider.System)).Options);
        var user = new User { FirstName = "A", LastName = "B", Email = "a@b" };
        var request = new AccountRequest { FirstName = "C", LastName = "D", Email = "c@d", Phone = "gizli-1", Note = "gizli-2" };
        var store = new Store { Code = "M1", Name = "Mağaza", Phone = "gizli-3" };
        var form = new FormSubmission { Number = "F-1", Data = """{"neden":"gizli-4"}""", Summary = "gizli-5", Amount = 1250 };
        db.AddRange(user, request, store, form);
        await db.SaveChangesAsync();

        // Güncellemede ne eski ne yeni değer yazılır
        user.DeactivationReason = "gizli-6";
        request.RejectReason = "gizli-7";
        store.Phone = "gizli-8";
        form.Data = """{"neden":"gizli-9"}""";
        await db.SaveChangesAsync();

        // Silmede de son değer yazılmaz
        db.Remove(store);
        await db.SaveChangesAsync();

        var logs = await db.AuditLogs.ToListAsync();
        Assert.All(logs, l => Assert.DoesNotContain("gizli-", l.Changes));
        // Alanın değiştiği ve gizli olmayan alanlar kayıtta kalır
        Assert.Equal(4, logs.Count(l => l.Action == "Update" && l.Changes!.Contains("(masked)")));
        Assert.Contains(logs, l => l.EntityType == nameof(Store) && l.Action == "Delete" && l.Changes!.Contains("(masked)"));
        Assert.Contains(logs, l => l.EntityType == nameof(FormSubmission) && l.Action == "Create" && l.Changes!.Contains("1250"));
    }

    private sealed class NullUser : ICurrentUser
    {
        public Guid? UserId => null;
        public string? UserName => null;
        public string? IpAddress => null;
    }
}
