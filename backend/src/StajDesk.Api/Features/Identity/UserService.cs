using StajDesk.Api.Common.Http;
using Microsoft.AspNetCore.RateLimiting;
using System.Net;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Api.Features;

public class UserService(AppDbContext db, IPasswordHasher<User> hasher, IEventBus events, ICacheService cache, ISessionRevocation sessions, AccountHandover handover, TimeProvider clock, ILogger<UserService> logger)
{
    private static readonly string[] PrivilegedRoles = [RoleCodes.SuperAdmin, RoleCodes.Admin];

    /// <summary>
    /// Bu yetkilerden birini veren rolü (İK, CEO, Genel Müdür …) yalnızca aynı yetkiye sahip olan yönetebilir; "users.manage" tek başına yetmez.
    /// </summary>
    private static readonly string[] SensitivePermissions =
    [
        Permissions.RolesManage, Permissions.OrgManage, Permissions.LeaveManage, Permissions.AccountsRequest,
        Permissions.SubmissionsViewAll, Permissions.AuditView, Permissions.LimitsManage,
    ];

    /// <summary>Onay veren roller. Hesaplarını IT yönetir ama e-posta adreslerini yalnızca Super Admin ya da Admin değiştirir.</summary>
    private static readonly string[] ApproverRoles = [RoleCodes.Director, RoleCodes.Manager, RoleCodes.DepartmentManager];

