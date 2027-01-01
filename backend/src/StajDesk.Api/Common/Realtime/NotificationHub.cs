using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;

namespace StajDesk.Api.Common;

/// <summary>
/// Kullanıcıya anlık bildirim iten SignalR hub'ı. İstemci yalnızca dinler; sunucuya mesaj göndermez.
/// Her kullanıcı yalnızca kendi kimliğine (JWT "sub") gönderilen olayları alır.
/// </summary>
[Authorize]
public sealed class NotificationHub(RealtimeConnections connections) : Hub
{
    public override Task OnConnectedAsync()
    {
        connections.Add(Context.ConnectionId, Context.User, Context.Abort);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
