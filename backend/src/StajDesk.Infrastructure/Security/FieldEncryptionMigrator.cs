using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Infrastructure.Security;

/// <summary>
/// Düz kalmış (şifrelemeden önce yazılmış) ya da eski anahtar sürümüyle şifrelenmiş kişisel verileri geçerli sürümle yeniden şifreler.
/// Açılışta çalışır; yapılacak iş yoksa hiçbir şey yazmaz. Tekrar çalıştırmak güvenlidir (idempotent) ve kesintiye uğrarsa kaldığı yerden sürer:
/// bir satırın yazımı atomiktir, okuma ise hem düz hem şifreli değeri çözer.
/// </summary>
public class FieldEncryptionMigrator(AppDbContext db, FieldCrypto crypto, ILogger<FieldEncryptionMigrator> logger)
{
    private const int Batch = 200;

    /// <summary>
    /// Veritabanındaki şifreli verinin yapılandırılan anahtarlarla çözülebildiğini doğrular; her alan ve anahtar sürümünden bir örnek dener.
    /// Yanlış anahtarla (ör. .env olmadan geri yükleme) uygulama sağlıklı görünür ama kimse giriş yapamaz; bu yüzden açılışta durdurulur.
    /// </summary>
    public async Task VerifyKeysAsync(CancellationToken ct = default)
    {
        var phones = await db.Database.SqlQuery<string>($"""
            SELECT DISTINCT ON (split_part("Phone", ':', 2)) "Phone" AS "Value" FROM users WHERE "Phone" LIKE 'enc:v%' ORDER BY split_part("Phone", ':', 2)
            """).ToListAsync(ct);
        var bios = await db.Database.SqlQuery<string>($"""
            SELECT DISTINCT ON (split_part("Bio", ':', 2)) "Bio" AS "Value" FROM users WHERE "Bio" LIKE 'enc:v%' ORDER BY split_part("Bio", ':', 2)
            """).ToListAsync(ct);
        var birthDates = await db.Database.SqlQuery<string>($"""
            SELECT DISTINCT ON (split_part("BirthDate", ':', 2)) "BirthDate" AS "Value" FROM users WHERE "BirthDate" LIKE 'enc:v%' ORDER BY split_part("BirthDate", ':', 2)
            """).ToListAsync(ct);
        var totpSecrets = await db.Database.SqlQuery<string>($"""
            SELECT DISTINCT ON (split_part("Secret", ':', 2)) "Secret" AS "Value" FROM totp_credentials WHERE "Secret" LIKE 'enc:v%' ORDER BY split_part("Secret", ':', 2)
            """).ToListAsync(ct);

        EnsureReadable(crypto,
        [
            .. phones.Select(v => (v, "User.Phone")),
            .. bios.Select(v => (v, "User.Bio")),
            .. birthDates.Select(v => (v, "User.BirthDate")),
            .. totpSecrets.Select(v => (v, "TotpCredential.Secret")),
        ]);
    }

    /// <exception cref="InvalidOperationException">Örneklerden biri çözülemiyorsa.</exception>
    public static void EnsureReadable(FieldCrypto crypto, IEnumerable<(string Stored, string Context)> samples)
    {
        foreach (var (stored, context) in samples)
        {
            try { crypto.Decrypt(stored, context); }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                throw new InvalidOperationException(
                    $"Şifreleme anahtarı veritabanıyla uyuşmuyor ({context} çözülemedi). Bu veritabanı yazılırken kullanılan ENCRYPTION_KEY değerini .env dosyasına geri koyun.", ex);
            }
        }
    }

    /// <returns>Yeniden şifrelenen kullanıcı sayısı.</returns>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var current = $"{FieldCrypto.Prefix}{crypto.CurrentVersion}:%";
        var total = 0;
        while (true)
        {
            // Kimlikler ham SQL ile seçilir: dönüştürücü ham değeri (sürüm önekini) görmemizi engeller.
            var ids = await db.Database.SqlQuery<Guid>($"""
                SELECT "Id" AS "Value" FROM users
                WHERE ("Phone" IS NOT NULL AND "Phone" NOT LIKE {current})
                   OR ("Bio" IS NOT NULL AND "Bio" NOT LIKE {current})
                   OR ("BirthDate" IS NOT NULL AND "BirthDate" NOT LIKE {current})
                ORDER BY "Id" LIMIT {Batch}
                """).ToListAsync(ct);
            if (ids.Count == 0) break;

            var users = await db.Users.Where(u => ids.Contains(u.Id)).ToListAsync(ct);
            foreach (var u in users)
            {
                // Değer değişmediği için denetim günlüğüne yazılmaz; yalnızca saklanan biçim yenilenir.
                if (u.Phone is not null) db.Entry(u).Property(x => x.Phone).IsModified = true;
                if (u.Bio is not null) db.Entry(u).Property(x => x.Bio).IsModified = true;
                if (u.BirthDate is not null) db.Entry(u).Property(x => x.BirthDate).IsModified = true;
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            total += users.Count;
            if (users.Count == 0) break; // seçilen satırlar yüklenemediyse sonsuz döngüden kaçın
        }
        while (true)
        {
            var ids = await db.Database.SqlQuery<Guid>($"""
                SELECT "UserId" AS "Value" FROM totp_credentials WHERE "Secret" NOT LIKE {current} ORDER BY "UserId" LIMIT {Batch}
                """).ToListAsync(ct);
            if (ids.Count == 0) break;
            var items = await db.TotpCredentials.Where(t => ids.Contains(t.UserId)).ToListAsync(ct);
            foreach (var t in items) db.Entry(t).Property(x => x.Secret).IsModified = true;
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            if (items.Count == 0) break;
            logger.LogInformation("Doğrulama uygulaması anahtarları v{Version} anahtarıyla şifrelendi: {Count} kayıt", crypto.CurrentVersion, items.Count);
        }
        if (total > 0) logger.LogInformation("Kişisel veri alanları v{Version} anahtarıyla şifrelendi: {Count} kullanıcı", crypto.CurrentVersion, total);
        return total;
    }
}
