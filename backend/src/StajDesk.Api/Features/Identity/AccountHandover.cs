using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>Ayrılan kullanıcının devredilmesi gereken kayıt sayıları. Zimmetli cihazlar devredilmez, iade edilir.</summary>
public record HandoverPreview(int OpenTickets, int OpenTasks, int OwnedProjects, int PendingApprovals, int AssignedSubmissions,
    int DirectReports, int ManagedDepartments, int ManagedStores, int AssignedAssets)
{
    /// <summary>Devralan kişiye aktarılacak kayıt sayısı (zimmet hariç).</summary>
    public int Transferable => OpenTickets + OpenTasks + OwnedProjects + PendingApprovals + AssignedSubmissions + DirectReports + ManagedDepartments + ManagedStores;
}

/// <summary>Departman değişikliğinin (mover) sonuçları: kalkacak roller ve devredilecek sorumluluklar.</summary>
public record MoverPreview(bool DepartmentChanges, List<string> RolesToRemove, int ManagedDepartments, int DepartmentReports, int PendingApprovals)
{
    public int Transferable => ManagedDepartments + DepartmentReports + PendingApprovals;
    /// <summary>Kullanıcıya onaylatılması gereken bir sonuç var mı?</summary>
    public bool NeedsConfirmation => DepartmentChanges && (RolesToRemove.Count > 0 || Transferable > 0);
}

/// <summary>
/// İşten ayrılan kişinin açık işlerini ve sorumluluklarını başka bir aktif kullanıcıya devreder. Hiçbir kayıt silinmez; yalnızca sahip değişir.
/// Zimmetli cihazlar bilerek devredilmez: IT'nin fiziksel iadeyi onaylaması gerekir (bildirim zaten gider).
/// </summary>
public class AccountHandover(AppDbContext db)
{
    private static readonly TicketStatus[] ClosedTickets = [TicketStatus.Resolved, TicketStatus.Closed];

    public async Task<HandoverPreview> PreviewAsync(Guid userId, CancellationToken ct) => new(
        await db.Tickets.CountAsync(t => t.AssigneeId == userId && !ClosedTickets.Contains(t.Status), ct),
        await db.Tasks.CountAsync(t => t.AssigneeId == userId && t.Status != WorkTaskStatus.Done, ct),
        await db.Projects.CountAsync(p => p.OwnerId == userId, ct),
        await db.FormSubmissions.CountAsync(s => s.Status == SubmissionStatus.Pending && s.PendingApproverIds.Contains(userId), ct),
        await db.FormSubmissions.CountAsync(s => s.AssigneeId == userId && (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Approved), ct),
        await db.Users.CountAsync(u => u.ManagerId == userId && u.IsActive, ct),
        await db.Departments.CountAsync(d => d.ManagerId == userId, ct),
        await db.Stores.CountAsync(s => s.ManagerId == userId, ct),
        await db.Assets.CountAsync(a => a.AssignedToId == userId, ct));

    /// <summary>Departmana bağlı roller: departman değişince otomatik kalkar. Kurum geneli roller (Çalışan, GM, CEO, Admin, Super Admin) değişmez.</summary>
    public static readonly string[] DepartmentBoundRoles = [RoleCodes.Manager, RoleCodes.DepartmentManager, RoleCodes.Director, RoleCodes.Hr, RoleCodes.It];

