using Microsoft.AspNetCore.Mvc;
using StajDesk.Api.Common;

namespace StajDesk.Api.Features;

/// <summary>Kullanıcının kendi doğrulama uygulamasını (TOTP) yönetmesi; oturum gerekir, değişiklikler mevcut parolayı da ister.</summary>
[Route("api/totp")]
public class TotpController(TotpService totp) : ApiController
{
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<IActionResult> Status(CancellationToken ct) => Ok(await totp.StatusAsync(Me.Id, ct));

    [HttpPost("setup")]
    public async Task<IActionResult> Setup(TotpPasswordRequest req, CancellationToken ct) => Ok(await totp.BeginAsync(Me.Id, req.CurrentPassword, Ip, ct));

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm(TotpConfirmRequest req, CancellationToken ct) =>
        Ok(await totp.ConfirmAsync(Me.Id, req.Code, Ip, ct), "Doğrulama uygulaması açıldı.");

    [HttpPost("recovery-codes")]
    public async Task<IActionResult> RenewRecoveryCodes(TotpPasswordRequest req, CancellationToken ct) =>
        Ok(await totp.RenewRecoveryCodesAsync(Me.Id, req.CurrentPassword, Ip, ct), "Yedek kodlar yenilendi.");

    [HttpPost("disable")]
    public async Task<IActionResult> Disable(TotpPasswordRequest req, CancellationToken ct)
    {
        await totp.DisableAsync(Me.Id, req.CurrentPassword, Ip, ct);
        return Ok<object?>(null, "Doğrulama uygulaması kapatıldı.");
    }
}
