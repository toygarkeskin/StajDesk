using System.Net;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Data;

namespace StajDesk.Tests;

/// <summary>Herkese açık demo oturumu: yalnızca Çalışan rolü, hiçbir yazma, ziyaretçinin IP'si saklanmaz.</summary>
public class DemoLoginTests
{
    private readonly TestWorld w = new();
    private readonly MutableClock clock = new(TestWorld.Now);

    private AuthService Auth(bool enabled = true, string? email = null)
    {
        var hasher = new PasswordHasher<User>();
        var jwt = Options.Create(new JwtOptions { Key = new string('k', 48) });
        var memory = new MemoryLoginCounterStore(clock);
        return new AuthService(w.Db, hasher, new JwtTokenService(jwt, clock), new LoginRateLimiter(memory, memory, NullLogger<LoginRateLimiter>.Instance),
            jwt, clock, new LoginCodeService(w.Db, new FakeEmailSender(false), Options.Create(new LoginCodeOptions()), clock, NullLogger<LoginCodeService>.Instance),
            null!, new TotpService(w.Db, hasher, null!, clock, NullLogger<TotpService>.Instance), new FakeSessions(), NullLogger<AuthService>.Instance,
            Options.Create(new DemoOptions { Enabled = enabled, Email = email ?? w.Employee.Email }));
    }

    private async Task GiveRoleAsync(User user, string code)
    {
        var role = await w.Db.Roles.FirstOrDefaultAsync(r => r.Code == code) ?? new Role { Code = code, Name = code, Permissions = [] };
        user.Roles.Add(new UserRole { User = user, Role = role });
        await w.Db.SaveChangesAsync();
    }

    private static bool HasDemoClaim(AuthResponse r) => new JsonWebToken(r.AccessToken).Claims.Any(c => c is { Type: DemoReadOnlyMiddleware.Claim, Value: "1" });

    [Fact]
    public async Task Varsayilan_olarak_kapalidir()
    {
        Assert.False(new DemoOptions().Enabled);
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        var ex = await Assert.ThrowsAsync<AppException>(() => Auth(enabled: false).DemoLoginAsync(default));
        Assert.Equal(HttpStatusCode.NotFound, ex.Status);
        Assert.Empty(await w.Db.RefreshTokens.ToListAsync());
    }

    [Fact]
    public async Task Oturum_demo_isaretlidir_ve_ziyaretci_izi_birakmaz()
    {
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        var (res, raw) = await Auth().DemoLoginAsync(default);

        Assert.True(res.User.IsDemo);
        Assert.True(HasDemoClaim(res));
        var token = await w.Db.RefreshTokens.AsNoTracking().SingleAsync();
        Assert.Null(token.CreatedByIp);
        Assert.Equal(clock.Now + AuthService.DemoSessionLifetime, token.ExpiresAt);
        Assert.Empty(await w.Db.AuditLogs.ToListAsync());

        var (refreshed, _) = await Auth().RefreshAsync(raw, "1.1.1.1", default);
        Assert.True(HasDemoClaim(refreshed), "Yenilenen oturum da salt okunur kalmalı");
        Assert.All(await w.Db.RefreshTokens.AsNoTracking().ToListAsync(), t => Assert.Null(t.CreatedByIp));
    }

    [Theory]
    [InlineData(RoleCodes.Admin)]
    [InlineData(RoleCodes.Hr)]
    [InlineData(RoleCodes.Manager)]
    public async Task Yetkili_hesap_demo_olarak_acilmaz(string code)
    {
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        await GiveRoleAsync(w.Employee, code);
        var ex = await Assert.ThrowsAsync<AppException>(() => Auth().DemoLoginAsync(default));
        Assert.Equal("DEMO_UNAVAILABLE", ex.Code);
    }

    [Fact]
    public async Task Bir_ziyaretcinin_eski_cerezi_digerlerinin_oturumunu_kapatmaz()
    {
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        var (_, first) = await Auth().DemoLoginAsync(default);
        var (_, second) = await Auth().DemoLoginAsync(default);
        await Auth().RefreshAsync(first, null, default);
        clock.Now += TimeSpan.FromMinutes(5);

        await Assert.ThrowsAsync<AppException>(() => Auth().RefreshAsync(first, null, default));
        await Auth().RefreshAsync(second, null, default); // ikinci ziyaretçi etkilenmez
    }

    [Theory]
    [InlineData(false)] // demo kapatıldı
    [InlineData(true)]  // demo başka hesaba geçti
    public async Task Demo_oturumu_gercek_oturuma_donusmez(bool stillEnabled)
    {
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        var (_, raw) = await Auth().DemoLoginAsync(default);
        var later = Auth(stillEnabled, w.OtherEmployee.Email);
        var ex = await Assert.ThrowsAsync<AppException>(() => later.RefreshAsync(raw, "1.1.1.1", default));
        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        Assert.Single(await w.Db.RefreshTokens.AsNoTracking().ToListAsync()); // yeni oturum kaydı açılmadı
    }

    [Fact]
    public async Task Dugme_yalnizca_hesap_uygunsa_gosterilir()
    {
        Assert.False(await Auth().IsDemoAvailableAsync(default)); // rolü yok
        await GiveRoleAsync(w.Employee, RoleCodes.Employee);
        Assert.True(await Auth().IsDemoAvailableAsync(default));
        Assert.False(await Auth(enabled: false).IsDemoAvailableAsync(default));
        Assert.False(await Auth(email: "yok@devoplus.local").IsDemoAvailableAsync(default));
    }

