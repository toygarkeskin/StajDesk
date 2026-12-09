using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Messaging;

namespace StajDesk.Api.Common;

/// <summary>Yüklenen dosyaları uzantı, MIME türü, imza (magic number) ve boyuta göre doğrular; diske rastgele adla yazar.</summary>
public class FileStorage(IOptions<FileStorageOptions> options, AppDbContext db, ILogger<FileStorage> logger)
{
    private static readonly Dictionary<string, (string Mime, byte[][] Signatures)> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ("application/pdf", [[0x25, 0x50, 0x44, 0x46]]),
        [".png"] = ("image/png", [[0x89, 0x50, 0x4E, 0x47]]),
        [".jpg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        [".jpeg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        [".webp"] = ("image/webp", [[0x52, 0x49, 0x46, 0x46]]),
        [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", [[0x50, 0x4B, 0x03, 0x04]]),
        [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [[0x50, 0x4B, 0x03, 0x04]]),
        [".csv"] = ("text/csv", []),
        [".txt"] = ("text/plain", []),
    };

    public string Root => Path.GetFullPath(options.Value.Root);

    public async Task<StoredFile> SaveAsync(IFormFile file, Guid uploaderId, CancellationToken ct)
    {
        if (file.Length == 0) throw AppException.BadRequest("Boş dosya yüklenemez.");
        if (file.Length > options.Value.MaxBytes)
            throw AppException.BadRequest($"Dosya boyutu en fazla {options.Value.MaxBytes / 1024 / 1024} MB olabilir.");
        var ext = Path.GetExtension(file.FileName);
        if (!Allowed.TryGetValue(ext, out var rule))
            throw AppException.BadRequest("Bu dosya türü desteklenmiyor. İzin verilen türler: PDF, PNG, JPG, WEBP, DOCX, XLSX, CSV, TXT.");

        await using var input = file.OpenReadStream();
        var head = new byte[8];
        var read = await input.ReadAsync(head, ct);
        if (rule.Signatures.Length > 0 && !rule.Signatures.Any(sig => read >= sig.Length && head.AsSpan(0, sig.Length).SequenceEqual(sig)))
            throw AppException.BadRequest("Dosya içeriği uzantısıyla uyuşmuyor.");
        input.Position = 0;

        var id = Guid.NewGuid();
        var rel = Path.Combine(DateTime.UtcNow.ToString("yyyy-MM"), id.ToString("N") + ext.ToLowerInvariant());
        var full = Path.Combine(Root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using (var output = File.Create(full)) await input.CopyToAsync(output, ct);

        var safeName = Path.GetFileName(file.FileName);
        if (safeName.Length > 200) safeName = safeName[^200..];
        var stored = new StoredFile { Id = id, FileName = safeName, ContentType = rule.Mime, Size = file.Length, StoragePath = rel, UploadedById = uploaderId };
        db.Files.Add(stored);
        logger.LogInformation("Dosya yüklendi {FileId} {Size} bayt", id, file.Length);
        return stored;
    }

    /// <summary>
    /// SaveAsync'in sıkı doğrulamasını kullanır, ek olarak yalnızca verilen uzantılara izin verir ve boyutu <paramref name="maxBytes"/> ile sınırlar.
    /// Profil fotoğrafı gibi tek amaçlı yüklemeler için.
    /// </summary>
    public Task<StoredFile> SaveImageAsync(IFormFile file, Guid uploaderId, long maxBytes, CancellationToken ct)
    {
        var ext = Path.GetExtension(file.FileName);
        if (!ImageExtensions.Contains(ext)) throw AppException.BadRequest("Yalnızca PNG, JPG veya WEBP yüklenebilir.");
        if (file.Length > maxBytes) throw AppException.BadRequest($"Fotoğraf en fazla {maxBytes / 1024 / 1024} MB olabilir.");
        return SaveAsync(file, uploaderId, ct);
    }

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp" };

    /// <summary>Kaydı ve diskteki dosyayı siler (kayıt SaveChanges ile kalıcı olur). Dosya yoksa sessizce geçer.</summary>
    public void Delete(StoredFile file)
    {
        var full = Resolve(file.StoragePath);
        if (full is not null && File.Exists(full)) File.Delete(full);
        db.Files.Remove(file);
    }

    public Stream Open(StoredFile file)
    {
        var full = Resolve(file.StoragePath) ?? throw AppException.Forbidden();
        if (!File.Exists(full)) throw AppException.NotFound("Dosya");
        return File.OpenRead(full);
    }

    /// <summary>
    /// Göreli yolu tam yola çevirir; kök klasörün dışına (".." veya "uploads-evil" gibi aynı önekli kardeş klasöre) çıkıyorsa null döner.
    /// Karşılaştırma dizin ayracıyla yapılır: yalnızca "StartsWith(Root)" kök "…/uploads" iken "…/uploads-evil"i de kabul ederdi.
    /// </summary>
    public string? Resolve(string relativePath)
    {
        var root = Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relativePath));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }
}
