using Microsoft.EntityFrameworkCore;

namespace StajDesk.Infrastructure.Data;

public static class DeleteExtensions
{
    /// <summary>
    /// Kayıtları izlenen silmeyle kaldırır; böylece kimin neyi sildiği denetim günlüğüne düşer.
    /// <c>ExecuteDelete</c> doğrudan SQL çalıştırdığı için <see cref="AuditInterceptor"/>'ı atlar. Silinen kayıt sayısını döner.
    /// </summary>
    public static async Task<int> DeleteTrackedAsync<T>(this AppDbContext db, IQueryable<T> query, CancellationToken ct) where T : class
    {
        var rows = await query.ToListAsync(ct);
        db.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
        return rows.Count;
    }
}
