using System.Collections.Concurrent;
using System.Security.Claims;

namespace StajDesk.Api.Common;

/// <summary>
/// Bu API kopyasındaki açık bildirim bağlantıları. Belirteç yalnızca bağlanırken denetlendiği için, oturumu iptal edilen kişinin
/// açık bağlantısı kendiliğinden kapanmaz; iptal duyurusu gelince buradan kapatılır.
/// </summary>
public sealed class RealtimeConnections
{
    private readonly ConcurrentDictionary<string, (Guid UserId, long IssuedAt, Action Abort)> open = new();

    public void Add(string connectionId, ClaimsPrincipal? user, Action abort)
    {
        if (!Guid.TryParse(user?.FindFirst("sub")?.Value, out var userId)) return;
        // Üretim anı okunamazsa 0 yazılır: iptalde kapatılır (güvenli taraf)
        open[connectionId] = (userId, long.TryParse(user.FindFirst("iat")?.Value, out var iat) ? iat : 0, abort);
    }

    public void Remove(string connectionId) => open.TryRemove(connectionId, out _);

    /// <summary>Kişinin, belirteci <paramref name="until"/> anında (unix sn) ya da önce üretilmiş bağlantılarını kapatır; sayısını döner.</summary>
    public int Close(Guid userId, long until)
    {
        var closed = 0;
        foreach (var (id, c) in open)
            if (c.UserId == userId && c.IssuedAt <= until && open.TryRemove(id, out _)) { c.Abort(); closed++; }
        return closed;
    }
}
