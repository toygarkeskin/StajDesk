using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Security;

namespace StajDesk.Tests;

/// <summary>Saklama temizliği geri alınamaz: yalnızca süresi dolan teknik kayıtlar silinmeli. Toplu silme için SQLite kullanılır.</summary>
public sealed class RetentionTests : IDisposable
{
    private static readonly DateTime Now = TestWorld.Now;
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly AppDbContext db;
    private readonly User user = new() { FirstName = "Ece", LastName = "Çalışan", Email = "ece@test" };

    public RetentionTests()
    {
        FieldCryptoProvider.Configure(TestWorld.TestCrypto);
        connection.Open();
        db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Users.Add(user);
        db.SaveChanges();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private Task<RetentionResult> Run(RetentionOptions o) =>
        new RetentionService(db, Options.Create(o), new FixedClock(Now), NullLogger<RetentionService>.Instance).RunAsync(default);

    /// <summary>Her türden, sınırın bir gün eskisi ve bir gün yenisi.</summary>
    private async Task SeedAsync()
    {
        foreach (var (name, offset) in new[] { ("eski", -1), ("yeni", 1) })
        {
            DateTime At(int days) => Now.AddDays(-days + offset);
            db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = name, ExpiresAt = At(30), CreatedAt = At(37) });
            db.LoginChallenges.Add(new LoginChallenge { UserId = user.Id, CodeHash = name, CreatedAt = At(30), ExpiresAt = At(30), LastSentAt = At(30) });
            db.Outbox.Add(new OutboxMessage { RoutingKey = name, Payload = "{}", CreatedAt = At(30), PublishedAt = At(30) });
            db.Notifications.Add(new Notification { UserId = user.Id, Title = name, Message = "m", CreatedAt = At(180) });
            db.AuditLogs.Add(new AuditLog { Action = "Login", EntityType = "User", EntityId = name, CreatedAt = At(730) });
        }
        // Aktarılamamış olay ne kadar eski olursa olsun kaybolmamalı
        db.Outbox.Add(new OutboxMessage { RoutingKey = "bekleyen", Payload = "{}", CreatedAt = Now.AddYears(-3) });
        await db.SaveChangesAsync();
    }

    private Task<int> TotalAsync() => Task.FromResult(db.RefreshTokens.Count() + db.LoginChallenges.Count() + db.Outbox.Count() + db.Notifications.Count() + db.AuditLogs.Count());

    [Fact]
    public async Task Varsayilan_ayar_kapalidir_ve_hicbir_sey_silmez()
    {
        await SeedAsync();
        var before = await TotalAsync();
        var result = await Run(new RetentionOptions());
        Assert.Empty(result.Counts);
        Assert.Equal(before, await TotalAsync());
    }

    [Fact]
    public async Task Onizleme_silinecekleri_sayar_ama_silmez()
    {
        await SeedAsync();
        var before = await TotalAsync();
        var result = await Run(new RetentionOptions { Mode = RetentionMode.Preview });
        Assert.Equal(5, result.Counts.Count);
        Assert.All(result.Counts, c => Assert.Equal(1, c.Value));
        Assert.Equal(before, await TotalAsync());
    }

    [Fact]
    public async Task Yalnizca_suresi_dolanlar_silinir_ve_iz_birakir()
    {
        await SeedAsync();
        var result = await Run(new RetentionOptions { Mode = RetentionMode.Delete });

        Assert.True(result.Complete);
        Assert.Equal("yeni", (await db.RefreshTokens.AsNoTracking().SingleAsync()).TokenHash);
        Assert.Equal("yeni", (await db.LoginChallenges.AsNoTracking().SingleAsync()).CodeHash);
        Assert.Equal("yeni", (await db.Notifications.AsNoTracking().SingleAsync()).Title);
        Assert.Equal(["bekleyen", "yeni"], await db.Outbox.AsNoTracking().OrderBy(m => m.RoutingKey).Select(m => m.RoutingKey).ToListAsync());
        Assert.Equal("yeni", (await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == "Login")).EntityId);
        Assert.Equal(1, await db.Users.CountAsync());

        var audit = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == RetentionService.AuditAction);
        using var json = JsonDocument.Parse(audit.Changes!);
        Assert.Equal(1, json.RootElement.GetProperty("notifications").GetInt32());

        // İkinci çalıştırma bir şey bulmaz ve yeni iz yazmaz
        Assert.Empty((await Run(new RetentionOptions { Mode = RetentionMode.Delete })).Counts);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == RetentionService.AuditAction));
    }

    [Fact]
    public async Task Sifir_gun_suresiz_saklar()
    {
        await SeedAsync();
        var result = await Run(new RetentionOptions { Mode = RetentionMode.Delete, AuditDays = 0, NotificationDays = 0 });
        Assert.DoesNotContain("audit_logs", result.Counts.Keys);
        Assert.Equal(2, await db.Notifications.CountAsync());
        Assert.Equal(2, await db.AuditLogs.CountAsync(a => a.Action == "Login"));
    }

    [Fact]
    public async Task Bir_parcadan_fazla_kayit_da_tamamen_silinir()
    {
        for (var i = 0; i < 2001; i++) db.Notifications.Add(new Notification { UserId = user.Id, Title = "t", Message = "m", CreatedAt = Now.AddDays(-200) });
        await db.SaveChangesAsync();
        Assert.Equal(2001, (await Run(new RetentionOptions { Mode = RetentionMode.Delete })).Counts["notifications"]);
        Assert.Equal(0, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Bir_turdeki_hata_digerlerini_durdurmaz_ve_tamamlanmadi_sayilir()
    {
        await SeedAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE login_challenges");
        var result = await Run(new RetentionOptions { Mode = RetentionMode.Delete });
        Assert.False(result.Complete);
        Assert.Equal(1, await db.Notifications.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == RetentionService.AuditAction));
    }

    [Theory]
    [InlineData(30, 30, 180, 730, true)]
    [InlineData(0, 0, 0, 0, true)]
    [InlineData(7, 7, 7, 90, true)]
    [InlineData(6, 30, 180, 730, false)]
    [InlineData(30, -1, 180, 730, false)]
    [InlineData(30, 30, 1, 730, false)]
    [InlineData(30, 30, 180, 89, false)]
    [InlineData(30, 30, 180, int.MaxValue, false)] // tarih hesabı taşardı
    public void Kisa_veya_eksi_sure_reddedilir(int session, int outbox, int notification, int audit, bool valid) =>
        Assert.Equal(valid, new RetentionOptions { SessionDays = session, OutboxDays = outbox, NotificationDays = notification, AuditDays = audit }.IsValid());

    [Fact]
    public void Gunde_bir_kez_Turkiye_saatiyle_ucten_sonra_calisir()
    {
        var today = new DateOnly(2027, 1, 2);
        var at0259 = new DateTime(2027, 1, 1, 23, 59, 0, DateTimeKind.Utc);
        var at0300 = new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        Assert.False(RetentionJob.IsDue(at0259, null));
        Assert.True(RetentionJob.IsDue(at0300, null));
        Assert.True(RetentionJob.IsDue(at0300.AddHours(12), today.AddDays(-1))); // gece kapalıydı
        Assert.False(RetentionJob.IsDue(at0300.AddHours(12), today));
    }
}
