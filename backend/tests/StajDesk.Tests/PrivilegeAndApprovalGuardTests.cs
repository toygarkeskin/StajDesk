using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

/// <summary>"users.manage" yetkisi kendi yetkisini büyütmeye ya da İK/CEO hesabını ele geçirmeye yetmemeli.</summary>
public class SensitiveRoleGuardTests
{
    private readonly TestWorld w = new();
    private UserService Svc => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), new FakeSessions(), new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    private UserContext ItStaff => new(w.Agent.Id, w.Agent.FullName, w.Agent.DepartmentId,
        new HashSet<string> { RoleCodes.It }, new HashSet<string> { Permissions.UsersManage });

    private UserContext Admin => new(Guid.NewGuid(), "Yönetici", null, new HashSet<string> { RoleCodes.Admin },
        new HashSet<string> { Permissions.UsersManage, Permissions.LeaveManage, Permissions.AccountsRequest, Permissions.SubmissionsViewAll, Permissions.AuditView });

    private async Task SeedRoles()
    {
        w.Db.Roles.AddRange(
            new Role { Code = RoleCodes.Employee, Name = "Çalışan" },
            new Role { Code = RoleCodes.Hr, Name = "İK", Permissions = [Permissions.LeaveManage, Permissions.UsersPhotoManage] },
            new Role { Code = RoleCodes.Ceo, Name = "CEO", Permissions = [Permissions.SubmissionsViewAll, Permissions.AuditView] },
            new Role { Code = RoleCodes.Manager, Name = "Müdür", Permissions = [Permissions.TicketsViewDepartment] });
        await w.Db.SaveChangesAsync();
    }

    private async Task Give(User user, string roleCode)
    {
        user.Roles.Add(new UserRole { Role = await w.Db.Roles.SingleAsync(r => r.Code == roleCode) });
        await w.Db.SaveChangesAsync();
    }

    private static async Task AssertForbidden(Func<Task> act) =>
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<AppException>(act)).Status);

    [Fact]
    public async Task It_kendi_rollerini_degistiremez()
    {
        await SeedRoles();
        await AssertForbidden(() => Svc.SetRolesAsync(w.Agent.Id, new SetRolesRequest([RoleCodes.Manager]), ItStaff, default));
    }

    [Theory]
    [InlineData(RoleCodes.Hr)]
    [InlineData(RoleCodes.Ceo)]
    public async Task It_hassas_hesabi_yonetemez_ve_rolu_atayamaz(string roleCode)
    {
        await SeedRoles();
        await Give(w.Employee, roleCode);

        await AssertForbidden(() => Svc.ResetPasswordAsync(w.Employee.Id, ItStaff, default));
        await AssertForbidden(() => Svc.DeactivateAsync(w.Employee.Id, new DeactivateRequest("x"), ItStaff, default));
        await AssertForbidden(() => Svc.SetRolesAsync(w.Employee.Id, new SetRolesRequest([]), ItStaff, default));
        await AssertForbidden(() => Svc.SetRolesAsync(w.OtherEmployee.Id, new SetRolesRequest([roleCode]), ItStaff, default));
    }

    [Fact]
    public async Task It_mudur_hesabini_yonetmeye_ve_mudur_rolu_vermeye_devam_eder()
    {
        await SeedRoles();
        await Svc.SetRolesAsync(w.Employee.Id, new SetRolesRequest([RoleCodes.Manager]), ItStaff, default);
        Assert.NotEmpty(await Svc.ResetPasswordAsync(w.Employee.Id, ItStaff, default));
    }

    [Fact]
    public async Task Admin_ik_hesabini_yonetebilir()
    {
        await SeedRoles();
        await Svc.SetRolesAsync(w.Employee.Id, new SetRolesRequest([RoleCodes.Hr]), Admin, default);
        Assert.NotEmpty(await Svc.ResetPasswordAsync(w.Employee.Id, Admin, default));
    }
}

/// <summary>Onay adımlarını kaldırarak başvuruların anında onaylanmasını yalnızca sistem yöneticisi sağlayabilmeli.</summary>
public class ApprovalStepGuardTests
{
    private readonly TestWorld w = new();

    private SaveFormRequest Form(List<WorkflowStep> steps) => new("deneme", "Deneme", null, "M", "FileText", "#000000", "standard",
        w.Accounting.Id, [new FormField { Key = "kisi", Label = "Kişi", Type = FieldTypes.User }], steps, [], true);

    private UserContext DeptManager => new(w.Manager.Id, w.Manager.FullName, w.Manager.DepartmentId,
        new HashSet<string>(), new HashSet<string> { Permissions.FormsManage });

    [Fact]
    public async Task Mudur_adimsiz_ya_da_yalniz_secmeli_adimli_form_kaydedemez()
    {
        List<WorkflowStep>[] cases = [[], [new WorkflowStep { Name = "Seçilen", ApproverType = ApproverType.FieldUser, FieldKey = "kisi" }]];
        foreach (var steps in cases)
        {
            var ex = await Assert.ThrowsAsync<AppException>(() => w.Workflow().SaveFormAsync(null, Form(steps), DeptManager, default));
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
        }
        Assert.Empty(w.Db.FormDefinitions);
    }

    [Fact]
    public async Task Mudur_onay_adimli_form_kaydedebilir_yonetici_adimsiz_da_kaydedebilir()
    {
        await w.Workflow().SaveFormAsync(null, Form([new WorkflowStep { Name = "Müdür", ApproverType = ApproverType.Manager }]), DeptManager, default);
        var admin = new UserContext(w.Agent.Id, "Yönetici", null, new HashSet<string> { RoleCodes.Admin }, new HashSet<string> { Permissions.FormsManage });
        var form = w.Db.FormDefinitions.Single();
        await w.Workflow().SaveFormAsync(form.Id, Form([]), admin, default);
        Assert.Empty(w.Db.FormDefinitions.Single().Steps);
    }
}
