using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace StajDesk.Infrastructure.Data;

public static class AtomicSave
{
    /// <summary>
    /// Birden çok <c>SaveChanges</c> çağrısını tek işlemde yapar: ya hepsi kalıcı olur ya hiçbiri. Kaydın numarası veritabanından
    /// geldiği için ikinci kayıt gereken yerlerde kullanılır (ör. FRM numarası, olaydaki talep kimliği).
    /// </summary>
    /// <remarks>Bağlantı koparsa otomatik yeniden denenmez: ilk kayıttan sonra değişiklik izleyicisi "kaydedildi" sayar, tekrar etmek eksik yazardı. İşlem geri alınır, kullanıcı yeniden gönderir.</remarks>
    public static async Task SaveAtomicallyAsync(this DbContext db, Func<Task> work, CancellationToken ct)
    {
        if (!db.Database.IsRelational()) { await work(); return; } // bellek içi test veritabanında işlem yoktur
        await new NoRetry(db).ExecuteAsync(db, async (_, _, token) =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(token);
            await work();
            await tx.CommitAsync(token);
            return true;
        }, null, ct);
    }

    /// <summary>EnableRetryOnFailure açıkken elle işlem başlatılamaz; bu strateji çalışırken iç içe çağrılar yeniden denemeye girmez.</summary>
    private sealed class NoRetry(DbContext db) : ExecutionStrategy(db, 0, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => false;
    }
}
