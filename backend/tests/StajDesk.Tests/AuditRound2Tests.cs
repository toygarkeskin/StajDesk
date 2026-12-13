using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

public class RevenueDayBoundaryTests
{
    private static Dictionary<string, JsonElement> Data(object o) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    [Fact]
    public async Task Gece_yarisindan_sonra_girilen_ciro_ayni_gun_icin_ikinci_kez_girilemez()
    {
        var w = new TestWorld();
        w.Db.Stores.Add(new Store { Code = "M001", Name = "Kadıköy Mağazası", Status = StoreStatus.Open });
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "store-revenue", Name = "Ciro", Module = "Mağaza Muhasebesi", Kind = FormKinds.Revenue, OwnerDepartment = w.Accounting,
            Fields =
            [
                new FormField { Key = "storeName", Label = "Mağaza", Type = FieldTypes.Text, Required = true },
                new FormField { Key = "date", Label = "Tarih", Type = FieldTypes.Date, Required = true },
                new FormField { Key = "amount", Label = "Toplam", Type = FieldTypes.Currency, Required = true, Min = 0 },
            ],
            Steps = [new WorkflowStep { Name = "Kontrol", ApproverType = ApproverType.ResponsibleDepartment }],
        });
        await w.Db.SaveChangesAsync();
        var req = new SubmitRequest(Data(new { storeName = "Kadıköy Mağazası", date = "2026-11-15", amount = 100 }));
        await w.Workflow().SubmitAsync("store-revenue", req, w.EmployeeCtx);

        // Bildirim 15 Kasım 01:00'de (TR) girilmiş olsun: UTC'de henüz 14 Kasım 22:00.
        var first = await w.Db.FormSubmissions.SingleAsync();
        first.CreatedAt = new DateTime(2026, 11, 14, 22, 0, 0, DateTimeKind.Utc);
        await w.Db.SaveChangesAsync();

        var dup = await Assert.ThrowsAsync<AppException>(() => w.Workflow().SubmitAsync("store-revenue", req, TestWorld.Ctx(w.OtherEmployee)));
        Assert.Contains("zaten var", dup.Message);
    }
}

public class MigrationConsistencyTests
{
    [Fact]
    public void Model_ile_migrationlar_ayni()
    {
        // Bağlantı kurulmaz; model, son migration anlık görüntüsüyle karşılaştırılır.
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost").Options);

        Assert.False(db.Database.HasPendingModelChanges(), "Model değişmiş ama migration eklenmemiş: dotnet ef migrations add <ad>");
    }
}
