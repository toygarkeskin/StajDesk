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
        foreach (var s in await db.FormSubmissions.Where(s => s.Status == SubmissionStatus.Pending && s.PendingApproverIds.Contains(from)).ToListAsync(ct))
        {
            // Listeyi yeniden atamak EF'in değişikliği algılaması için gereklidir; devralan zaten onaycıysa tekrar eklenmez.
            s.PendingApproverIds = s.PendingApproverIds.Where(x => x != from).Append(to).Distinct().ToList();
        }
        foreach (var s in await db.FormSubmissions.Where(s => s.AssigneeId == from && (s.Status == SubmissionStatus.Pending || s.Status == SubmissionStatus.Approved)).ToListAsync(ct)) s.AssigneeId = to;
        // Devralan kişi ayrılanın doğrudan raporuysa kendi yöneticisi olamaz: ayrılanın yöneticisine bağlanır.
        var leaverManager = await db.Users.Where(u => u.Id == from).Select(u => u.ManagerId).FirstAsync(ct);
        foreach (var u in await db.Users.Where(u => u.ManagerId == from && u.IsActive).ToListAsync(ct)) u.ManagerId = u.Id == to ? leaverManager : to;
        foreach (var d in await db.Departments.Where(d => d.ManagerId == from).ToListAsync(ct)) d.ManagerId = to;
        foreach (var s in await db.Stores.Where(s => s.ManagerId == from).ToListAsync(ct)) s.ManagerId = to;
        return preview;
    }
}
