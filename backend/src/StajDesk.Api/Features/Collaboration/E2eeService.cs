using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Api.Features;

public record RegisterDeviceRequest(string Name, string IdentityKey, string SigningKey);
public record OneTimeKeyDto(string KeyId, string Key);
public record ClaimRequest(List<Guid>? DeviceIds);
public record UploadKeysRequest(List<OneTimeKeyDto> Keys);
public record DeviceDto(Guid Id, string Name, string IdentityKey, string SigningKey, DateTime CreatedAt, DateTime? LastSeenAt);
public record ClaimedDeviceDto(Guid DeviceId, string Name, string IdentityKey, string SigningKey, OneTimeKeyDto? OneTimeKey);
public record EnvelopeRequest(Guid DeviceId, int Type, string Ciphertext);
public record SendE2eeRequest(Guid RecipientId, Guid SenderDeviceId, List<EnvelopeRequest> Envelopes);
public record E2eeSentDto(long Id, DateTime CreatedAt);
public record E2eeItemDto(long Id, Guid SenderId, Guid SenderDeviceId, string SenderIdentityKey, DateTime CreatedAt, DateTime? ReadAt, int Type, string Ciphertext);
public record E2eeConversationDto(UserRef User, string? JobTitle, DateTime LastAt, int Unread, bool LastFromMe, long LastMessageId);