    public async Task<MoverPreview> MoverPreviewAsync(Guid userId, int? newDepartmentId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => new { u.DepartmentId }).FirstOrDefaultAsync(ct);
        if (user is null || user.DepartmentId == newDepartmentId) return new(false, [], 0, 0, 0);
        var old = user.DepartmentId;
        var roles = await db.UserRoles.Where(r => r.UserId == userId && DepartmentBoundRoles.Contains(r.Role.Code)).Select(r => r.Role.Code).ToListAsync(ct);
        return new(true, roles,
            old is null ? 0 : await db.Departments.CountAsync(d => d.Id == old && d.ManagerId == userId, ct),
            old is null ? 0 : await db.Users.CountAsync(u => u.ManagerId == userId && u.IsActive && u.DepartmentId == old, ct),
            await db.FormSubmissions.CountAsync(s => s.Status == SubmissionStatus.Pending && s.PendingApproverIds.Contains(userId), ct));
    }

    /// <summary>Departman değişikliğinde eski sorumlulukları devralana geçirir ve departmana bağlı rolleri kaldırır. Kayıt çağıranındır.</summary>
    public async Task ApplyMoverAsync(Guid userId, Guid? to, MoverPreview p, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).FirstAsync(u => u.Id == userId, ct);
        var old = user.DepartmentId; // çağıran, bu çağrıdan SONRA yeni departmanı yazar
        foreach (var ur in user.Roles.Where(r => DepartmentBoundRoles.Contains(r.Role.Code)).ToList()) user.Roles.Remove(ur);
        if (to is not { } target) return;
        foreach (var d in await db.Departments.Where(d => d.Id == old && d.ManagerId == userId).ToListAsync(ct)) d.ManagerId = target;
        foreach (var u in await db.Users.Where(u => u.ManagerId == userId && u.IsActive && u.DepartmentId == old).ToListAsync(ct)) u.ManagerId = u.Id == target ? user.ManagerId : target;
        await ReassignApprovalsAsync(userId, target, user.ManagerId, ct);
    }

    /// <summary>
    /// Bekleyen onayları devralana geçirir. Kimse kendi başvurusunu onaylayamaz: devralan başvurunun sahibiyse ve başka onaycı
    /// kalmıyorsa onay, işi devreden kişinin yöneticisine, o da uygun değilse sistem yöneticilerine düşer.
    /// </summary>
    private async Task ReassignApprovalsAsync(Guid from, Guid to, Guid? fromManager, CancellationToken ct)
    {
        foreach (var s in await db.FormSubmissions.Where(s => s.Status == SubmissionStatus.Pending && s.PendingApproverIds.Contains(from)).ToListAsync(ct))
        {
            var next = s.PendingApproverIds.Append(to).Where(x => x != from && x != s.SubmitterId).Distinct().ToList();
            if (next.Count == 0 && fromManager is { } m && m != s.SubmitterId && await db.Users.AnyAsync(u => u.Id == m && u.IsActive, ct)) next = [m];
            if (next.Count == 0)
                next = await db.Users.Where(u => u.IsActive && u.Id != from && u.Id != s.SubmitterId && u.Roles.Any(r => r.Role.Code == RoleCodes.Admin)).Select(u => u.Id).ToListAsync(ct);
            if (next.Count == 0) throw AppException.BadRequest($"{s.Number} numaralı başvurunun sahibi kendi başvurusunu onaylayamaz. Lütfen devralan olarak başka bir kişi seçiniz.");
            // Listeyi yeniden atamak EF'in değişikliği algılaması için gereklidir.
            s.PendingApproverIds = next;
        }
    }

    /// <summary>Değişiklikleri izlenen bağlama yazar; <c>SaveChanges</c> çağıran tarafın işidir (tek işlem).</summary>
    public async Task<HandoverPreview> ApplyAsync(Guid from, Guid to, Guid actorId, DateTime now, CancellationToken ct)
    {
        var preview = await PreviewAsync(from, ct);
        var toName = await db.Users.Where(u => u.Id == to).Select(u => u.FirstName + " " + u.LastName).FirstAsync(ct);

        foreach (var t in await db.Tickets.Where(t => t.AssigneeId == from && !ClosedTickets.Contains(t.Status)).ToListAsync(ct))
        {
            t.AssigneeId = to;
            t.History.Add(new TicketHistory { Field = "assignee", NewValue = toName, ActorId = actorId, CreatedAt = now });
        }
        foreach (var t in await db.Tasks.Where(t => t.AssigneeId == from && t.Status != WorkTaskStatus.Done).ToListAsync(ct)) t.AssigneeId = to;
        foreach (var p in await db.Projects.Where(p => p.OwnerId == from).ToListAsync(ct)) p.OwnerId = to;
        foreach (var s in await db.FormSubmissions.Where(s => s.AssigneeId == from && (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Approved)).ToListAsync(ct)) s.AssigneeId = to;
        // Devralan kişi ayrılanın doğrudan raporuysa kendi yöneticisi olamaz: ayrılanın yöneticisine bağlanır.
        var leaverManager = await db.Users.Where(u => u.Id == from).Select(u => u.ManagerId).FirstAsync(ct);
        await ReassignApprovalsAsync(from, to, leaverManager, ct);
        foreach (var u in await db.Users.Where(u => u.ManagerId == from && u.IsActive).ToListAsync(ct)) u.ManagerId = u.Id == to ? leaverManager : to;
        foreach (var d in await db.Departments.Where(d => d.ManagerId == from).ToListAsync(ct)) d.ManagerId = to;
        foreach (var s in await db.Stores.Where(s => s.ManagerId == from).ToListAsync(ct)) s.ManagerId = to;
        return preview;
    }
}
