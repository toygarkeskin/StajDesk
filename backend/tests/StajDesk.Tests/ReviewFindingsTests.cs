using System.Text.Json;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Derin incelemenin 5., 6. ve 7. bulgularının düzeltmeleri.</summary>
public class ReviewFindingsTests
{
    private static Dictionary<string, JsonElement> Data(object o) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    // ---------------------------------------------------------------- 5: banner bağlantısı
    [Theory]
    [InlineData("https://ornek.com/x", true, true)]
    [InlineData("/dashboard", true, true)]
    [InlineData("#duyurular", true, false)]
    [InlineData("//evil.com", false, false)]
    [InlineData("//evil.com/yol", false, false)]
    [InlineData("/\\evil.com", false, false)]
    [InlineData("http://ornek.com", false, false)]
    [InlineData("javascript:alert(1)", false, false)]
    [InlineData("data:text/html,x", false, false)]
    public void Banner_adresi_yalnizca_https_veya_site_ici_yol_olabilir(string url, bool linkOk, bool imageOk)
    {
        Assert.Equal(linkOk, SaveBannerValidator.IsSafeUrl(url, allowFragment: true));
        Assert.Equal(imageOk, SaveBannerValidator.IsSafeUrl(url, allowFragment: false));
    }

    // ---------------------------------------------------------------- 6: departmansız kullanıcı takvimi
    private static FormDefinition LeaveForm(TestWorld w, bool withDates = true) => new()
    {
        Key = "leave", Name = "İzin", Module = "İK", Kind = FormKinds.Leave, OwnerDepartment = w.It,
        Fields = withDates
            ?
            [
                new FormField { Key = "leaveType", Label = "İzin türü", Type = FieldTypes.Select, Required = true, Options = ["Yıllık İzin", "Mazeret İzni"] },
                new FormField { Key = "startDate", Label = "Başlangıç", Type = FieldTypes.Date, Required = true },
                new FormField { Key = "endDate", Label = "Bitiş", Type = FieldTypes.Date, Required = true },
            ]
            : [new FormField { Key = "leaveType", Label = "İzin türü", Type = FieldTypes.Select, Required = false, Options = ["Mazeret İzni"] }],
        Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
    };

    [Fact]
    public async Task Departmani_olmayan_kullanici_departmani_olmayan_baskalarinin_iznini_gormez()
    {
        var w = new TestWorld();
        w.Employee.DepartmentId = null;
        w.Employee.Department = null;
        w.Db.FormDefinitions.Add(LeaveForm(w));
        await w.Db.SaveChangesAsync();
        // departmanı olmayan çalışan izin alır
        await w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Mazeret İzni", startDate = "2026-11-23", endDate = "2026-11-24" })), TestWorld.Ctx(w.Employee));

        var nobody = new UserContext(Guid.NewGuid(), "Departmansız başka kişi", null, new HashSet<string>(), new HashSet<string>());
        var seen = await w.Leave().LeaveCalendarAsync(nobody, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), default);

        Assert.Empty(seen);
    }

    [Fact]
    public async Task Departmani_olmayan_kullanici_kendi_iznini_gorur()
    {
        var w = new TestWorld();
        w.Employee.DepartmentId = null;
        w.Employee.Department = null;
        w.Db.FormDefinitions.Add(LeaveForm(w));
        await w.Db.SaveChangesAsync();
        var me = TestWorld.Ctx(w.Employee);
        await w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Mazeret İzni", startDate = "2026-11-23", endDate = "2026-11-24" })), me);

        Assert.Single(await w.Leave().LeaveCalendarAsync(me, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), default));
    }

    // ---------------------------------------------------------------- 7: form tasarımı
    [Fact]
    public async Task Tarih_alani_olmayan_izin_formu_500_degil_acik_hata_verir()
    {
        var w = new TestWorld();
        w.Db.FormDefinitions.Add(LeaveForm(w, withDates: false));
        await w.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            w.Workflow().SubmitAsync("leave", new SubmitRequest(Data(new { leaveType = "Mazeret İzni" })), w.EmployeeCtx));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
        Assert.Contains("startDate", ex.Message);
    }

    private static SaveFormRequest Save(FormDefinition f, int? ownerDept) => new(f.Key, f.Name, f.Description, f.Module, f.Icon ?? "FileText", f.Color ?? "#d9143f", f.Kind, ownerDept,
        f.Fields, f.Steps, f.AllowedRoles, f.IsActive);

    [Fact]
    public async Task Form_yoneticisi_formu_baska_departmana_devredemez_ama_kendi_formunu_duzenler()
    {
        var w = new TestWorld();
        var form = LeaveForm(w);
        form.Kind = FormKinds.Standard;
        form.OwnerDepartmentId = w.It.Id;
        w.Db.FormDefinitions.Add(form);
        await w.Db.SaveChangesAsync();
        var manager = new UserContext(w.Agent.Id, "Form yöneticisi", w.It.Id, new HashSet<string>(), new HashSet<string> { Permissions.FormsManage });

        await Assert.ThrowsAsync<AppException>(() => w.Workflow().SaveFormAsync(form.Id, Save(form, w.Accounting.Id), manager, default));

        var ok = await w.Workflow().SaveFormAsync(form.Id, Save(form, w.It.Id) with { Name = "Yeni ad" }, manager, default);
        Assert.Equal("Yeni ad", ok.Name);
    }

    [Fact]
    public async Task Admin_formun_sahibi_departmanini_degistirebilir()
    {
        var w = new TestWorld();
        var form = LeaveForm(w);
        form.Kind = FormKinds.Standard;
        w.Db.FormDefinitions.Add(form);
        await w.Db.SaveChangesAsync();
        var admin = new UserContext(w.Agent.Id, "Admin", w.It.Id, new HashSet<string> { RoleCodes.Admin }, new HashSet<string>());

        var saved = await w.Workflow().SaveFormAsync(form.Id, Save(form, w.Accounting.Id), admin, default);

        Assert.Equal(w.Accounting.Id, saved.OwnerDepartment?.Id);
    }
}
