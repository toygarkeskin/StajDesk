using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

/// <summary>Başvuru ve izin bakiyesi için eşzamanlılık belirteci (derin incelemenin 3. bulgusu).</summary>
public class ConcurrencyTests
{
    private static Dictionary<string, JsonElement> Data(object o) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    private static async Task<int> PendingSubmissionAsync(TestWorld w)
    {
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "talep", Name = "Talep", Module = "Diğer", Kind = FormKinds.Standard, OwnerDepartment = w.It,
            Fields = [new FormField { Key = "not", Label = "Not", Type = FieldTypes.Text, Required = false }],
            Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
        });
        await w.Db.SaveChangesAsync();
        var d = await w.Workflow().SubmitAsync("talep", new SubmitRequest(Data(new { not = "x" })), w.EmployeeCtx);
        return d.Id;
    }

    [Fact]
    public async Task Her_degisiklikte_surum_yenilenir()
    {
        var w = new TestWorld();
        var id = await PendingSubmissionAsync(w);
        var before = (await w.Db.FormSubmissions.AsNoTracking().FirstAsync(s => s.Id == id)).Version;

        await w.Workflow().CancelAsync(id, null, w.EmployeeCtx, default);

        var after = (await w.Db.FormSubmissions.AsNoTracking().FirstAsync(s => s.Id == id)).Version;
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task Ayni_basvuruyu_ayni_anda_degistiren_ikinci_islem_cakisma_alir()
    {
        var w = new TestWorld();
        var id = await PendingSubmissionAsync(w);

        // ikinci işlem başvuruyu okuyor (onaylayıcı ekranı açık)
        await using var other = new AppDbContext(w.Options);
        var stale = await other.FormSubmissions.FirstAsync(s => s.Id == id);

        // bu arada başvuru sahibi iptal ediyor
        await w.Workflow().CancelAsync(id, null, w.EmployeeCtx, default);

        // ikinci işlem eski hâline göre karar vermeye çalışıyor
        stale.Status = SubmissionStatus.Approved;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => other.SaveChangesAsync());

        // iptal korunur
        var final = await w.Db.FormSubmissions.AsNoTracking().FirstAsync(s => s.Id == id);
        Assert.Equal(SubmissionStatus.Cancelled, final.Status);
    }

    [Fact]
    public async Task Ardisik_normal_islemler_cakismaz()
    {
        var w = new TestWorld();
        var id = await PendingSubmissionAsync(w);

        await w.Workflow().DecideAsync(id, true, new DecisionRequest("tamam"), TestWorld.Ctx(w.Manager), default);
        var done = await w.Workflow().DetailAsync(id, w.EmployeeCtx);

        Assert.Equal(SubmissionStatus.Approved, done.Status);
    }

    [Fact]
    public async Task Izin_bakiyesine_ayni_anda_yazan_ikinci_islem_cakisma_alir()
    {
        var w = new TestWorld();
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 14, Used = 0 });
        await w.Db.SaveChangesAsync();

        await using var a = new AppDbContext(w.Options);
        await using var b = new AppDbContext(w.Options);
        var balA = await a.LeaveBalances.FirstAsync(x => x.UserId == w.Employee.Id);
        var balB = await b.LeaveBalances.FirstAsync(x => x.UserId == w.Employee.Id);

        balA.Used += 5;
        await a.SaveChangesAsync();

        balB.Used += 5; // aynı eski bakiyeden: sessizce 5 gün "kaybolurdu"
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());

        Assert.Equal(5, (await w.Db.LeaveBalances.AsNoTracking().FirstAsync(x => x.UserId == w.Employee.Id)).Used);
    }
}
