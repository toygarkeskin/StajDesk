using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;
using StajDesk.Infrastructure.Security;

namespace StajDesk.Tests;

/// <summary>Başvuru ve talep iki adımda kaydedilir; ikincisi başarısız olursa ilki de geri alınmalı. Gerçek işlem için SQLite kullanılır.</summary>
public sealed class AtomicSaveTests : IDisposable
{
    /// <summary>Canlıdaki EnableRetryOnFailure gibi: yeniden deneyen bir strateji, elle açılan işlemi reddeder.</summary>
    private sealed class Retrying(ExecutionStrategyDependencies d) : ExecutionStrategy(d, 3, TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is TimeoutException;
    }

    private sealed class FailOnSave(int nth) : SaveChangesInterceptor
    {
        private int count;
        public bool Armed { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default) =>
            Armed && ++count == nth ? throw new TimeoutException("bağlantı koptu") : ValueTask.FromResult(r);
    }

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly FailOnSave fail = new(2);
    private readonly AppDbContext db;
    private readonly User employee, manager;
    private readonly TicketCategory category = new() { Name = "Donanım" };
    private static readonly TimeProvider Clock = new FixedClock(TestWorld.Now);

    private AppDbContext Open(params IInterceptor[] interceptors) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite(connection, o => o.ExecutionStrategy(d => new Retrying(d))).AddInterceptors(interceptors).Options);

    public AtomicSaveTests()
    {
        FieldCryptoProvider.Configure(TestWorld.TestCrypto);
        connection.Open();
        db = Open(fail);
        db.Database.EnsureCreated();
        manager = new User { FirstName = "Mira", LastName = "Müdür", Email = "mudur@test" };
        employee = new User { FirstName = "Ece", LastName = "Çalışan", Email = "ece@test", Manager = manager };
        db.AddRange(manager, employee, category, new FormDefinition
        {
            Key = "genel", Name = "Genel", Module = "İdari", Fields = [new FormField { Key = "konu", Label = "Konu", Type = FieldTypes.Text }],
            Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
        });
        db.SaveChanges();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private Task Submit() => new WorkflowService(db, new OutboxEventBus(db), new FormKindRegistry([]), Clock, NullLogger<WorkflowService>.Instance)
        .SubmitAsync("genel", new SubmitRequest(new Dictionary<string, JsonElement> { ["konu"] = JsonSerializer.SerializeToElement("Masa") }), TestWorld.Ctx(employee));

    private Task CreateTicket() => new TicketService(db, new OutboxEventBus(db), new NullCache(), new AccessScope(db), Clock, NullLogger<TicketService>.Instance)
        .CreateAsync(new CreateTicketRequest("Yazıcı bozuk", "Kağıt sıkışıyor", category.Id, TicketPriority.Medium, TicketType.Incident, null, null), TestWorld.Ctx(employee));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ikinci_adim_basarisizsa_hicbir_sey_kaydedilmez(bool submission)
    {
        fail.Armed = true;
        await Assert.ThrowsAsync<TimeoutException>(submission ? Submit : CreateTicket);

        await using var fresh = Open();
        Assert.Equal((0, 0, 0), (await fresh.FormSubmissions.CountAsync(), await fresh.Tickets.CountAsync(), await fresh.Outbox.CountAsync()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Basarili_kayitta_bildirim_de_ayni_islemde_yazilir(bool submission)
    {
        await (submission ? Submit() : CreateTicket());

        await using var fresh = Open();
        Assert.Equal(1, await fresh.Outbox.CountAsync());
        if (submission) Assert.Equal([manager.Id], (await fresh.FormSubmissions.SingleAsync(s => s.Number.StartsWith("FRM-"))).PendingApproverIds);
        else Assert.Equal(1, await fresh.Tickets.CountAsync());
    }
}
