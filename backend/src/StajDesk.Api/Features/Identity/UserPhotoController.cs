using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajDesk.Api.Common;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Api.Features;

/// <summary>
/// Profil fotoğrafı. Görüntüleme giriş yapmış herkese açıktır (rehber, menü); yükleme, değiştirme ve kaldırma yalnızca
/// <see cref="Permissions.UsersPhotoManage"/> yetkisi olanlara (İK rolü) aittir. Çalışan kendi fotoğrafını değiştiremez;
/// IT ve yöneticiler yalnızca teknik altyapıyı yönetir, bu yetkiye sahip değildir.
/// </summary>
[Route("api/users/{userId:guid}/photo")]
public class UserPhotoController(FileStorage storage, AppDbContext db, ILogger<UserPhotoController> logger) : ApiController
{
    private const long MaxBytes = 2 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> Get(Guid userId, CancellationToken ct)
    {
        var fileId = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PhotoFileId).FirstOrDefaultAsync(ct);
        var file = fileId is null ? null : await db.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId, ct);
        if (file is null) throw AppException.NotFound("Fotoğraf");
        // Dosya adı sürümlüdür (PhotoFileId); tarayıcı önbelleği güvenle uzun tutulabilir ama yalnızca oturum açmış kullanıcıya özeldir.
        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(storage.Open(file), file.ContentType);
    }

    [HasPermission(Permissions.UsersPhotoManage), HttpPut, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Put(Guid userId, IFormFile file, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw AppException.NotFound("Kullanıcı");
        var stored = await storage.SaveImageAsync(file, Me.Id, MaxBytes, ct);
        var old = user.PhotoFileId is { } oldId ? await db.Files.FirstOrDefaultAsync(f => f.Id == oldId, ct) : null;
        user.PhotoFileId = stored.Id;
        await db.SaveChangesAsync(ct);
        if (old is not null) { storage.Delete(old); await db.SaveChangesAsync(ct); }
        logger.LogInformation("Profil fotoğrafı güncellendi {UserId} işlemi yapan {ActorId}", userId, Me.Id);
        return Ok(new { photoFileId = stored.Id }, "Fotoğraf güncellendi.");
    }

    [HasPermission(Permissions.UsersPhotoManage), HttpDelete]
    public async Task<IActionResult> Delete(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw AppException.NotFound("Kullanıcı");
        if (user.PhotoFileId is not { } fileId) return Ok<object?>(null, "Fotoğraf zaten yok.");
        var old = await db.Files.FirstOrDefaultAsync(f => f.Id == fileId, ct);
        user.PhotoFileId = null;
        await db.SaveChangesAsync(ct);
        if (old is not null) { storage.Delete(old); await db.SaveChangesAsync(ct); }
        logger.LogInformation("Profil fotoğrafı kaldırıldı {UserId} işlemi yapan {ActorId}", userId, Me.Id);
        return Ok<object?>(null, "Fotoğraf kaldırıldı.");
    }
}
