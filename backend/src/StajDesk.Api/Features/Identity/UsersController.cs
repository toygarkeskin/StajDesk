using Microsoft.AspNetCore.RateLimiting;
using System.Net;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Api.Features;

[Route("api/users")]
public class UsersController(UserService users, TempPasswordMailer mailer, EmailChangeMailer emailChange) : ApiController
{
    [HasPermission(Permissions.UsersManage), HttpGet]
    public async Task<IActionResult> List([FromQuery] UserQuery q, CancellationToken ct) => Ok(await users.ListAsync(q, ct));

    [HasPermission(Permissions.UsersManage), HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(await users.GetAsync(id, ct));

    /// <summary>Yeni hesap oluşturur; geçici parola yalnızca bu yanıtta bir kez gösterilir.</summary>
    [HasPermission(Permissions.UsersManage), HttpPost]
    public async Task<IActionResult> Create(SaveUserRequest req, CancellationToken ct)
    {
        var r = await users.CreateAsync(req, Me, ct);
        var sent = await mailer.SendAsync(r.User.FullName, r.User.FirstName, r.User.Email, r.TemporaryPassword, ct);
        return Created(new { r.User, r.TemporaryPassword, emailSent = sent }, "Hesap oluşturuldu.");
    }

    [HasPermission(Permissions.UsersManage), HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveUserRequest req, CancellationToken ct)
    {
        var (u, previousEmail) = await users.UpdateAsync(id, req, Me, ct);
        if (previousEmail is null) return Ok(u, "Kullanıcı güncellendi.");
        var sent = await emailChange.NotifyPreviousAddressAsync(u.Id, u.FullName, u.FirstName, previousEmail, u.Email);
        return Ok(u, sent
            ? "Kullanıcı güncellendi. Eski e-posta adresine haber verildi."
            : "Kullanıcı güncellendi. Eski e-posta adresine haber gönderilemedi; kişiye siz bildirin.");
    }

    [HasPermission(Permissions.UsersManage, Permissions.RolesManage), HttpPut("{id:guid}/roles")]
    public async Task<IActionResult> SetRoles(Guid id, SetRolesRequest req, CancellationToken ct) => Ok(await users.SetRolesAsync(id, req, Me, ct), "Roller güncellendi.");

    /// <summary>Departman değiştirmeden önce: kalkacak roller ve devredilecek sorumluluklar.</summary>
    [HasPermission(Permissions.UsersManage), HttpGet("{id:guid}/mover")]
    public async Task<IActionResult> MoverPreview(Guid id, [FromQuery] int? departmentId, CancellationToken ct) => Ok(await users.MoverPreviewAsync(id, departmentId, ct));

    /// <summary>Devre dışı bırakmadan önce: devredilmesi gereken kayıt sayıları.</summary>
    [HasPermission(Permissions.UsersManage), HttpGet("{id:guid}/handover")]
    public async Task<IActionResult> HandoverPreview(Guid id, CancellationToken ct) => Ok(await users.HandoverPreviewAsync(id, ct));

    [HasPermission(Permissions.UsersManage), HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, DeactivateRequest req, CancellationToken ct) => Ok(await users.DeactivateAsync(id, req, Me, ct), "Hesap devre dışı bırakıldı.");

    [HasPermission(Permissions.UsersManage), HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct) => Ok(await users.ActivateAsync(id, Me, ct), "Hesap etkinleştirildi.");

    [HasPermission(Permissions.UsersManage), HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken ct)
    {
        var temporaryPassword = await users.ResetPasswordAsync(id, Me, ct);
        var u = await users.GetAsync(id, ct);
        var sent = await mailer.SendAsync(u.FullName, u.FirstName, u.Email, temporaryPassword, ct);
        return Ok(new { temporaryPassword, emailSent = sent }, "Geçici parola oluşturuldu.");
    }
}
