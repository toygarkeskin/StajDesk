using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StajDesk.Api.Common;

namespace StajDesk.Api.Features;

/// <summary>Uçtan uca şifreli mesajlaşma: cihaz anahtarları ve şifreli zarflar. Sunucu mesaj içeriğini göremez.</summary>
[Route("api/e2ee")]
public class E2eeController(E2eeService svc) : ApiController
{
    [HttpPost("devices")]
    public async Task<IActionResult> Register(RegisterDeviceRequest req, CancellationToken ct) => Created(await svc.RegisterDeviceAsync(Me, req, ct));

    [HttpGet("devices")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Ok(await svc.MyDevicesAsync(Me, ct));

    [HttpGet("users/{userId:guid}/devices")]
    public async Task<IActionResult> DevicesOf(Guid userId, CancellationToken ct) => Ok(await svc.DevicesOfAsync(userId, ct));

    [HttpDelete("devices/{deviceId:guid}")]
    public async Task<IActionResult> Revoke(Guid deviceId, CancellationToken ct)
    {
        await svc.RevokeDeviceAsync(Me, deviceId, ct);
        return Ok<object?>(null, "Cihaz kaldırıldı.");
    }

    [HttpPost("devices/{deviceId:guid}/keys")]
    public async Task<IActionResult> Upload(Guid deviceId, UploadKeysRequest req, CancellationToken ct) => Ok(await svc.UploadKeysAsync(Me, deviceId, req, ct));

    [HttpGet("devices/{deviceId:guid}/key-count")]
    public async Task<IActionResult> KeyCount(Guid deviceId, CancellationToken ct) => Ok(await svc.KeyCountAsync(Me, deviceId, ct));

    [EnableRateLimiting("e2ee-claim"), HttpPost("users/{userId:guid}/claim")]
    public async Task<IActionResult> Claim(Guid userId, ClaimRequest req, CancellationToken ct) => Ok(await svc.ClaimAsync(Me, userId, req.DeviceIds, ct));

    [HttpGet("messages/{otherId:guid}/receipt")]
    public async Task<IActionResult> Receipt(Guid otherId, CancellationToken ct) => Ok(await svc.ReceiptAsync(Me, otherId, ct));

    [EnableRateLimiting("e2ee-send"), HttpPost("messages")]
    public async Task<IActionResult> Send(SendE2eeRequest req, CancellationToken ct) => Created(await svc.SendAsync(Me, req, ct));

    [HttpGet("messages/{otherId:guid}")]
    public async Task<IActionResult> Inbox(Guid otherId, [FromQuery] Guid deviceId, [FromQuery] long after = 0, CancellationToken ct = default) =>
        Ok(await svc.InboxAsync(Me, deviceId, otherId, after, ct));

    [HttpPost("messages/{otherId:guid}/read")]
    public async Task<IActionResult> Read(Guid otherId, CancellationToken ct)
    {
        await svc.MarkReadAsync(Me, otherId, ct);
        return Ok<object?>(null);
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> Conversations(CancellationToken ct) => Ok(await svc.ConversationsAsync(Me, ct));
}
