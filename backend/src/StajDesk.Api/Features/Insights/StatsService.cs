using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

public record TicketStats(int Total, IReadOnlyList<Count> ByStatus);

/// <summary>Duruma göre talep sayıları. Herkes yalnızca görmeye yetkili olduğu talepleri sayar.</summary>
public class StatsService(AppDbContext db, ITicketService tickets, ICacheService cache)
{
    // Kişiye özel anahtar; stats: öneki sayesinde talep değişince TicketService bu kaydı da siler.
    public Task<TicketStats> GetAsync(UserContext me, CancellationToken ct) =>
        cache.GetOrSetAsync($"{CacheKeys.StatsPrefix}api:{me.Id}", () => CountAsync(me, ct), _ => TimeSpan.FromSeconds(60));

    private async Task<TicketStats> CountAsync(UserContext me, CancellationToken ct)
    {
        var visible = await tickets.VisibilityAsync(me, ct);
        var rows = await db.Tickets.AsNoTracking().Where(visible).GroupBy(t => t.Status)
            .Select(g => new { g.Key, C = g.Count() }).ToListAsync(ct);
        var byStatus = Enum.GetValues<TicketStatus>()
            .Select(s => new Count(s.ToString(), TicketRules.Label(s), rows.FirstOrDefault(r => r.Key == s)?.C ?? 0)).ToList();
        return new TicketStats(byStatus.Sum(c => c.Value), byStatus);
    }
}

[Route("api/stats")]
public class StatsController(StatsService stats) : ApiController
{
    [HttpGet] public async Task<IActionResult> Get(CancellationToken ct) => Ok(await stats.GetAsync(Me, ct));
}
