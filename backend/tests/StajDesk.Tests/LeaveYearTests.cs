using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Yıllık izin bakiyesi yıl sınırında: kontrol edilen bakiye ile düşülen bakiye aynı yıl olmalı.</summary>
public class LeaveYearTests
{
    private static Dictionary<string, JsonElement> Data(object o) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    private static FormDefinition LeaveForm(TestWorld w) => new()
    {
        Key = "leave", Name = "İzin", Module = "İK", Kind = FormKinds.Leave, OwnerDepartment = w.It,
        Fields =
        [
            new FormField { Key = "leaveType", Label = "İzin türü", Type = FieldTypes.Select, Required = true, Options = ["Yıllık İzin", "Mazeret İzni"] },
            new FormField { Key = "startDate", Label = "Başlangıç", Type = FieldTypes.Date, Required = true },
            new FormField { Key = "endDate", Label = "Bitiş", Type = FieldTypes.Date, Required = true },
        ],
        Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
    };

    // "Şimdi" 16 Kasım 2026'dır. 4-8 Ocak 2027: 5 iş günü.
    private static object NextYearLeave => new { leaveType = "Yıllık İzin", startDate = "2027-01-04", endDate = "2027-01-08" };

    private static async Task<(TestWorld W, WorkflowService Svc)> Setup(int entitled2026, int? entitled2027)
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w));
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = entitled2026 });
        if (entitled2027 is { } e) w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2027, Entitled = e });
        await w.Db.SaveChangesAsync();
        return (w, w.Workflow());
    }

    private static Task<LeaveBalance> Balance(TestWorld w, int year) => w.Db.LeaveBalances.AsNoTracking().SingleAsync(b => b.UserId == w.Employee.Id && b.Year == year);

    [Theory]
    [InlineData(2026, 2026, false, 2026)]
    [InlineData(2027, 2026, false, 2026)] // 2027 bakiyesi tanımlı değil: bu yılın hakkından
    [InlineData(2027, 2026, true, 2027)]
    [InlineData(2025, 2026, true, 2026)] // geçmiş yıldan kalan günler bu yıla devretti
    [InlineData(2025, 2026, false, 2026)]
    public void ChargeYear_ileri_yilin_bakiyesi_varsa_onu_yoksa_bu_yili_secer(int start, int current, bool has, int expected) =>
        Assert.Equal(expected, LeaveRules.ChargeYear(start, current, has));

    private static readonly TimeProvider In2027 = new FixedClock(new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task Yeni_yilda_bakiyeler_acilir_kalan_gunler_devreder_ve_izin_istenebilir()
    {
        var (w, _) = await Setup(entitled2026: 14, entitled2027: null);
        (await w.Db.LeaveBalances.SingleAsync()).Used = 4;
        await w.Db.SaveChangesAsync();
        w.Clock = In2027;

        Assert.True(await w.Leave().OpenYearAsync(default) > 0);

        var b = await Balance(w, 2027);
        Assert.Equal((20m, 10m, 0m), (b.Entitled, b.CarriedOver, b.Used)); // 01.01.2020 girişli: 7 yıl kıdem
        Assert.Contains(await w.Leave().LeaveBalancesAsync(null, null, default), x => x.UserId == w.Employee.Id && x.Remaining == 30);
        await w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Yıllık İzin", startDate = "2027-01-11", endDate = "2027-01-12" })), w.EmployeeCtx);
    }

    [Fact]
    public async Task Var_olan_bakiyeye_dokunulmaz_ve_ikinci_cagri_bir_sey_acmaz()
    {
        var (w, _) = await Setup(entitled2026: 14, entitled2027: 5);
        w.OtherEmployee.IsActive = false;
        await w.Db.SaveChangesAsync();
        w.Clock = In2027;

        await w.Leave().OpenYearAsync(default);

        Assert.Equal((5m, 0m), ((await Balance(w, 2027)).Entitled, (await Balance(w, 2027)).CarriedOver));
        Assert.False(await w.Db.LeaveBalances.AnyAsync(b => b.UserId == w.OtherEmployee.Id)); // ayrılan çalışan
        Assert.Equal(0, await w.Leave().OpenYearAsync(default));
    }

    [Fact]
    public async Task Eski_yildan_bekleyen_izin_yeni_yilda_onaylaninca_devreden_gunlerden_duser()
    {
        var (w, svc) = await Setup(entitled2026: 14, entitled2027: null);
        var s = await svc.SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Yıllık İzin", startDate = "2026-12-21", endDate = "2026-12-22" })), w.EmployeeCtx);
        w.Clock = In2027;
        await w.Leave().OpenYearAsync(default);
        Assert.Equal(2, (await w.Leave().MyLeaveAsync(w.Employee.Id, default)).Pending);

        await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest("ok"), TestWorld.Ctx(w.Manager));

        Assert.Equal(0, (await Balance(w, 2026)).Used);
        Assert.Equal((14m, 2m), ((await Balance(w, 2027)).CarriedOver, (await Balance(w, 2027)).Used)); // aynı gün iki kez kullanılamaz
    }

    [Fact]
    public async Task Yilbasi_gecesi_yil_Turkiye_saatine_gore_degisir()
    {
        var (w, _) = await Setup(entitled2026: 14, entitled2027: null);
        w.Clock = new FixedClock(new DateTime(2026, 12, 31, 21, 5, 0, DateTimeKind.Utc)); // Türkiye'de 1 Ocak 00:05

        await w.Leave().OpenYearAsync(default);

        Assert.Equal(2027, (await w.Leave().MyLeaveAsync(w.Employee.Id, default)).Year);
    }

    [Fact]
    public async Task Tanimsiz_yilin_izni_bu_yilin_bakiyesinden_duser_ve_negatif_bakiye_acmaz()
    {
        var (w, svc) = await Setup(entitled2026: 14, entitled2027: null);

        var s = await svc.SubmitAsync("leave", new SubmitRequest(Data(NextYearLeave)), w.EmployeeCtx);
        await svc.DecideAsync(s.Id, true, new DecisionRequest("ok"), TestWorld.Ctx(w.Manager));

        Assert.Equal(5, (await Balance(w, 2026)).Used);
        Assert.False(await w.Db.LeaveBalances.AnyAsync(b => b.Year == 2027));
    }

    [Fact]
    public async Task Tanimli_yilin_izni_o_yilin_bakiyesine_karsi_kontrol_edilir_ve_ondan_duser()
    {
        var (w, svc) = await Setup(entitled2026: 14, entitled2027: 14);

        var s = await svc.SubmitAsync("leave", new SubmitRequest(Data(NextYearLeave)), w.EmployeeCtx);
        await svc.DecideAsync(s.Id, true, new DecisionRequest("ok"), TestWorld.Ctx(w.Manager));

        Assert.Equal(0, (await Balance(w, 2026)).Used);
        Assert.Equal(5, (await Balance(w, 2027)).Used);
    }

    [Fact]
    public async Task Gelecek_yilin_bakiyesi_yetersizse_bu_yilin_bakiyesi_bol_olsa_da_reddedilir()
    {
        var (w, svc) = await Setup(entitled2026: 14, entitled2027: 2);

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.SubmitAsync("leave", new SubmitRequest(Data(NextYearLeave)), w.EmployeeCtx));

        Assert.Contains("yetersiz", ex.Message);
    }

    [Fact]
    public async Task Gelecek_yila_bekleyen_izin_bu_yilin_kullanilabilir_bakiyesini_azaltmaz()
    {
        var (w, svc) = await Setup(entitled2026: 14, entitled2027: 14);
        await svc.SubmitAsync("leave", new SubmitRequest(Data(NextYearLeave)), w.EmployeeCtx); // 2027'ye yazılacak, bekliyor

        var thisYear = await w.Leave().MyLeaveAsync(w.Employee.Id, default);

        Assert.Equal(0, thisYear.Pending);
        Assert.Equal(14, thisYear.Remaining - thisYear.Pending);
    }

    [Fact]
    public async Task Cok_buyuk_sayi_500_degil_alan_hatasi_verir()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "num", Name = "Sayı", Module = "Genel", Kind = FormKinds.Standard, OwnerDepartment = w.It,
            Fields = [new FormField { Key = "n", Label = "Sayı", Type = FieldTypes.Number, Required = true }],
            Steps = [new WorkflowStep { Name = "Onay", ApproverType = ApproverType.Manager }],
        });
        await w.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ValidationAppException>(() =>
            w.Workflow().SubmitAsync("num", new SubmitRequest(Data(new { n = "99999999999999999999999999999999" })), w.EmployeeCtx));

        Assert.True(ex.Errors.ContainsKey("n"));
    }
}