    [Fact]
    public async Task Diger_hesaplarin_oturumu_demo_sayilmaz()
    {
        var (raw, hash) = JwtTokenService.CreateRefreshToken();
        w.Db.RefreshTokens.Add(new RefreshToken { UserId = w.OtherEmployee.Id, TokenHash = hash, ExpiresAt = clock.Now.AddDays(7), CreatedAt = clock.Now });
        await w.Db.SaveChangesAsync();
        var (res, newRaw) = await Auth().RefreshAsync(raw, "1.1.1.1", default);
        Assert.False(res.User.IsDemo);
        Assert.False(HasDemoClaim(res));
        var token = await w.Db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == JwtTokenService.HashToken(newRaw));
        Assert.Equal("1.1.1.1", token.CreatedByIp);
        Assert.Equal(clock.Now.AddDays(new JwtOptions().RefreshTokenDays), token.ExpiresAt);
    }

    // ---------------------------------------------------------------- istek engeli
    private static async Task<(int Status, bool Reached, bool ReadOnly)> SendAsync(string method, string path, bool demo = true)
    {
        var reached = false;
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(demo ? [new Claim("sub", Guid.NewGuid().ToString()), new Claim(DemoReadOnlyMiddleware.Claim, "1")] : [new Claim("sub", Guid.NewGuid().ToString())], "test"));
        await new DemoReadOnlyMiddleware(_ => { reached = true; return Task.CompletedTask; }).InvokeAsync(ctx);
        return (ctx.Response.StatusCode, reached, ctx.Items.ContainsKey(DemoReadOnlyMiddleware.ItemKey));
    }

    [Fact]
    public async Task Oturum_uclari_disinda_hicbir_yazma_ucu_demoya_acik_degildir()
    {
        var writes = typeof(ApiController).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(ApiController).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .SelectMany(m => m.GetCustomAttributes<HttpMethodAttribute>())
                .SelectMany(a => a.HttpMethods.Select(http => (Http: http, Path: "/" + string.Join('/', new[] { t.GetCustomAttribute<Microsoft.AspNetCore.Mvc.RouteAttribute>()!.Template, a.Template }.Where(x => !string.IsNullOrEmpty(x)))))))
            .Where(x => x.Http != "GET").ToList();
        Assert.True(writes.Count > 100, $"Beklenenden az yazma ucu bulundu: {writes.Count}");

        var open = new List<string>();
        foreach (var (http, path) in writes)
        {
            var r = await SendAsync(http, path);
            if (r.Reached) open.Add(path); else Assert.Equal(403, r.Status);
        }
        Assert.Equal(["/api/auth/logout", "/api/auth/refresh"], open.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("PUT", "/api/auth/logout")]
    [InlineData("POST", "/api/auth/logout/x")]
    [InlineData("TRACE", "/api/tickets")]
    public async Task Istisna_yalnizca_tam_yol_ve_POST_icindir(string method, string path) => Assert.False((await SendAsync(method, path)).Reached);

    [Fact]
    public async Task Okuma_gecer_ama_istek_salt_okunur_isaretlenir()
    {
        Assert.Equal((200, true, true), await SendAsync("GET", "/api/tickets"));
        Assert.Equal((200, true, true), await SendAsync("POST", "/hubs/notifications/negotiate"));
        Assert.Equal((200, true, false), await SendAsync("DELETE", "/api/tickets/1", demo: false));
    }

    // ---------------------------------------------------------------- veritabanı engeli
    private sealed class Visitor(bool readOnly) : ICurrentUser
    {
        public Guid? UserId => null;
        public string? UserName => null;
        public string? IpAddress => null;
        public bool IsReadOnly => readOnly;
    }

    [Fact]
    public async Task Salt_okunur_istekte_hicbir_yazma_veritabanina_gitmez()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        AppDbContext Open(bool readOnly) => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection)
            .AddInterceptors(new AuditInterceptor(new Visitor(readOnly), TimeProvider.System), new ReadOnlyInterceptor(new Visitor(readOnly))).Options);

        await using (var db = Open(false))
        {
            await db.Database.EnsureCreatedAsync();
            db.Departments.Add(new Department { Name = "Muhasebe", Type = DepartmentType.HeadOffice });
            await db.SaveChangesAsync();
        }
        await using (var db = Open(true))
        {
            (await db.Departments.SingleAsync()).Name = "Bozuldu";
            db.Departments.Add(new Department { Name = "Yeni", Type = DepartmentType.HeadOffice });
            Assert.Equal(0, await db.SaveChangesAsync());
            Assert.Equal(0, db.SaveChanges());
            Assert.Equal(0, await db.Departments.ExecuteUpdateAsync(s => s.SetProperty(d => d.Name, "Bozuldu")));
            Assert.Equal(0, await db.Departments.ExecuteDeleteAsync());
        }
        await using (var db = Open(false))
        {
            Assert.Equal("Muhasebe", (await db.Departments.SingleAsync()).Name);
            Assert.Equal(1, await db.Departments.ExecuteUpdateAsync(s => s.SetProperty(d => d.Name, "Mali İşler"))); // normal istek etkilenmez
        }
    }
}