using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;

namespace StajDesk.Tests;

public class RegistrationAndStatsTests
{
    private static async Task<RegistrationService> Service(TestWorld w, bool enabled, string domain = "devoplus.local")
    {
        if (!await w.Db.Roles.AnyAsync(r => r.Code == RoleCodes.Employee))
        {
            w.Db.Roles.Add(new Role { Code = RoleCodes.Employee, Name = "Çalışan" });
            await w.Db.SaveChangesAsync();
        }
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:SelfRegistration:Enabled"] = enabled.ToString(),
            ["Auth:SelfRegistration:EmailDomain"] = domain,
        }).Build();
        return new RegistrationService(w.Db, new PasswordHasher<User>(), config, NullLogger<RegistrationService>.Instance);
    }

    [Fact]
    public async Task Demo_acikken_disaridan_kayit_kapalidir()
    {
        var w = new TestWorld();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:SelfRegistration:Enabled"] = "true", ["Auth:SelfRegistration:EmailDomain"] = "devoplus.local", ["Demo:Enabled"] = "true",
        }).Build();
        var service = new RegistrationService(w.Db, new PasswordHasher<User>(), config, NullLogger<RegistrationService>.Instance);
        Assert.False(service.Info().Enabled);
        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegisterAsync(Req(), default));
        Assert.Equal(HttpStatusCode.Forbidden, ex.Status);
    }

    private static RegisterRequest Req(string email = "Yeni.Kisi@devoplus.local") => new("Yeni", "Kişi", email, "Deneme-Parola1");

    [Fact]
    public async Task Kayit_yalniz_calisan_roluyle_hesap_acar()
    {
        var w = new TestWorld();
        await (await Service(w, true)).RegisterAsync(Req(), default);

        var user = await w.Db.Users.Include(u => u.Roles).ThenInclude(r => r.Role).SingleAsync(u => u.Email == "yeni.kisi@devoplus.local");
        Assert.Equal(RoleCodes.Employee, Assert.Single(user.Roles).Role.Code);
        Assert.NotEqual("Deneme-Parola1", user.PasswordHash);
    }

    [Theory]
    [InlineData(false, "a@devoplus.local", HttpStatusCode.Forbidden)]
    [InlineData(true, "a@baska.com", HttpStatusCode.BadRequest)]
    [InlineData(true, "a@kotudevoplus.local", HttpStatusCode.BadRequest)]
    public async Task Kapaliyken_ve_yabanci_alan_adindan_kayit_olmaz(bool enabled, string email, HttpStatusCode expected)
    {
        var w = new TestWorld();
        var service = await Service(w, enabled);
        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegisterAsync(Req(email), default));
        Assert.Equal(expected, ex.Status);
    }

    [Fact]
    public async Task Ayni_eposta_ikinci_kez_kaydolamaz()
    {
        var w = new TestWorld();
        var service = await Service(w, true);
        await service.RegisterAsync(Req(), default);
        var ex = await Assert.ThrowsAsync<AppException>(() => service.RegisterAsync(Req("yeni.kisi@devoplus.local"), default));
        Assert.Equal(HttpStatusCode.Conflict, ex.Status);
    }

    [Fact]
    public async Task Istatistik_yalniz_gorulebilen_talepleri_sayar()
    {
        var w = new TestWorld();
        await w.Tickets().CreateAsync(new("Monitör titriyor", "İkinci monitör kararıyor.", w.Category.Id, TicketPriority.Medium, TicketType.Incident, null, null), w.EmployeeCtx);
        var stats = new StatsService(w.Db, w.Tickets(), new NullCache());

        var mine = await stats.GetAsync(w.EmployeeCtx, default);
        var other = await stats.GetAsync(TestWorld.Ctx(w.OtherEmployee), default);

        Assert.Equal(1, mine.Total);
        Assert.Equal(1, mine.ByStatus.Single(c => c.Key == nameof(TicketStatus.Open)).Value);
        Assert.Equal(0, other.Total);
    }
}
