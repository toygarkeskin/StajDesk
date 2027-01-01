using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace StajDesk.Infrastructure.Data;

/// <summary>
/// Salt okunur istekte (demo oturumu) hiçbir yazma veritabanına gitmez: SaveChanges ile ExecuteUpdate/ExecuteDelete
/// çalıştırılmadan "0 satır" döner. Böylece okurken sayaç artıran bir uç hata vermez ama veriyi de değiştirmez;
/// sonradan eklenen uçlar da kendiliğinden kapsanır.
/// </summary>
public sealed class ReadOnlyInterceptor(ICurrentUser currentUser) : DbCommandInterceptor, ISaveChangesInterceptor
{
    private InterceptionResult<int> Guard(InterceptionResult<int> result) =>
        currentUser.IsReadOnly ? InterceptionResult<int>.SuppressWithResult(0) : result;

    public InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) => Guard(result);

    public ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Guard(result));

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result) => Guard(result);

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Guard(result));
}