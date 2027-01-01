using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Tests;

/// <summary>Aralık 2026 incelemesinin orta önemdeki bulguları: hesap güvenliği ve uzun metin.</summary>
public class MediumFindingsTests
{
    private readonly TestWorld w = new();
    private readonly FakeSessions sessions = new();
    private readonly PasswordHasher<User> hasher = new();

    private UserService Users => new(w.Db, hasher, w.Events, new NullCache(), sessions, new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);
    private OrganizationService Org => new(w.Db, new NullCache(), sessions, w.Clock);
    private UserContext ItStaff => TestWorld.Ctx(w.Agent, Permissions.UsersManage);
    private static UserContext Admin => new(Guid.NewGuid(), "Süper", null, new HashSet<string> { RoleCodes.SuperAdmin }, new HashSet<string> { Permissions.UsersManage, Permissions.RolesManage });

    private static SaveUserRequest Req(User u) =>
        new(u.FirstName, u.LastName, u.Email, u.EmployeeNo, u.DepartmentId, u.JobTitleId, u.ManagerId, u.Phone, u.BirthDate, u.HireDate, u.EmploymentType, u.Location, null, null);

    private AuthService Auth()
    {
        var jwt = Options.Create(new JwtOptions { Key = new string('k', 48) });
        return new AuthService(w.Db, hasher, new JwtTokenService(jwt, w.Clock), limiter ??= new(new MemoryLoginCounterStore(w.Clock), new MemoryLoginCounterStore(w.Clock), NullLogger<LoginRateLimiter>.Instance),
            jwt, w.Clock, new LoginCodeService(w.Db, new FakeEmailSender(false), Options.Create(new LoginCodeOptions()), w.Clock, NullLogger<LoginCodeService>.Instance),
            null!, new TotpService(w.Db, hasher, null!, w.Clock, NullLogger<TotpService>.Instance), sessions, NullLogger<AuthService>.Instance);
    }
    private LoginRateLimiter? limiter;

    [Fact]
    public async Task Parola_sifirlaninca_yalniz_o_kisinin_passkeyleri_silinir()
    {
        w.Db.PasskeyCredentials.AddRange(
            new PasskeyCredential { UserId = w.Employee.Id, CredentialId = [1], PublicKey = [1], Name = "Saldırgan", CreatedAt = TestWorld.Now },
            new PasskeyCredential { UserId = w.OtherEmployee.Id, CredentialId = [2], PublicKey = [2], Name = "Telefon", CreatedAt = TestWorld.Now });
        await w.Db.SaveChangesAsync();

        await Users.ResetPasswordAsync(w.Employee.Id, ItStaff, default);

        Assert.Equal(w.OtherEmployee.Id, (await w.Db.PasskeyCredentials.SingleAsync()).UserId);
    }

    [Fact]
    public async Task Mevcut_parola_denemesi_bes_hatadan_sonra_kilitlenir_ama_giris_kilitlenmez()
    {
        w.Employee.PasswordHash = hasher.HashPassword(w.Employee, "Eski-Parola-1");
        await w.Db.SaveChangesAsync();
        Task Change(string current) => Auth().ChangePasswordAsync(w.EmployeeCtx, new ChangePasswordRequest(current, "Yeni-Parola-2"), "1.1.1.1", default);

        for (var i = 0; i < LoginRateLimiter.MaxAttempts; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await Assert.ThrowsAsync<AppException>(() => Change("Yanlis-Parola-9"))).Status);

