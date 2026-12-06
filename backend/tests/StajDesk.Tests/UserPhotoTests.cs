using System.Reflection;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Seed;

namespace StajDesk.Tests;

/// <summary>İK-only profil fotoğrafı: yetki ayrımı, dosya doğrulama ve eski dosyanın temizlenmesi.</summary>
public class UserPhotoTests : IDisposable
{
    private readonly TestWorld w = new();
    private readonly string root = Path.Combine(Path.GetTempPath(), "stajdesk-photo-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private UserPhotoController Controller(User actor)
    {
        var storage = new FileStorage(Options.Create(new FileStorageOptions { Root = root }), w.Db, NullLogger<FileStorage>.Instance);
        var c = new UserPhotoController(storage, w.Db, NullLogger<UserPhotoController>.Instance);
        var identity = new ClaimsIdentity([new Claim("sub", actor.Id.ToString()), new Claim("name", actor.FullName)], "test");
        c.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        return c;
    }

    private static IFormFile Image(string name, byte[] head, int size = 64)
    {
        var bytes = head.Concat(new byte[Math.Max(0, size - head.Length)]).ToArray();
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);
    }

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void Yukleme_ve_kaldirma_yalnizca_users_photo_manage_yetkisiyle_acilir()
    {
        var m = typeof(UserPhotoController);
        foreach (var name in new[] { nameof(UserPhotoController.Put), nameof(UserPhotoController.Delete) })
        {
            var attr = m.GetMethod(name)!.GetCustomAttribute<HasPermissionAttribute>();
            Assert.NotNull(attr);
            Assert.Equal($"perm:{Permissions.UsersPhotoManage}", attr!.Policy);
        }
        // Görüntüleme yetki gerektirmez (giriş yeterli): rehber ve menü herkese fotoğrafı gösterir.
        Assert.Null(m.GetMethod(nameof(UserPhotoController.Get))!.GetCustomAttribute<HasPermissionAttribute>());
    }

    [Fact]
    public async Task Seed_yukseltmesi_yetkiyi_yalnizca_IK_rolune_ekler()
    {
        w.Db.Roles.Add(new Role { Code = RoleCodes.Hr, Name = "İK", IsSystem = true, Permissions = [Permissions.LeaveManage] });
        w.Db.Roles.Add(new Role { Code = RoleCodes.Admin, Name = "Admin", IsSystem = true, Permissions = [Permissions.UsersManage] });
        await w.Db.SaveChangesAsync();
        var seeder = new DbSeeder(w.Db, new PasswordHasher<User>(), NullLogger<DbSeeder>.Instance);
        await seeder.SeedAsync(new SeedOptions("x", root));
        await seeder.SeedAsync(new SeedOptions("x", root)); // ikinci çalıştırma yinelenmez

        var hr = await w.Db.Roles.SingleAsync(r => r.Code == RoleCodes.Hr);
        Assert.Equal(1, hr.Permissions.Count(p => p == Permissions.UsersPhotoManage));
        var admin = await w.Db.Roles.SingleAsync(r => r.Code == RoleCodes.Admin);
        Assert.DoesNotContain(Permissions.UsersPhotoManage, admin.Permissions);
    }

    [Fact]
    public async Task Yukleme_fotografi_baglar_ve_degisimde_eski_dosyayi_siler()
    {
        var c = Controller(w.Agent);
        await c.Put(w.Employee.Id, Image("a.png", Png), default);
        var first = (await w.Db.Users.AsNoTracking().SingleAsync(u => u.Id == w.Employee.Id)).PhotoFileId;
        Assert.NotNull(first);
        var firstPath = Path.Combine(root, (await w.Db.Files.SingleAsync(f => f.Id == first)).StoragePath);
        Assert.True(File.Exists(firstPath));

        await c.Put(w.Employee.Id, Image("b.png", Png), default);
        var second = (await w.Db.Users.AsNoTracking().SingleAsync(u => u.Id == w.Employee.Id)).PhotoFileId;
        Assert.NotEqual(first, second);
        Assert.False(File.Exists(firstPath));
        Assert.False(await w.Db.Files.AnyAsync(f => f.Id == first));

        await c.Delete(w.Employee.Id, default);
        Assert.Null((await w.Db.Users.AsNoTracking().SingleAsync(u => u.Id == w.Employee.Id)).PhotoFileId);
        Assert.Empty(await w.Db.Files.ToListAsync());
    }

    [Fact]
    public async Task Gecersiz_dosyalar_reddedilir_ve_kayit_degismez()
    {
        var c = Controller(w.Agent);
        await Assert.ThrowsAsync<AppException>(() => c.Put(w.Employee.Id, Image("x.pdf", Encoding.ASCII.GetBytes("%PDF-1.4")), default)); // tür
        await Assert.ThrowsAsync<AppException>(() => c.Put(w.Employee.Id, Image("x.png", [0x00, 0x01, 0x02, 0x03]), default));          // imza
        await Assert.ThrowsAsync<AppException>(() => c.Put(w.Employee.Id, Image("x.png", Png, 3 * 1024 * 1024), default));              // boyut
        Assert.Null((await w.Db.Users.AsNoTracking().SingleAsync(u => u.Id == w.Employee.Id)).PhotoFileId);
    }

    [Fact]
    public async Task Fotografsiz_kullanici_icin_Get_404_verir()
    {
        var c = Controller(w.Employee);
        await Assert.ThrowsAsync<AppException>(() => c.Get(w.Employee.Id, default));
    }
}