    public Task<PagedResult<UserListItem>> ListAsync(UserQuery q, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (q.DepartmentId is { } d) query = query.Where(u => u.DepartmentId == d);
        if (q.IsActive is { } a) query = query.Where(u => u.IsActive == a);
        if (!string.IsNullOrWhiteSpace(q.Role)) query = query.Where(u => u.Roles.Any(r => r.Role.Code == q.Role));
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Like();
            query = query.Where(u => EF.Functions.ILike(u.FirstName + " " + u.LastName, t) || EF.Functions.ILike(u.Email, t) || (u.EmployeeNo != null && EF.Functions.ILike(u.EmployeeNo, t)));
        }
        return query.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ToPagedAsync(q, u => new UserListItem(u.Id, u.FirstName + " " + u.LastName, u.Email, u.EmployeeNo,
            u.Department == null ? null : new DeptRef(u.Department.Id, u.Department.Name), u.JobTitle == null ? null : u.JobTitle.Name,
            u.Roles.Select(r => r.Role.Code).ToList(), u.IsActive, u.MustChangePassword, u.LastLoginAt, u.CreatedAt), ct);
    }

    public async Task<UserDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Include(x => x.Department).Include(x => x.JobTitle).Include(x => x.Manager)
            .Include(x => x.Roles).ThenInclude(r => r.Role).Include(x => x.Groups).ThenInclude(g => g.Group)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        var assets = await db.Assets.CountAsync(a => a.AssignedToId == id, ct);
        var tickets = await db.Tickets.CountAsync(t => t.RequesterId == id && t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved, ct);
        return new UserDetail(u.Id, u.FirstName, u.LastName, u.FullName, u.Email, u.EmployeeNo, u.DepartmentId, u.Department?.Name, u.JobTitleId, u.JobTitle?.Name,
            u.Manager is null ? null : new Ref(u.Manager.Id, u.Manager.FullName), u.Phone, u.BirthDate, u.HireDate, u.EmploymentType, u.Location,
            u.IsActive, u.DeactivatedAt, u.DeactivationReason, u.MustChangePassword, u.LastLoginAt, u.CreatedAt,
            u.Roles.Select(r => new RoleRef(r.Role.Code, r.Role.Name)).ToList(), u.Groups.Select(g => g.Group.Name).ToList(), assets, tickets, u.PhotoFileId);
    }

    public async Task<CreatedUserResponse> CreateAsync(SaveUserRequest req, UserContext actor, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct)) throw AppException.Conflict("Bu e-posta adresiyle kayıtlı bir hesap bulunmaktadır.");
        if (req.EmployeeNo is { } no && await db.Users.AnyAsync(u => u.EmployeeNo == no, ct)) throw AppException.Conflict("Bu personel numarası kullanılmaktadır.");

        var user = new User { FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), Email = email, MustChangePassword = true };
        await ApplyAsync(user, req, ct);
        var temp = PasswordPolicy.Generate();
        user.PasswordHash = hasher.HashPassword(user, temp);
        await SetRolesInternalAsync(user, req.RoleCodes is { Count: > 0 } r ? r : [RoleCodes.Employee], actor, ct);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Hesap oluşturuldu {UserId} (işlemi yapan {ActorId})", user.Id, actor.Id);
        return new CreatedUserResponse(await GetAsync(user.Id, ct), temp);
    }

    /// <summary>Departman değiştirmeden önce: kalkacak roller ve devredilecek sorumluluklar.</summary>
    public Task<MoverPreview> MoverPreviewAsync(Guid id, int? departmentId, CancellationToken ct) => handover.MoverPreviewAsync(id, departmentId, ct);

    public async Task<UpdatedUser> UpdateAsync(Guid id, SaveUserRequest req, UserContext actor, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        await EnsureCanManageAsync(id, actor, ct);
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != id, ct)) throw AppException.Conflict("Bu e-posta adresi başka bir hesapta kullanılıyor.");
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)) await EnsureCanChangeEmailAsync(id, actor, ct);
        if (req.ManagerId == id) throw AppException.BadRequest("Kullanıcı kendi yöneticisi olamaz.");
        // Onaylayıcı yöneticiden ve departmandan, izin hakkı işe giriş tarihinden bulunur: kişi bunları kendisi için değiştirip kendi onaycısını seçemez.
        if (id == actor.Id && !CanManageRoles(actor) && (req.ManagerId != user.ManagerId || req.DepartmentId != user.DepartmentId || req.HireDate != user.HireDate))
            throw AppException.Forbidden("Kendi yöneticinizi, departmanınızı ve işe giriş tarihinizi değiştiremezsiniz.");

        // Mover: departman değişince eski departmana bağlı yetkiler birikmesin (en az ayrıcalık). Hiçbir şey değişmeden önce denetlenir.
        var mover = await handover.MoverPreviewAsync(id, req.DepartmentId, ct);
        if (mover.DepartmentChanges)
        {
            if (req.HandoverToUserId is { } target)
            {
                if (target == id) throw AppException.BadRequest("Devralan kişi kullanıcının kendisi olamaz.");
                if (!await db.Users.AnyAsync(u => u.Id == target && u.IsActive, ct)) throw AppException.BadRequest("Devralan kişi bulunamadı ya da aktif değil.");
            }
            else if (mover.Transferable > 0)
                throw new AppException(System.Net.HttpStatusCode.BadRequest, $"Departman değişikliğiyle devredilmesi gereken {mover.Transferable} sorumluluk var (müdürlük, bağlı çalışan, bekleyen onay). Devralacak kişiyi seçin.", "HANDOVER_REQUIRED");
            await handover.ApplyMoverAsync(id, req.HandoverToUserId, mover, ct); // eski departman burada okunur: ApplyAsync'ten önce
            var now = clock.GetUtcNow().UtcDateTime;
            db.AuditLogs.Add(new AuditLog
            {
                UserId = actor.Id, UserName = actor.Name, Action = "DepartmentMoved", EntityType = nameof(User), EntityId = id.ToString(), CreatedAt = now,
                Changes = System.Text.Json.JsonSerializer.Serialize(new { from = user.DepartmentId, to = req.DepartmentId, removedRoles = mover.RolesToRemove, handoverTo = req.HandoverToUserId }), // sütun jsonb
            });
        }

        user.FirstName = req.FirstName.Trim();
        user.LastName = req.LastName.Trim();
        var previousEmail = string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase) ? null : user.Email;
        user.Email = email;
        await ApplyAsync(user, req, ct);
        await db.SaveChangesAsync(ct);
        // Açık erişim belirteci eski rolleri taşır: bir saniye öncesine işaretle, yenilenen belirteç (yeni roller) etkilenmesin.
        if (mover.DepartmentChanges) await sessions.RevokeAsync(id, clock.GetUtcNow().UtcDateTime.AddSeconds(-1));
        await cache.RemoveByPrefixAsync(CacheKeys.StatsPrefix);
        if (previousEmail is not null) logger.LogWarning("Hesabın e-posta adresi değiştirildi {UserId} (işlemi yapan {ActorId})", id, actor.Id);
        // Kayıt kalıcı oldu: istek burada kesilse de çağıran, eski adrese haber verebilsin.
        return new UpdatedUser(await GetAsync(id, CancellationToken.None), previousEmail);
    }

    public async Task<UserDetail> SetRolesAsync(Guid id, SetRolesRequest req, UserContext actor, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        await EnsureCanManageAsync(id, actor, ct);
        if (id == actor.Id && !CanManageRoles(actor))
            throw AppException.Forbidden("Kendi rollerinizi değiştiremezsiniz.");
        if (id == actor.Id && user.Roles.Any(r => PrivilegedRoles.Contains(r.Role.Code)) && !req.RoleCodes.Any(PrivilegedRoles.Contains))
            throw AppException.BadRequest("Kendi yönetici rolünüzü kaldıramazsınız.");
        var before = user.Roles.Select(r => r.Role.Code).ToHashSet();
        await SetRolesInternalAsync(user, req.RoleCodes, actor, ct);
        await db.SaveChangesAsync(ct);
        // Erişim belirteci eski yetkileri taşır: düşürülür, arayüz sessizce yenisini alır. Bir saniye geriye yazılır ki yenilenen belirteç etkilenmesin.
        if (!before.SetEquals(user.Roles.Select(r => r.Role.Code))) await sessions.RevokeAsync(id, clock.GetUtcNow().UtcDateTime.AddSeconds(-1));
        logger.LogWarning("Rol değişikliği {UserId}: {Roles} (işlemi yapan {ActorId})", id, LogText.Clean(string.Join(",", req.RoleCodes)), actor.Id);
        return await GetAsync(id, ct);
    }

    public Task<HandoverPreview> HandoverPreviewAsync(Guid id, CancellationToken ct) => handover.PreviewAsync(id, ct);

    public async Task<UserDetail> DeactivateAsync(Guid id, DeactivateRequest req, UserContext actor, CancellationToken ct)
    {
        if (id == actor.Id) throw AppException.BadRequest("Kendi hesabınızı devre dışı bırakamazsınız.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        await EnsureCanManageAsync(id, actor, ct);
        if (!user.IsActive) throw AppException.BadRequest("Hesap zaten devre dışı.");
        // Devir: açık işler ve sorumluluklar sahipsiz kalmasın. Devredilecek kayıt varsa devralan zorunlu; hiçbir şey değişmeden önce denetlenir.
        var preview = await handover.PreviewAsync(id, ct);
        if (req.HandoverToUserId is { } target)
        {
            if (target == id) throw AppException.BadRequest("Devralan kişi ayrılan kişiyle aynı olamaz.");
            if (!await db.Users.AnyAsync(u => u.Id == target && u.IsActive, ct)) throw AppException.BadRequest("Devralan kişi bulunamadı ya da aktif değil.");
        }
        else if (preview.Transferable > 0)
            throw new AppException(System.Net.HttpStatusCode.BadRequest, $"Bu kullanıcının devredilmesi gereken {preview.Transferable} kaydı var (açık talep, görev, onay, ekip vb.). Devralacak kişiyi seçin.", "HANDOVER_REQUIRED");
        user.IsActive = false;
        user.DeactivatedAt = clock.GetUtcNow().UtcDateTime;
        user.DeactivationReason = string.IsNullOrWhiteSpace(req.Reason) ? "İşten ayrılış" : req.Reason.Trim();
        var now = user.DeactivatedAt.Value;
        foreach (var t in await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct)) t.RevokedAt = now;
        // Ayrılan kişinin passkey kayıtları silinir ve E2EE cihazları iptal edilir (tek kullanımlık anahtarlar dahil).
        var passkeys = await db.PasskeyCredentials.Where(p => p.UserId == id).ToListAsync(ct);
        db.PasskeyCredentials.RemoveRange(passkeys);
        var totp = await TotpService.RemoveAsync(db, id, ct);
        var devices = await db.E2eeDevices.Where(d => d.UserId == id && d.RevokedAt == null).ToListAsync(ct);
        foreach (var d in devices) d.RevokedAt = now;
        var deviceIds = devices.Select(d => d.Id).ToList();
        db.E2eeOneTimeKeys.RemoveRange(await db.E2eeOneTimeKeys.Where(k => deviceIds.Contains(k.DeviceId) && k.ClaimedAt == null).ToListAsync(ct));
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actor.Id, UserName = actor.Name, Action = "AccessRevoked", EntityType = nameof(User), EntityId = id.ToString(), CreatedAt = now,
            Changes = System.Text.Json.JsonSerializer.Serialize(new { passkeys = passkeys.Count, totp, e2eeDevices = devices.Count }), // sütun jsonb
        });
        if (req.HandoverToUserId is { } to)
        {
            var moved = await handover.ApplyAsync(id, to, actor.Id, now, ct);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = actor.Id, UserName = actor.Name, Action = "AccountHandover", EntityType = nameof(User), EntityId = id.ToString(), CreatedAt = now,
                Changes = System.Text.Json.JsonSerializer.Serialize(new { to, moved }), // sütun jsonb
            });
        }
        var itStaff = await db.Users.Where(u => u.IsActive && u.Roles.Any(r => r.Role.Code == RoleCodes.It)).Select(u => u.Id).ToListAsync(ct);
        events.Enqueue(new AccountEvent("account_deactivated", user.FullName, user.Id, itStaff) { ActorId = actor.Id, ActorName = actor.Name });
        await db.SaveChangesAsync(ct);
        await sessions.RevokeAsync(id, now); // veritabanı değişikliği kalıcı olduktan sonra: açık erişim belirteçleri de hemen düşer
        logger.LogWarning("Hesap devre dışı bırakıldı {UserId} (işlemi yapan {ActorId})", id, actor.Id);
        return await GetAsync(id, ct);
    }

    public async Task<UserDetail> ActivateAsync(Guid id, UserContext actor, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        await EnsureCanManageAsync(id, actor, ct);
        user.IsActive = true;
        user.DeactivatedAt = null;
        user.DeactivationReason = null;
        await db.SaveChangesAsync(ct);
        await sessions.ClearAsync(id);
        return await GetAsync(id, ct);
    }

    public async Task<string> ResetPasswordAsync(Guid id, UserContext actor, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound("Kullanıcı");
        await EnsureCanManageAsync(id, actor, ct);
        var temp = PasswordPolicy.Generate();
        user.PasswordHash = hasher.HashPassword(user, temp);
        user.MustChangePassword = true;
        var now = clock.GetUtcNow().UtcDateTime;
        // Parola değişikliğiyle aynı kayıt işleminde iptal edilir (DeactivateAsync ile aynı kalıp).
        foreach (var t in await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct)) t.RevokedAt = now;
        // Hesabı ele geçiren biri passkey eklemiş olabilir: kalsaydı sıfırlamadan sonra da parolasız girerdi. Kişi yeniden ekleyebilir.
        var passkeys = await db.PasskeyCredentials.Where(p => p.UserId == id).ToListAsync(ct);
        db.PasskeyCredentials.RemoveRange(passkeys);
        // Doğrulama uygulaması da aynı nedenle kalkar; telefonunu kaybeden kişinin hesabına dönüş yolu da budur.
        var totp = await TotpService.RemoveAsync(db, id, ct);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actor.Id, UserName = actor.Name, Action = "PasswordReset", EntityType = nameof(User), EntityId = id.ToString(), CreatedAt = now,
            Changes = System.Text.Json.JsonSerializer.Serialize(new { passkeys = passkeys.Count, totp }), // sütun jsonb
        });
        await db.SaveChangesAsync(ct);
        // Veritabanı değişikliği kalıcı olduktan sonra: açık erişim belirteçleri de hemen düşer (refresh token iptali tek başına 15 dk boşluk bırakırdı).
        await sessions.RevokeAsync(id, now);
        logger.LogWarning("Parola sıfırlandı {UserId} (işlemi yapan {ActorId})", id, actor.Id);
        return temp;
    }

    public async Task<User> CreateFromRequestAsync(AccountRequest r, string tempPassword, UserContext actor, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.Email == r.Email, ct)) throw AppException.Conflict("Bu e-posta adresiyle kayıtlı bir hesap zaten var.");
        var user = new User
        {
            FirstName = r.FirstName, LastName = r.LastName, Email = r.Email, EmployeeNo = r.EmployeeNo, DepartmentId = r.DepartmentId, JobTitleId = r.JobTitleId,
            ManagerId = r.ManagerId, HireDate = r.StartDate, EmploymentType = r.EmploymentType, Phone = r.Phone, MustChangePassword = true,
        };
        user.PasswordHash = hasher.HashPassword(user, tempPassword);
        await SetRolesInternalAsync(user, [RoleCodes.Employee], actor, ct);
        db.Users.Add(user);
        var entitlement = LeaveRules.AnnualEntitlement(r.StartDate, BusinessTime.Today());
        db.LeaveBalances.Add(new LeaveBalance { User = user, Year = BusinessTime.Today().Year, Entitled = entitlement });
        return user;
    }

    private async Task ApplyAsync(User user, SaveUserRequest req, CancellationToken ct)
    {
        if (req.DepartmentId is { } d && !await db.Departments.AnyAsync(x => x.Id == d, ct)) throw AppException.BadRequest("Departman bulunamadı.");
        if (req.JobTitleId is { } t && !await db.JobTitles.AnyAsync(x => x.Id == t, ct)) throw AppException.BadRequest("Unvan bulunamadı.");
        if (req.ManagerId is { } m && !await db.Users.AnyAsync(x => x.Id == m && x.IsActive, ct)) throw AppException.BadRequest("Yönetici bulunamadı.");
        user.EmployeeNo = string.IsNullOrWhiteSpace(req.EmployeeNo) ? user.EmployeeNo : req.EmployeeNo.Trim();
        user.DepartmentId = req.DepartmentId;
        user.JobTitleId = req.JobTitleId;
        user.ManagerId = req.ManagerId;
        user.Phone = req.Phone?.Trim();
        user.BirthDate = req.BirthDate;
        user.HireDate = req.HireDate;
        user.EmploymentType = req.EmploymentType;
        user.Location = req.Location?.Trim();
    }

    private static bool CanManageRoles(UserContext actor) => actor.HasRole(RoleCodes.SuperAdmin) || actor.Has(Permissions.RolesManage);

    private static bool IsBeyond(IEnumerable<string> permissions, UserContext actor) =>
        permissions.Any(p => SensitivePermissions.Contains(p) && !actor.Has(p));

    /// <summary>
    /// Yönetici hesapları (Super Admin, Admin ya da rol yönetme yetkisi taşıyan bir rol) yalnızca Super Admin / rol yöneticisi tarafından,
    /// hassas yetkili hesaplar (İK, CEO, Genel Müdür …) ise ayrıca aynı yetkilere sahip olanlarca değiştirilebilir. Yalnızca "users.manage"
    /// yetmez: aksi hâlde e-postayı değiştirip parola sıfırlayarak hesap ele geçirilebilirdi.
    /// Kişinin kendi kaydı bu denetimin dışındadır (rol değişikliği kendi kurallarına tabidir).
    /// </summary>
    private async Task EnsureCanManageAsync(Guid targetId, UserContext actor, CancellationToken ct)
    {
        if (targetId == actor.Id || CanManageRoles(actor)) return;
        var roles = await db.Users.Where(u => u.Id == targetId).SelectMany(u => u.Roles).Select(r => r.Role).ToListAsync(ct);
        if (roles.Any(r => PrivilegedRoles.Contains(r.Code) || IsBeyond(r.Permissions, actor)))
            throw AppException.Forbidden("Bu hesabı yalnızca Super Admin ya da Admin yönetebilir.");
    }

    /// <summary>
    /// Giriş kodu e-postaya gider: adresi değiştirip parolayı sıfırlayan kişi onay veren birinin yerine girebilirdi.
    /// Parola sıfırlama ve diğer alanlar IT'ye açık kalır; kod eski adrese gittiği için bunlar tek başına giriş sağlamaz.
    /// </summary>
    private async Task EnsureCanChangeEmailAsync(Guid targetId, UserContext actor, CancellationToken ct)
    {
        if (targetId == actor.Id || CanManageRoles(actor) || actor.IsAdmin) return;
        if (await db.Users.AnyAsync(u => u.Id == targetId && u.Roles.Any(r => ApproverRoles.Contains(r.Role.Code)), ct))
            throw AppException.Forbidden("Müdür ve direktör hesaplarının e-posta adresini yalnızca Super Admin ya da Admin değiştirebilir.");
    }

    private async Task SetRolesInternalAsync(User user, List<string> codes, UserContext actor, CancellationToken ct)
    {
        codes = codes.Append(RoleCodes.Employee).Distinct().ToList();
        if (codes.Any(PrivilegedRoles.Contains) && !CanManageRoles(actor))
            throw AppException.Forbidden("Admin ve Super Admin rollerini yalnızca Super Admin atayabilir.");
        var roles = await db.Roles.Where(r => codes.Contains(r.Code)).ToListAsync(ct);
        if (roles.Count != codes.Count) throw AppException.BadRequest("Tanımsız rol kodu.");
        if (!CanManageRoles(actor) && roles.Any(r => IsBeyond(r.Permissions, actor)))
            throw AppException.Forbidden("Bu rolü yalnızca Super Admin ya da Admin atayabilir.");
        user.Roles.Clear();
        foreach (var r in roles) user.Roles.Add(new UserRole { Role = r, User = user });
    }
}
