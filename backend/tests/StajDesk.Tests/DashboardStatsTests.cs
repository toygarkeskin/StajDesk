using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

public class DashboardStatsTests
{
    private static Ticket Make(TestWorld w, int hoursToResolve, int slaHours) => new()
    {
        Title = "T", Description = "D", CategoryId = w.Category.Id, RequesterId = w.Employee.Id,
        DueAt = TestWorld.Now.AddHours(slaHours), ResolvedAt = hoursToResolve < 0 ? null : TestWorld.Now.AddHours(hoursToResolve)
    };

    [Fact]
    public async Task Cozulen_taleplerin_ozeti_sla_ve_ortalama_sureyi_verir()
    {
        var w = new TestWorld();
        w.Db.Tickets.AddRange(Make(w, 2, 8), Make(w, 10, 8), Make(w, 6, 6), Make(w, -1, 8));
        await w.Db.SaveChangesAsync();
        // CreatedAt kayıtta denetim tarafından atanabilir; süreler için açıkça sabitlenir.
        foreach (var t in w.Db.Tickets) t.CreatedAt = TestWorld.Now;
        await w.Db.SaveChangesAsync();

        var s = (await DashboardService.ResolvedSummaryQuery(w.Db.Tickets).ToListAsync()).Single();

        Assert.Equal(3, s.Total);
        Assert.Equal(2, s.WithinSla); // tam süresinde çözülen de sayılır
        Assert.Equal(6, s.AverageHours, 3);
    }

    [Fact]
    public async Task Cozulen_talep_yoksa_ozet_bos_doner()
    {
        var w = new TestWorld();
        Assert.Empty(await DashboardService.ResolvedSummaryQuery(w.Db.Tickets).ToListAsync());
    }

    [Fact]
    public void Ozet_PostgreSQL_de_veritabaninda_hesaplanir()
    {
        // Bağlantı kurulmaz; sorgu SQL'e çevrilemezse ToQueryString hata verir.
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost").Options);

        var sql = DashboardService.ResolvedSummaryQuery(db.Tickets).ToQueryString();

        Assert.Contains("count(", sql);
        Assert.Contains("avg(", sql);
        Assert.Contains("GROUP BY", sql);
    }
}