/// <summary>
/// Uçtan uca şifreli mesajlaşmanın sunucu tarafı: yalnızca açık anahtarları dağıtır ve şifreli zarfları taşır.
/// Sunucu içeriği çözemez; zarfın bir cihaza ait olup olmadığını, gönderenin tüm hedef cihazları kapsayıp kapsamadığını ve boyut sınırlarını denetler.
/// </summary>
public class E2eeService(AppDbContext db, IEventBus events, TimeProvider clock, ILogger<E2eeService> logger)
{
    public const int MaxDevicesPerUser = 10, MaxUnclaimedKeys = 100, MaxEnvelopes = 40, MaxCiphertext = 16_000;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Olm anahtarları: 32 baytın dolgusuz base64'ü (43 karakter).</summary>
    private static bool ValidKey(string? k) => k is { Length: 43 } && k.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '/');

    // ---------------------------------------------------------------- cihazlar
    public async Task<DeviceDto> RegisterDeviceAsync(UserContext me, RegisterDeviceRequest req, CancellationToken ct)
    {
        if (!ValidKey(req.IdentityKey) || !ValidKey(req.SigningKey)) throw AppException.BadRequest("Cihaz anahtarları geçersiz.");
        using var gate = await KeyedLock.AcquireAsync($"e2ee-device:{me.Id}", ct);
        if (await db.E2eeDevices.CountAsync(d => d.UserId == me.Id && d.RevokedAt == null, ct) >= MaxDevicesPerUser)
            throw AppException.BadRequest($"En fazla {MaxDevicesPerUser} cihaz kaydedebilirsiniz. Kullanmadığınız cihazları kaldırın.");
        if (await db.E2eeDevices.AnyAsync(d => d.IdentityKey == req.IdentityKey, ct)) throw AppException.Conflict("Bu cihaz anahtarı zaten kayıtlı.");
        var name = string.IsNullOrWhiteSpace(req.Name) ? "Tarayıcı" : req.Name.Trim();
        var d = new E2eeDevice { UserId = me.Id, Name = name.Length > 80 ? name[..80] : name, IdentityKey = req.IdentityKey, SigningKey = req.SigningKey, CreatedAt = Now };
        db.E2eeDevices.Add(d);
        db.AuditLogs.Add(new AuditLog { UserId = me.Id, UserName = me.Name, Action = "E2eeDeviceAdded", EntityType = nameof(E2eeDevice), EntityId = d.Id.ToString(), CreatedAt = Now });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("E2EE cihazı kaydedildi {UserId}", me.Id);
        return ToDto(d);
    }

    public async Task<List<DeviceDto>> MyDevicesAsync(UserContext me, CancellationToken ct) =>
        (await db.E2eeDevices.AsNoTracking().Where(d => d.UserId == me.Id && d.RevokedAt == null).OrderBy(d => d.CreatedAt).ToListAsync(ct)).Select(ToDto).ToList();

    /// <summary>Bir kullanıcının aktif cihazlarının açık kimliği (parmak izi karşılaştırması için).</summary>
    public async Task<List<DeviceDto>> DevicesOfAsync(Guid userId, CancellationToken ct) =>
        (await db.E2eeDevices.AsNoTracking().Where(d => d.UserId == userId && d.RevokedAt == null).OrderBy(d => d.CreatedAt).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task RevokeDeviceAsync(UserContext me, Guid deviceId, CancellationToken ct)
    {
        var d = await db.E2eeDevices.FirstOrDefaultAsync(x => x.Id == deviceId && x.UserId == me.Id && x.RevokedAt == null, ct) ?? throw AppException.NotFound("Cihaz");
        d.RevokedAt = Now;
        db.E2eeOneTimeKeys.RemoveRange(await db.E2eeOneTimeKeys.Where(k => k.DeviceId == deviceId && k.ClaimedAt == null).ToListAsync(ct));
        db.AuditLogs.Add(new AuditLog { UserId = me.Id, UserName = me.Name, Action = "E2eeDeviceRevoked", EntityType = nameof(E2eeDevice), EntityId = deviceId.ToString(), CreatedAt = Now });
        await db.SaveChangesAsync(ct);
    }

    // ---------------------------------------------------------------- tek kullanımlık anahtarlar
    private async Task<E2eeDevice> OwnDeviceAsync(UserContext me, Guid deviceId, CancellationToken ct) =>
        await db.E2eeDevices.FirstOrDefaultAsync(d => d.Id == deviceId && d.UserId == me.Id && d.RevokedAt == null, ct) ?? throw AppException.NotFound("Cihaz");

    public async Task<int> UploadKeysAsync(UserContext me, Guid deviceId, UploadKeysRequest req, CancellationToken ct)
    {
        var device = await OwnDeviceAsync(me, deviceId, ct);
        if (req.Keys.Count is 0 or > MaxUnclaimedKeys) throw AppException.BadRequest("Anahtar sayısı geçersiz.");
        if (req.Keys.Any(k => !ValidKey(k.Key) || string.IsNullOrWhiteSpace(k.KeyId) || k.KeyId.Length > 32) || req.Keys.Select(k => k.KeyId).Distinct().Count() != req.Keys.Count)
            throw AppException.BadRequest("Anahtarlar geçersiz.");
        // Yanıtı kaybolan yükleme aynı anahtarlarla yinelenir: zaten kayıtlı olanlar atlanır. Aynı kimlikle farklı anahtar ise reddedilir.
        var ids = req.Keys.Select(k => k.KeyId).ToList();
        var known = await db.E2eeOneTimeKeys.AsNoTracking().Where(k => k.DeviceId == deviceId && ids.Contains(k.KeyId)).ToDictionaryAsync(k => k.KeyId, k => k.PublicKey, ct);
        if (req.Keys.Any(k => known.TryGetValue(k.KeyId, out var key) && key != k.Key)) throw AppException.Conflict("Bu anahtar kimliği daha önce kullanıldı.");
        var fresh = req.Keys.Where(k => !known.ContainsKey(k.KeyId)).ToList();
        var unclaimed = await db.E2eeOneTimeKeys.CountAsync(k => k.DeviceId == deviceId && k.ClaimedAt == null, ct);
        if (unclaimed + fresh.Count > MaxUnclaimedKeys) throw AppException.BadRequest("Cihazda zaten yeterli anahtar var.");
        db.E2eeOneTimeKeys.AddRange(fresh.Select(k => new E2eeOneTimeKey { DeviceId = deviceId, KeyId = k.KeyId, PublicKey = k.Key }));
        device.LastSeenAt = Now;
        await db.SaveChangesAsync(ct);
        return unclaimed + fresh.Count;
    }

    public async Task<int> KeyCountAsync(UserContext me, Guid deviceId, CancellationToken ct)
    {
        var d = await OwnDeviceAsync(me, deviceId, ct);
        d.LastSeenAt = Now;
        await db.SaveChangesAsync(ct);
        return await db.E2eeOneTimeKeys.CountAsync(k => k.DeviceId == deviceId && k.ClaimedAt == null, ct);
    }

    /// <summary>
    /// Bir kullanıcının her aktif cihazı için bir tek kullanımlık anahtar verir (oturum başlatmak için). Anahtar verilirken eşzamanlılık
    /// belirteciyle işaretlenir; aynı anahtarı iki gönderen alamaz. Anahtarı bitmiş cihaz için anahtar boş döner (gönderen mevcut oturumu kullanır).
    /// </summary>
    public async Task<List<ClaimedDeviceDto>> ClaimAsync(UserContext me, Guid userId, List<Guid>? onlyDevices, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)) throw AppException.NotFound("Kullanıcı");
        // İstemci yalnızca henüz oturumu olmayan cihazlar için anahtar ister; böylece gereksiz tek kullanımlık anahtar tüketilmez.
        var devices = await db.E2eeDevices.AsNoTracking().Where(d => d.UserId == userId && d.RevokedAt == null && (onlyDevices == null || onlyDevices.Contains(d.Id))).ToListAsync(ct);
        var result = new List<ClaimedDeviceDto>();
        foreach (var d in devices)
        {
            OneTimeKeyDto? claimed = null;
            for (var attempt = 0; attempt < 5 && claimed is null; attempt++)
            {
                var key = await db.E2eeOneTimeKeys.Where(k => k.DeviceId == d.Id && k.ClaimedAt == null).OrderBy(k => k.Id).FirstOrDefaultAsync(ct);
                if (key is null) break;
                key.ClaimedAt = Now;
                try { await db.SaveChangesAsync(ct); claimed = new OneTimeKeyDto(key.KeyId, key.PublicKey); }
                catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); } // başkası aldı: sıradakini dene
            }
            result.Add(new ClaimedDeviceDto(d.Id, d.Name, d.IdentityKey, d.SigningKey, claimed));
        }
        return result;
    }

    // ---------------------------------------------------------------- mesajlar
    public async Task<E2eeSentDto> SendAsync(UserContext me, SendE2eeRequest req, CancellationToken ct)
    {
        if (req.RecipientId == me.Id) throw AppException.BadRequest("Kendinize mesaj gönderemezsiniz.");
        if (req.Envelopes.Count is 0 or > MaxEnvelopes) throw AppException.BadRequest("Zarf sayısı geçersiz.");
        if (req.Envelopes.Any(e => e.Type is not (0 or 1) || string.IsNullOrEmpty(e.Ciphertext) || e.Ciphertext.Length > MaxCiphertext))
            throw AppException.BadRequest("Şifreli mesaj geçersiz.");
        if (req.Envelopes.Select(e => e.DeviceId).Distinct().Count() != req.Envelopes.Count) throw AppException.BadRequest("Bir cihaza yalnızca bir zarf gönderilebilir.");
        if (!await db.Users.AnyAsync(u => u.Id == req.RecipientId && u.IsActive, ct)) throw AppException.NotFound("Alıcı");
        await OwnDeviceAsync(me, req.SenderDeviceId, ct);

        // Kapsam: alıcının tüm aktif cihazları ve gönderenin diğer aktif cihazları. Eksik cihaz mesajı hiç alamazdı; sessizce atlanmaz.
        var required = await db.E2eeDevices.AsNoTracking()
            .Where(d => d.RevokedAt == null && ((d.UserId == req.RecipientId) || (d.UserId == me.Id && d.Id != req.SenderDeviceId))).Select(d => d.Id).ToListAsync(ct);
        var given = req.Envelopes.Select(e => e.DeviceId).ToHashSet();
        if (given.Except(required).Any()) throw AppException.BadRequest("Zarf, bu sohbete ait olmayan bir cihaza gönderilmiş.");
        var missing = required.Where(id => !given.Contains(id)).ToList();
        if (missing.Count > 0)
            throw new AppException(System.Net.HttpStatusCode.Conflict, "Alıcının ya da sizin cihaz listeniz değişti. Anahtarlar yenilenip yeniden denenecek.", "E2EE_DEVICES_CHANGED");

        var m = new E2eeMessage { SenderId = me.Id, SenderDeviceId = req.SenderDeviceId, RecipientId = req.RecipientId, CreatedAt = Now };
        m.Envelopes.AddRange(req.Envelopes.Select(e => new E2eeEnvelope { TargetDeviceId = e.DeviceId, Type = e.Type, Ciphertext = e.Ciphertext }));
        db.E2eeMessages.Add(m);
        // Bildirimde içerik yoktur: sunucu içeriği bilmez.
        events.Enqueue(new DirectNotificationEvent([req.RecipientId], "Yeni şifreli mesaj", $"{me.Name} size şifreli bir mesaj gönderdi.", "message", $"/messages?u={me.Id}") { ActorId = me.Id, ActorName = me.Name });
        await db.SaveChangesAsync(ct);
        return new E2eeSentDto(m.Id, m.CreatedAt);
    }

    /// <summary>İki kişi arasındaki ve bu cihaza şifrelenmiş mesajlar (kimlik sırasıyla). <paramref name="afterId"/> yalnızca yenileri getirir.</summary>
    public async Task<List<E2eeItemDto>> InboxAsync(UserContext me, Guid deviceId, Guid otherId, long afterId, CancellationToken ct)
    {
        await OwnDeviceAsync(me, deviceId, ct);
        var rows = await db.E2eeEnvelopes.AsNoTracking()
            .Where(e => e.TargetDeviceId == deviceId && e.MessageId > afterId
                        && ((e.Message.SenderId == me.Id && e.Message.RecipientId == otherId) || (e.Message.SenderId == otherId && e.Message.RecipientId == me.Id)))
            .OrderBy(e => e.MessageId).Take(200)
            .Select(e => new { e.MessageId, e.Message.SenderId, e.Message.SenderDeviceId, e.Message.CreatedAt, e.Message.ReadAt, e.Type, e.Ciphertext }).ToListAsync(ct);
        var senderDevs = rows.Select(r => r.SenderDeviceId).Distinct().ToList();
        var keys = await db.E2eeDevices.AsNoTracking().Where(d => senderDevs.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.IdentityKey, ct);
        return rows.Select(r => new E2eeItemDto(r.MessageId, r.SenderId, r.SenderDeviceId, keys.GetValueOrDefault(r.SenderDeviceId, ""), r.CreatedAt, r.ReadAt, r.Type, r.Ciphertext)).ToList();
    }

    /// <summary>Okundu bilgisi bir üstveridir (içerik değil). Alıcı, karşıdan gelen mesajları okunmuş işaretler.</summary>
    public async Task MarkReadAsync(UserContext me, Guid otherId, CancellationToken ct)
    {
        var unread = await db.E2eeMessages.Where(m => m.SenderId == otherId && m.RecipientId == me.Id && m.ReadAt == null).ToListAsync(ct);
        if (unread.Count == 0) return;
        foreach (var m in unread) m.ReadAt = Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<E2eeConversationDto>> ConversationsAsync(UserContext me, CancellationToken ct)
    {
        var msgs = await db.E2eeMessages.AsNoTracking().Where(m => m.SenderId == me.Id || m.RecipientId == me.Id).OrderByDescending(m => m.Id).Take(1000)
            .Select(m => new { m.Id, m.SenderId, m.RecipientId, m.CreatedAt, m.ReadAt }).ToListAsync(ct);
        var groups = msgs.GroupBy(m => m.SenderId == me.Id ? m.RecipientId : m.SenderId).ToList();
        var ids = groups.Select(g => g.Key).ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, Name = u.FirstName + " " + u.LastName, u.Email, Title = u.JobTitle == null ? null : u.JobTitle.Name }).ToDictionaryAsync(u => u.Id, ct);
        return groups.Where(g => users.ContainsKey(g.Key)).Select(g =>
        {
            var last = g.First();
            var u = users[g.Key];
            return new E2eeConversationDto(new UserRef(u.Id, u.Name, u.Email), u.Title, last.CreatedAt, g.Count(m => m.RecipientId == me.Id && m.ReadAt == null), last.SenderId == me.Id, last.Id);
        }).OrderByDescending(c => c.LastAt).ToList();
    }

    /// <summary>Benim gönderdiğim ve karşı tarafın okuduğu en büyük mesaj kimliği ("okundu" göstergesi için; içerik değil üstveri).</summary>
    public async Task<long> ReceiptAsync(UserContext me, Guid otherId, CancellationToken ct) =>
        await db.E2eeMessages.AsNoTracking().Where(m => m.SenderId == me.Id && m.RecipientId == otherId && m.ReadAt != null).Select(m => (long?)m.Id).MaxAsync(ct) ?? 0;

    public Task<int> UnreadAsync(Guid userId, CancellationToken ct) => db.E2eeMessages.CountAsync(m => m.RecipientId == userId && m.ReadAt == null, ct);

    private static DeviceDto ToDto(E2eeDevice d) => new(d.Id, d.Name, d.IdentityKey, d.SigningKey, d.CreatedAt, d.LastSeenAt);
}
