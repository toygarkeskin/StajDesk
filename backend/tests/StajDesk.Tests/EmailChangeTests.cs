using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Common;
using StajDesk.Api.Features;
using StajDesk.Domain;
using StajDesk.Infrastructure.Email;

namespace StajDesk.Tests;

/// <summary>Hesabın e-posta adresi değişince eski adresin sahibi haberdar olmalı.</summary>
public class EmailChangeTests
{
    private readonly TestWorld w = new();
    private UserService Users => new(w.Db, new PasswordHasher<User>(), w.Events, new NullCache(), new FakeSessions(), new AccountHandover(w.Db), w.Clock, NullLogger<UserService>.Instance);

    private static EmailChangeMailer Mailer(IEmailSender sender) =>
        new(sender, Options.Create(new SmtpOptions { PortalUrl = "http://portal.test/" }), NullLogger<EmailChangeMailer>.Instance);

    private static SaveUserRequest Req(User u, string email) =>
        new(u.FirstName, u.LastName, email, u.EmployeeNo, u.DepartmentId, u.JobTitleId, u.ManagerId, u.Phone, u.BirthDate, u.HireDate, u.EmploymentType, u.Location, null, null);

    private sealed class BrokenSender : IEmailSender
    {
        public bool Enabled => true;
        public Task SendAsync(IReadOnlyList<EmailMessage> messages, CancellationToken ct) => throw new InvalidOperationException("SMTP kapalı");
    }

    [Fact]
    public async Task Adres_degisince_eski_adres_doner()
    {
        var old = w.Employee.Email;

        var r = await Users.UpdateAsync(w.Employee.Id, Req(w.Employee, " Yeni.Adres@test "), TestWorld.Ctx(w.Agent), default);

        Assert.Equal(old, r.PreviousEmail);
        Assert.Equal("yeni.adres@test", r.User.Email);
    }

    [Fact]
    public async Task Adres_ayni_kalinca_haber_gerekmez()
    {
        var r = await Users.UpdateAsync(w.Employee.Id, Req(w.Employee, w.Employee.Email.ToUpperInvariant()), TestWorld.Ctx(w.Agent), default);

        Assert.Null(r.PreviousEmail);
    }

    private async Task GiveRoleAsync(User user, string code)
    {
        user.Roles.Add(new UserRole { User = user, Role = new Role { Code = code, Name = code, Permissions = [] } });
        await w.Db.SaveChangesAsync();
    }

    [Theory]
    [InlineData(RoleCodes.Manager)]
    [InlineData(RoleCodes.DepartmentManager)]
    [InlineData(RoleCodes.Director)]
    public async Task IT_onay_veren_hesabin_adresini_degistiremez(string code)
    {
        await GiveRoleAsync(w.OtherEmployee, code);
        var old = w.OtherEmployee.Email;

        var ex = await Assert.ThrowsAsync<AppException>(() => Users.UpdateAsync(w.OtherEmployee.Id, Req(w.OtherEmployee, "yeni@test"), TestWorld.Ctx(w.Agent), default));

        Assert.Equal(HttpStatusCode.Forbidden, ex.Status);
        Assert.Equal(old, w.OtherEmployee.Email);
    }

    [Fact]
    public async Task IT_onay_veren_hesabin_diger_bilgilerini_duzenler_ve_parolasini_sifirlar()
    {
        await GiveRoleAsync(w.OtherEmployee, RoleCodes.Manager);

        var r = await Users.UpdateAsync(w.OtherEmployee.Id, Req(w.OtherEmployee, w.OtherEmployee.Email) with { Location = "Ankara" }, TestWorld.Ctx(w.Agent), default);

        Assert.Equal("Ankara", r.User.Location);
        Assert.NotEmpty(await Users.ResetPasswordAsync(w.OtherEmployee.Id, TestWorld.Ctx(w.Agent), default));
    }

    [Theory]
    [InlineData(RoleCodes.Admin)]
    [InlineData(RoleCodes.SuperAdmin)]
    public async Task Yonetici_onay_veren_hesabin_adresini_degistirir(string actorRole)
    {
        await GiveRoleAsync(w.OtherEmployee, RoleCodes.Director);
        var actor = new UserContext(w.Agent.Id, w.Agent.FullName, null, new HashSet<string> { actorRole }, new HashSet<string> { Permissions.UsersManage });

        var r = await Users.UpdateAsync(w.OtherEmployee.Id, Req(w.OtherEmployee, "yeni@test"), actor, default);

        Assert.Equal("yeni@test", r.User.Email);
    }

    [Fact]
    public async Task Haber_eski_adrese_gider_ve_yeni_adresi_maskeler()
    {
        var sender = new FakeEmailSender();

        Assert.True(await Mailer(sender).NotifyPreviousAddressAsync(Guid.NewGuid(), "Ali Veli", "Ali", "ali@ornek.test", "saldirgan@ornek.test"));

        var mail = Assert.Single(sender.Sent);
        Assert.Equal("ali@ornek.test", mail.ToAddress);
        Assert.Contains("sa*******@ornek.test", mail.TextBody);
        Assert.DoesNotContain("saldirgan", mail.TextBody + mail.HtmlBody);
    }

    [Fact]
    public async Task Eposta_kapaliysa_ya_da_hata_verirse_gonderildi_denmez()
    {
        Assert.False(await Mailer(new FakeEmailSender(enabled: false)).NotifyPreviousAddressAsync(Guid.NewGuid(), "Ali Veli", "Ali", "ali@ornek.test", "yeni@ornek.test"));
        Assert.False(await Mailer(new BrokenSender()).NotifyPreviousAddressAsync(Guid.NewGuid(), "Ali Veli", "Ali", "ali@ornek.test", "yeni@ornek.test"));
    }
}