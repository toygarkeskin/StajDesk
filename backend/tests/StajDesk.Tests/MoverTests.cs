using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>Mover: departman değişince eski departmana bağlı roller ve sorumluluklar birikmez.</summary>
public class MoverTests
{
    private readonly TestWorld w = new();
    private readonly FakeSessions sessions = new();
    private UserService Svc => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), sessions, new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    private static SaveUserRequest Req(User u, int? dept, Guid? handoverTo = null) =>
        new(u.FirstName, u.LastName, u.Email, u.EmployeeNo, dept, u.JobTitleId, u.ManagerId, u.Phone, u.BirthDate, u.HireDate, u.EmploymentType, u.Location, null, handoverTo);

    /// <summary>Mira (Muhasebe müdürü): departmana bağlı + kurum geneli roller, bir bağlı çalışan (Ece) ve bekleyen bir onay.</summary>
    private async Task Seed()
    {
        var roles = new[] { RoleCodes.Employee, RoleCodes.DepartmentManager, RoleCodes.Ceo }.Select(c => new Role { Code = c, Name = c, Permissions = [] }).ToList();
        w.Db.Roles.AddRange(roles);
        foreach (var r in roles) w.Db.UserRoles.Add(new UserRole { Role = r, User = w.Manager });
        w.Db.FormSubmissions.Add(new FormSubmission { Number = "N1", FormDefinition = new FormDefinition { Key = "k", Name = "F", Module = "m" }, SubmitterId = w.OtherEmployee.Id, Status = SubmissionStatus.Pending, PendingApproverIds = [w.Manager.Id] });
        await w.Db.SaveChangesAsync();
    }

    private Task<List<string>> RolesOf(User u) => w.Db.UserRoles.Where(r => r.UserId == u.Id).Select(r => r.Role.Code).OrderBy(c => c).ToListAsync();

    [Fact]
    public async Task Departman_ayni_kalirsa_hicbir_sey_degismez()
    {
        await Seed();
        await Svc.UpdateAsync(w.Manager.Id, Req(w.Manager, w.Accounting.Id), TestWorld.Ctx(w.Agent), default);
        Assert.Contains(RoleCodes.DepartmentManager, await RolesOf(w.Manager));
        Assert.Empty(sessions.Revoked);
        Assert.Empty(await w.Db.AuditLogs.Where(a => a.Action == "DepartmentMoved").ToListAsync());
    }

    [Fact]
    public async Task Onizleme_kalkacak_rolleri_ve_devredilecekleri_gosterir()
    {
        await Seed();
        var p = await Svc.MoverPreviewAsync(w.Manager.Id, w.It.Id, default);
        Assert.True(p.DepartmentChanges && p.NeedsConfirmation);
        Assert.Equal([RoleCodes.DepartmentManager], p.RolesToRemove); // Çalışan ve CEO kurum geneli: kalır
        Assert.Equal((1, 1, 1), (p.ManagedDepartments, p.DepartmentReports, p.PendingApprovals));
        Assert.False((await Svc.MoverPreviewAsync(w.Manager.Id, w.Accounting.Id, default)).NeedsConfirmation);
    }

    [Fact]
    public async Task Mudur_departman_degistirirken_devralan_zorunludur_ve_hicbir_sey_degismez()
    {
        await Seed();
        var ex = await Assert.ThrowsAsync<AppException>(() => Svc.UpdateAsync(w.Manager.Id, Req(w.Manager, w.It.Id), TestWorld.Ctx(w.Agent), default));
        Assert.Equal("HANDOVER_REQUIRED", ex.Code);
        Assert.Equal(w.Accounting.Id, (await w.Db.Users.FindAsync(w.Manager.Id))!.DepartmentId);
        Assert.Contains(RoleCodes.DepartmentManager, await RolesOf(w.Manager));
        await Assert.ThrowsAsync<AppException>(() => Svc.UpdateAsync(w.Manager.Id, Req(w.Manager, w.It.Id, Guid.NewGuid()), TestWorld.Ctx(w.Agent), default)); // devralan yok
        await Assert.ThrowsAsync<AppException>(() => Svc.UpdateAsync(w.Manager.Id, Req(w.Manager, w.It.Id, w.Manager.Id), TestWorld.Ctx(w.Agent), default)); // kendisi
    }

    [Fact]
    public async Task Departman_degisince_bagli_roller_kalkar_sorumluluklar_devredilir_oturum_yenilenir()
    {
        await Seed();
        await Svc.UpdateAsync(w.Manager.Id, Req(w.Manager, w.It.Id, w.Agent.Id), TestWorld.Ctx(w.Agent), default);

        Assert.Equal(w.It.Id, (await w.Db.Users.FindAsync(w.Manager.Id))!.DepartmentId);
        Assert.Equal([RoleCodes.Ceo, RoleCodes.Employee], await RolesOf(w.Manager)); // DepartmentManager kalktı, kurum geneli kaldı
        Assert.Equal(w.Agent.Id, (await w.Db.Departments.FindAsync(w.Accounting.Id))!.ManagerId);
        Assert.Equal(w.Agent.Id, (await w.Db.Users.FindAsync(w.Employee.Id))!.ManagerId); // eski departmandaki bağlı çalışan
        Assert.Equal([w.Agent.Id], (await w.Db.FormSubmissions.SingleAsync()).PendingApproverIds);
        var audit = Assert.Single(await w.Db.AuditLogs.Where(a => a.Action == "DepartmentMoved").ToListAsync());
        using var json = System.Text.Json.JsonDocument.Parse(audit.Changes!); // jsonb
        Assert.Equal(RoleCodes.DepartmentManager, json.RootElement.GetProperty("removedRoles")[0].GetString());
        // Açık belirteç eski rolleri taşır: iptal işareti bir saniye öncesinde, yenilenen belirteç etkilenmez.
        Assert.True(sessions.Revoked.TryGetValue(w.Manager.Id, out var at) && at < TestWorld.Now);
        Assert.False(await sessions.IsRevokedAsync(w.Manager.Id, TestWorld.Now));
    }

    [Fact]
    public async Task Sorumlulugu_olmayan_calisan_devralansiz_tasinabilir_ama_departmana_bagli_rolu_kalkar()
    {
        await Seed();
        w.Db.UserRoles.Add(new UserRole { Role = await w.Db.Roles.SingleAsync(r => r.Code == RoleCodes.DepartmentManager), User = w.Employee });
        await w.Db.SaveChangesAsync();
        await Svc.UpdateAsync(w.Employee.Id, Req(w.Employee, w.It.Id), TestWorld.Ctx(w.Agent), default);
        Assert.DoesNotContain(RoleCodes.DepartmentManager, await RolesOf(w.Employee));
        Assert.Equal(w.It.Id, (await w.Db.Users.FindAsync(w.Employee.Id))!.DepartmentId);
        Assert.Equal(w.Manager.Id, (await w.Db.FormSubmissions.SingleAsync()).PendingApproverIds.Single()); // Mira'nın onayı dokunulmadı
    }
}
