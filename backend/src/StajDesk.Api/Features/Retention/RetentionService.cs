using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>
/// Saklama süresi dolan teknik kayıtları siler ya da önizlemede yalnızca sayar. Talep, başvuru, mesaj, hesap ve dosyalara dokunmaz.
/// </summary>
public class RetentionService(AppDbContext db, IOptions<RetentionOptions> options, TimeProvider clock, ILogger<RetentionService> logger)
{
    public const string AuditAction = "RetentionCleanup";
    private const int BatchSize = 1000;

    public async Task<RetentionResult> RunAsync(CancellationToken ct)
    {
        var o = options.Value;
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (o.Mode == RetentionMode.Off) return new(counts, true);

        var now = clock.GetUtcNow().UtcDateTime;
        var complete = true;

        async Task Clean<T, TKey>(string name, int days, Func<DateTime, Expression<Func<T, bool>>> expired, Expression<Func<T, TKey>> key) where T : class
        {
            if (days == 0) return;
            var rows = db.Set<T>().Where(expired(now.AddDays(-days)));
            var count = 0;
            try
            {
                if (o.Mode == RetentionMode.Preview) count = await rows.CountAsync(ct);
                else
                {
                    // Parça parça: uzun süren tek bir silme tabloyu kilitlemesin
                    int deleted;
                    do
                    {
                        deleted = await rows.OrderBy(key).Take(BatchSize).ExecuteDeleteAsync(ct);
                        count += deleted;
                    } while (deleted == BatchSize);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Bir türdeki hata diğerlerini durdurmaz; o ana kadar silinenler yine sayılır
                complete = false;
                logger.LogWarning("Saklama temizliği {Table} için tamamlanamadı: {Error}", name, ex.Message);
            }
            if (count > 0) counts[name] = count;
        }

        await Clean<RefreshToken, long>("refresh_tokens", o.SessionDays, limit => t => t.ExpiresAt < limit, t => t.Id);
        await Clean<LoginChallenge, Guid>("login_challenges", o.SessionDays, limit => c => c.ExpiresAt < limit, c => c.Id);
        await Clean<PasskeyChallenge, Guid>("passkey_challenges", o.SessionDays, limit => c => c.ExpiresAt < limit, c => c.Id);
        await Clean<OutboxMessage, long>("outbox_messages", o.OutboxDays, limit => m => m.PublishedAt != null && m.PublishedAt < limit, m => m.Id);
        await Clean<Notification, long>("notifications", o.NotificationDays, limit => n => n.CreatedAt < limit, n => n.Id);
        await Clean<AuditLog, long>("audit_logs", o.AuditDays, limit => a => a.CreatedAt < limit, a => a.Id);

        var summary = JsonSerializer.Serialize(counts);
        if (o.Mode == RetentionMode.Preview)
            logger.LogInformation("Saklama temizliği önizlemesi, hiçbir şey silinmedi. Süresi dolan kayıtlar: {Counts}", summary);
        else if (counts.Count > 0)
        {
            logger.LogInformation("Saklama temizliği yapıldı. Silinen kayıtlar: {Counts}", summary);
            db.AuditLogs.Add(new AuditLog { Action = AuditAction, EntityType = "Retention", Changes = summary, CreatedAt = now }); // sütun jsonb
            await db.SaveChangesAsync(CancellationToken.None); // silme yapıldıysa izi, kapanış sırasında bile yazılır
        }
        return new(counts, complete);
    }
}
