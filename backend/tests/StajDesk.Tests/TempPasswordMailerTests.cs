using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StajDesk.Api.Features;
using StajDesk.Infrastructure.Email;

namespace StajDesk.Tests;

public class TempPasswordMailerTests
{
    private static TempPasswordMailer Mailer(FakeEmailSender sender) =>
        new(sender, Options.Create(new SmtpOptions { PortalUrl = "http://portal.test/" }), NullLogger<TempPasswordMailer>.Instance);

    [Fact]
    public async Task Gecici_parola_calisanin_adresine_gider()
    {
        var sender = new FakeEmailSender();

        Assert.True(await Mailer(sender).SendAsync("Ali Veli", "Ali", "ali@ornek.test", "Gecici-123!", CancellationToken.None));

        var mail = Assert.Single(sender.Sent);
        Assert.Equal("ali@ornek.test", mail.ToAddress);
        Assert.Contains("Gecici-123!", mail.TextBody);
        Assert.Contains("http://portal.test/login", mail.TextBody);
    }

    [Fact]
    public async Task Eposta_kapaliysa_gonderildi_denmez()
    {
        var sender = new FakeEmailSender(enabled: false);

        Assert.False(await Mailer(sender).SendAsync("Ali Veli", "Ali", "ali@ornek.test", "Gecici-123!", CancellationToken.None));
        Assert.Empty(sender.Sent);
    }
}
