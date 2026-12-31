using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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