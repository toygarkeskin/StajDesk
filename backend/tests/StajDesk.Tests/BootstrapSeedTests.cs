using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;
using StajDesk.Infrastructure.Seed;

namespace StajDesk.Tests;

/// <summary>Canlı kurulum (demo verisi kapalı): tek yönetici, demo hesap yok.</summary>
public class BootstrapSeedTests
{
    private static AppDbContext EmptyDb()
    {
        _ = new TestWorld(); // alan şifrelemesini yapılandırır
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    }

    private static DbSeeder Seeder(AppDbContext db) => new(db, new PasswordHasher<User>(), NullLogger<DbSeeder>.Instance);
    private static SeedOptions Options(string? email) => new("Gecici-Parola-1", Path.GetTempPath(), DemoData: false, AdminEmail: email);

    [Fact]
    public async Task Yalnizca_ilk_yonetici_olusur_ve_parolasini_degistirmek_zorundadir()
    {
        var db = EmptyDb();
        await Seeder(db).SeedAsync(Options(" Yonetici@Sirket.com "));

        var admin = await db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).SingleAsync();
        Assert.Equal("yonetici@sirket.com", admin.Email);
        Assert.True(admin.MustChangePassword);
        Assert.Contains(admin.Roles, r => r.Role.Code == RoleCodes.SuperAdmin);
        Assert.Contains(admin.Roles, r => r.Role.Code == RoleCodes.Admin);
        Assert.NotEmpty(db.FormDefinitions);
        Assert.All(db.FormDefinitions.Include(f => f.OwnerDepartment).ToList(), f => Assert.NotNull(f.OwnerDepartment));
        Assert.DoesNotContain(db.Departments, d => d.Type == DepartmentType.Store);
        Assert.Empty(db.Tickets);

        await Seeder(db).SeedAsync(Options(null)); // dolu veritabanında e-posta aranmaz
        Assert.Single(db.Users);
    }

    [Fact]
    public async Task Eposta_yoksa_hicbir_sey_yazilmadan_durur()
    {
        var db = EmptyDb();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seeder(db).SeedAsync(Options("")));
        Assert.Empty(db.Departments);
        Assert.Empty(db.Roles);
    }
}
