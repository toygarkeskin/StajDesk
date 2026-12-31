using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>Yılbaşı görünümünün yönetim ayarı ve herkese açık durumu.</summary>
public class SeasonalThemeService(AppDbContext db, ICacheService cache, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<SeasonalThemeDto> GetAsync(CancellationToken ct)
    {
        var t = await db.SeasonalThemes.AsNoTracking().FirstOrDefaultAsync(x => x.Key == SeasonalTheme.NewYear, ct);
        return new SeasonalThemeDto(t?.IsActive ?? false, t?.EndsAt, t?.IsLive(Now) ?? false);
    }

    public async Task<SeasonalThemeDto> SaveAsync(SaveSeasonalThemeRequest req, CancellationToken ct)
    {
        var endsAt = req.EndsAt?.ToUniversalTime();
        if (req.IsActive && endsAt <= Now) throw AppException.BadRequest("Bitiş tarihi ileri bir tarih olmalıdır.");
        var t = await db.SeasonalThemes.FirstOrDefaultAsync(x => x.Key == SeasonalTheme.NewYear, ct);
        if (t is null) db.SeasonalThemes.Add(t = new SeasonalTheme { Key = SeasonalTheme.NewYear });
        t.IsActive = req.IsActive;
        t.EndsAt = endsAt;
        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(CacheKeys.PublicTheme);
        return await GetAsync(ct);
    }

    /// <summary>Yayındaki görünümün adı; yoksa null. Yönetim ayrıntısı (bitiş tarihi) içermez.</summary>
    public Task<PublicTheme> PublicAsync(CancellationToken ct) =>
        cache.GetOrSetAsync(CacheKeys.PublicTheme, async () => new PublicTheme((await GetAsync(ct)).IsLive ? SeasonalTheme.NewYear : null), TimeSpan.FromMinutes(1));
}
