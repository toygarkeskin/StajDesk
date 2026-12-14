using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Storage;

namespace StajDesk.Infrastructure.Messaging;

/// <summary>İşlenemeyen mesaja ne yapılacağı.</summary>
public readonly record struct DeliveryDecision(bool Requeue, TimeSpan Delay);

/// <summary>
/// Geçici altyapı hatasında (veritabanı ya da ağ kesintisi) mesaj beklenip yeniden denenir; ölü kuyruğa atılırsa
/// bildirim kalıcı olarak kaybolur. Diğer hatalar (bozuk mesaj, kod hatası) bir kez denenip ölü kuyruğa gönderilir.
/// </summary>
public static class DeliveryPolicy
{
    public static readonly TimeSpan TransientDelay = TimeSpan.FromSeconds(10);

    public static DeliveryDecision OnFailure(Exception error, bool redelivered) =>
        IsTransient(error) ? new(true, TransientDelay) : new(!redelivered, TimeSpan.Zero);

    private static bool IsTransient(Exception? error)
    {
        for (; error is not null; error = error.InnerException)
        {
            if (error is TimeoutException or SocketException or RetryLimitExceededException) return true;
            if (error is DbException { IsTransient: true }) return true;
        }
        return false;
    }
}