        var locked = await Assert.ThrowsAsync<AppException>(() => Change("Eski-Parola-1")); // doğru parola bile kilitliyken geçmez
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.Status);
        Assert.Null(await limiter!.GetLockSecondsAsync(w.Employee.Email, "1.1.1.1"));
    }

    [Fact]
    public async Task Rol_degisince_eski_yetkili_belirtec_duser_yenisi_calisir()
    {
        w.Db.Roles.Add(new Role { Code = RoleCodes.Employee, Name = "Çalışan" });
        await w.Db.SaveChangesAsync();

        await Users.SetRolesAsync(w.Employee.Id, new SetRolesRequest([RoleCodes.It]), Admin, default);

        Assert.True(await sessions.IsRevokedAsync(w.Employee.Id, TestWorld.Now.AddMinutes(-5)));
        Assert.False(await sessions.IsRevokedAsync(w.Employee.Id, TestWorld.Now));

        sessions.Revoked.Clear();
        await Users.SetRolesAsync(w.Employee.Id, new SetRolesRequest([RoleCodes.It]), Admin, default); // aynı roller
        Assert.Empty(sessions.Revoked);
    }

    [Fact]
    public async Task Rolun_yetkisi_degisince_yalniz_o_rolu_tasiyanlarin_belirteci_duser()
    {
        var role = await w.Db.Roles.SingleAsync(r => r.Code == RoleCodes.It);
        w.Agent.Roles.Add(new UserRole { Role = role });
        await w.Db.SaveChangesAsync();

        await Org.SaveRoleAsync(role.Id, new SaveRoleRequest(role.Code, "Yeni ad", null, [Permissions.TicketsManage]), default);
        Assert.Empty(sessions.Revoked); // yetki aynı

        await Org.SaveRoleAsync(role.Id, new SaveRoleRequest(role.Code, "Yeni ad", null, []), default);
        Assert.Equal([w.Agent.Id], sessions.Revoked.Keys);
    }

    [Fact]
    public async Task It_personeli_kendi_yonetici_departman_ve_ise_giris_bilgisini_degistiremez()
    {
        var own = Req(w.Agent);
        foreach (var req in new[] { own with { ManagerId = w.OtherEmployee.Id }, own with { DepartmentId = w.Accounting.Id }, own with { HireDate = new DateOnly(2001, 1, 1) } })
            Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<AppException>(() => Users.UpdateAsync(w.Agent.Id, req, ItStaff, default))).Status);

        Assert.Equal("555", (await Users.UpdateAsync(w.Agent.Id, own with { Phone = "555" }, ItStaff, default)).User.Phone);
        Assert.Equal(w.Manager.Id, (await Users.UpdateAsync(w.OtherEmployee.Id, Req(w.OtherEmployee) with { ManagerId = w.Manager.Id }, ItStaff, default)).User.Manager!.Id);
    }

    [Fact]
    public void Uzun_metin_sinira_sigdirilir_emoji_bolunmez()
    {
        Assert.Equal("kısa", Notification.Fit("kısa", 10));
        Assert.Equal(new string('a', 10), Notification.Fit(new string('a', 10), 10));
        Assert.Equal(new string('a', 9) + "…", Notification.Fit(new string('a', 11), 10));
        Assert.Equal(new string('a', 8) + "…", Notification.Fit(new string('a', 8) + "😀aaa", 10));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void Karar_aciklamasi_en_fazla_2000_karakter(int length, bool valid) =>
        Assert.Equal(valid, new DecisionValidator().Validate(new DecisionRequest(new string('a', length))).IsValid);
}

/// <summary>Onaylanmış iznin iptali: kim, ne zaman iptal edebilir ve günler hangi bakiyeye döner.</summary>
public class ApprovedLeaveCancelTests
{
    private readonly TestWorld w = new();
    private UserContext Hr => TestWorld.Ctx(w.OtherEmployee, Permissions.LeaveManage, Permissions.SubmissionsViewAll);
    private static readonly DecisionRequest Reason = new("Planım değişti.");

