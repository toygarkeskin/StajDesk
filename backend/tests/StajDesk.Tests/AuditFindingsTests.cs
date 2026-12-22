using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Tests;

/// <summary>Kullanıcı yönetimi yetkisi (users.manage), yönetici hesaplarını ele geçirmeye yetmemeli.</summary>
public class PrivilegedAccountGuardTests
{
    private readonly TestWorld w = new();
    private readonly FakeSessions sessions = new();
    private UserService Svc => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), sessions, new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    /// <summary>users.manage yetkisi olan ama Super Admin olmayan IT personeli.</summary>
    private UserContext ItStaff => new(w.Agent.Id, w.Agent.FullName, w.Agent.DepartmentId,
        new HashSet<string> { RoleCodes.It }, new HashSet<string> { Permissions.UsersManage });

    private UserContext SuperAdmin => new(Guid.NewGuid(), "Süper", null,
        new HashSet<string> { RoleCodes.SuperAdmin }, new HashSet<string> { Permissions.UsersManage, Permissions.RolesManage });

    private async Task<User> Privileged(string roleCode, params string[] permissions)
    {
        var role = new Role { Code = roleCode, Name = roleCode, Permissions = permissions.ToList() };
        var boss = new User { FirstName = "Sistem", LastName = "Yöneticisi", Email = "boss@test", PasswordHash = "x", MustChangePassword = false };
        boss.Roles.Add(new UserRole { Role = role });
        w.Db.AddRange(role, boss);
        await w.Db.SaveChangesAsync();
        return boss;
    }

    private static SaveUserRequest Req(User u, string email) =>
        new(u.FirstName, u.LastName, email, u.EmployeeNo, u.DepartmentId, u.JobTitleId, u.ManagerId, u.Phone, u.BirthDate, u.HireDate, u.EmploymentType, u.Location, null, null);

    private static async Task AssertForbidden(Func<Task> act) =>
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<AppException>(act)).Status);

    [Theory]
    [InlineData(RoleCodes.SuperAdmin)]
    [InlineData(RoleCodes.Admin)]
    public async Task It_personeli_yonetici_hesabini_degistiremez(string roleCode)
    {
        var boss = await Privileged(roleCode);

        await AssertForbidden(() => Svc.UpdateAsync(boss.Id, Req(boss, "saldirgan@test"), ItStaff, default));
        await AssertForbidden(() => Svc.ResetPasswordAsync(boss.Id, ItStaff, default));
        await AssertForbidden(() => Svc.DeactivateAsync(boss.Id, new DeactivateRequest("x"), ItStaff, default));
        await AssertForbidden(() => Svc.ActivateAsync(boss.Id, ItStaff, default));
        await AssertForbidden(() => Svc.SetRolesAsync(boss.Id, new SetRolesRequest([RoleCodes.It]), ItStaff, default));

        var after = await w.Db.Users.AsNoTracking().Include(u => u.Roles).SingleAsync(u => u.Id == boss.Id);
        Assert.Equal("boss@test", after.Email);
        Assert.Equal("x", after.PasswordHash);
        Assert.True(after.IsActive);
        Assert.Single(after.Roles);
    }

    [Fact]
    public async Task Rol_yonetme_yetkisi_tasiyan_ozel_rol_de_korunur()
    {
        var boss = await Privileged("ozel_yonetici", Permissions.RolesManage);
        await AssertForbidden(() => Svc.ResetPasswordAsync(boss.Id, ItStaff, default));
    }

    [Fact]
    public async Task Super_admin_yonetici_hesabini_yonetebilir()
    {
        var boss = await Privileged(RoleCodes.Admin);
        Assert.NotEmpty(await Svc.ResetPasswordAsync(boss.Id, SuperAdmin, default));
    }

    [Fact]
    public async Task It_personeli_siradan_hesabi_yonetmeye_devam_eder() =>
        Assert.NotEmpty(await Svc.ResetPasswordAsync(w.Employee.Id, ItStaff, default));
}

/// <summary>Mesaj kuyruğu bir süre kapalı kalırsa olaylar kaybolmamalı.</summary>
public class OutboxRetryTests
{
    [Fact]
    public async Task Cok_kez_basarisiz_olmus_olay_yeniden_denenir_ve_sirada_bekleyenleri_tikamaz()
    {
        var w = new TestWorld();
        OutboxMessage Msg(int attempts) => new() { EventId = Guid.NewGuid(), RoutingKey = "notify.x", Payload = "{}", Attempts = attempts };
        var stuck = Msg(20);
        var fresh = Msg(0);
        w.Db.Outbox.Add(stuck);
        await w.Db.SaveChangesAsync();
        w.Db.Outbox.Add(fresh);
        await w.Db.SaveChangesAsync();

        var next = await OutboxDispatcher.Pending(w.Db.Outbox).ToListAsync();

        Assert.Equal([fresh.Id, stuck.Id], next.Select(m => m.Id));
    }
}

public class TicketAttachmentAndAssetTests
{
    private readonly TestWorld w = new();

    [Fact]
    public async Task Departmani_olmayan_calisan_departmansiz_baskasinin_varligini_secemez()
    {
        w.Employee.DepartmentId = null;
        w.Employee.Department = null;
        var asset = new Asset { Name = "Yedek dizüstü", AssetTag = "X-1", AssignedToId = w.OtherEmployee.Id };
        w.Db.Assets.Add(asset);
        await w.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<AppException>(() => w.Tickets().CreateAsync(
            new CreateTicketRequest("Arıza", "Ekran açılmıyor", w.Category.Id, TicketPriority.Medium, TicketType.Incident, asset.Id, null), w.EmployeeCtx));
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.Status);
    }

    [Fact]
    public async Task Ayni_dosyayi_ikinci_kez_eklemek_hata_vermez()
    {
        var file = new StoredFile { Id = Guid.NewGuid(), FileName = "a.txt", ContentType = "text/plain", Size = 1, StoragePath = "a", UploadedById = w.Employee.Id };
        w.Db.Files.Add(file);
        await w.Db.SaveChangesAsync();
        var ticket = await w.Tickets().CreateAsync(
            new CreateTicketRequest("Arıza", "Ekran açılmıyor", w.Category.Id, TicketPriority.Medium, TicketType.Incident, null, [file.Id]), w.EmployeeCtx);

        var files = await w.Tickets().AttachAsync(ticket.Id, [file.Id], w.EmployeeCtx);

        Assert.Single(files);
    }
}

/// <summary>Veritabanı kısıtı ihlali 500 değil, anlaşılır 4xx olmalı.</summary>
public class DbConstraintMappingTests
{
    [Theory]
    [InlineData("23505", 409)]
    [InlineData("23503", 400)]
    [InlineData("22001", 400)] // metin sütuna sığmıyor
    [InlineData("22003", 400)] // sayı sütuna sığmıyor
    [InlineData("42601", 500)]
    public async Task Kisit_ihlali_uygun_durum_koduna_cevrilir(string sqlState, int expected)
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        var mw = new ExceptionMiddleware(_ => throw new DbUpdateException("x", new PostgresException("m", "ERROR", "ERROR", sqlState)),
            NullLogger<ExceptionMiddleware>.Instance);

        await mw.InvokeAsync(ctx);

        Assert.Equal(expected, ctx.Response.StatusCode);
    }
}
