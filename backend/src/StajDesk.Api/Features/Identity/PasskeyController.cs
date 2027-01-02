using StajDesk.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace StajDesk.Api.Features;

/// <summary>Kullanıcının kendi passkey'lerini yönetmesi (oturum gerekir). Parola ve e-posta kodu girişi her zaman alternatif olarak kalır.</summary>
[Route("api/passkeys")]
public class PasskeyController(PasskeyService passkeys) : ApiController
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await passkeys.ListAsync(Me.Id, ct));

    [HttpPost("register/options")]
    public async Task<IActionResult> RegisterOptions(PasskeyRegisterBegin req, CancellationToken ct) =>
        Ok(await passkeys.BeginRegisterAsync(Me.Id, req.CurrentPassword, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [HttpPost("register")]
    public async Task<IActionResult> Register(PasskeyRegisterFinish req, CancellationToken ct) =>
        Created(await passkeys.FinishRegisterAsync(Me.Id, req, ct), "Passkey eklendi.");

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await passkeys.RemoveAsync(Me.Id, id, ct);
        return Ok<object?>(null, "Passkey silindi.");
    }
}