    private async Task<int> Approved(string start = "2026-12-07", string end = "2026-12-08", string type = "Yıllık İzin", string kind = FormKinds.Leave)
    {
        w.Db.FormDefinitions.Add(new FormDefinition
        {
            Key = "leave", Name = "İzin", Module = "İK", Kind = kind, OwnerDepartment = w.It,
            Fields =
            [
                new FormField { Key = "leaveType", Label = "İzin türü", Type = FieldTypes.Select, Required = true, Options = ["Yıllık İzin", "Mazeret İzni"] },
                new FormField { Key = "startDate", Label = "Başlangıç", Type = FieldTypes.Date, Required = true },
                new FormField { Key = "endDate", Label = "Bitiş", Type = FieldTypes.Date, Required = true },
            ],
            Steps = [new WorkflowStep { Name = "Yönetici Onayı", ApproverType = ApproverType.Manager }],
        });
        w.Db.LeaveBalances.Add(new LeaveBalance { UserId = w.Employee.Id, Year = 2026, Entitled = 14 });
        await w.Db.SaveChangesAsync();
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(new { leaveType = type, startDate = start, endDate = end }))!;
        var s = await w.Workflow().SubmitAsync("leave", new SubmitRequest(data), w.EmployeeCtx);
        await w.Workflow().DecideAsync(s.Id, true, new DecisionRequest(null), w.ManagerCtx);
        w.Events.Events.Clear();
        return s.Id;
    }

    private Task<LeaveBalance> Balance(int year = 2026) => w.Db.LeaveBalances.AsNoTracking().SingleAsync(b => b.UserId == w.Employee.Id && b.Year == year);

    [Fact]
    public async Task Calisan_baslamamis_izni_iptal_eder_gunler_doner_ve_onaylayan_haber_alir()
    {
        var id = await Approved();
        Assert.Equal(2, (await Balance()).Used);
        Assert.True((await w.Workflow().DetailAsync(id, w.EmployeeCtx)).CanCancel);

        var s = await w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default);

        Assert.Equal((SubmissionStatus.Cancelled, false), (s.Status, s.CanCancel));
        Assert.Equal(0, (await Balance()).Used);
        Assert.Contains(w.Manager.Id, w.Events.Events.OfType<WorkflowEvent>().Single(e => e.Kind == "cancelled").RecipientIds);
        // İkinci iptal günleri bir daha eklemez
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default));
        Assert.Equal(0, (await Balance()).Used);
    }

    [Fact]
    public async Task Neden_yazilmadan_onayli_izin_iptal_edilmez()
    {
        var id = await Approved();
        Assert.Equal(HttpStatusCode.BadRequest, (await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, null, w.EmployeeCtx, default))).Status);
        Assert.Equal(2, (await Balance()).Used);
    }

    [Fact]
    public async Task Izin_baslayinca_calisan_iptal_edemez_IK_edebilir()
    {
        var id = await Approved();
        w.Clock = new FixedClock(new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc));

        Assert.False((await w.Workflow().DetailAsync(id, w.EmployeeCtx)).CanCancel);
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default));
        Assert.Equal(2, (await Balance()).Used);

        await w.Workflow().CancelAsync(id, Reason, Hr, default);
        Assert.Equal(0, (await Balance()).Used);
        Assert.Contains(w.Employee.Id, w.Events.Events.OfType<WorkflowEvent>().Single(e => e.Kind == "cancelled").RecipientIds);
    }

    [Fact]
    public async Task Yetkisiz_kisi_onayli_izni_iptal_edemez()
    {
        var id = await Approved();
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, Reason, w.ManagerCtx, default));
        await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, Reason, w.AgentCtx, default));
        Assert.Equal(2, (await Balance()).Used);
    }

    [Fact]
    public async Task Mazeret_izni_iptali_bakiyeye_dokunmaz()
    {
        var id = await Approved(type: "Mazeret İzni");
        await w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default);
        Assert.Equal(0, (await Balance()).Used);
    }

    [Fact]
    public async Task Izin_disindaki_onayli_basvuru_iptal_edilemez()
    {
        var id = await Approved(kind: FormKinds.Standard);
        Assert.Equal(HttpStatusCode.BadRequest, (await Assert.ThrowsAsync<AppException>(() => w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default))).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // düşülen yıl saklanmadan önce onaylanmış eski izin
    public async Task Yil_devrinden_sonra_iptal_edilen_izin_yeni_yilin_devrine_eklenir(bool yearStored)
    {
        var id = await Approved("2027-01-11", "2027-01-12"); // 2027 bakiyesi yok: 2026'dan düşer
        if (!yearStored)
        {
            var s = await w.Db.FormSubmissions.SingleAsync();
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(s.Data)!;
            Assert.True(data.Remove("chargedYear"));
            s.Data = JsonSerializer.Serialize(data);
            await w.Db.SaveChangesAsync();
        }
        w.Clock = new FixedClock(new DateTime(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc));
        if (!yearStored) (await w.Db.SubmissionActions.SingleAsync(a => a.Action == SubmissionActionType.Approved)).CreatedAt = TestWorld.Now;
        await w.Leave().OpenYearAsync(default);
        Assert.Equal(12, (await Balance(2027)).CarriedOver);

        await w.Workflow().CancelAsync(id, Reason, w.EmployeeCtx, default);

        Assert.Equal(0, (await Balance(2026)).Used);
        Assert.Equal((14m, 0m), ((await Balance(2027)).CarriedOver, (await Balance(2027)).Used));
    }
}
