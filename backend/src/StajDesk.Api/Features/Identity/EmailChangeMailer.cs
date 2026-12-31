using Microsoft.Extensions.Options;
using StajDesk.Infrastructure.Email;

namespace StajDesk.Api.Features;

/// <summary>
/// Hesabın e-posta adresi değişince ESKİ adrese haber verir: adresi değiştirip parola sıfırlayarak yapılan ele geçirme fark edilsin.
/// Adres kuyruğa ya da günlüğe yazılmaz. Gönderilemezse değişiklik geri alınmaz; sonuç yöneticiye söylenir.
/// </summary>
public class EmailChangeMailer(IEmailSender email, IOptions<SmtpOptions> options, ILogger<EmailChangeMailer> logger)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>İptal belirteci almaz: değişikliği yapan kişi isteği yarıda keserek haberi engelleyememeli.</summary>
    public async Task<bool> NotifyPreviousAddressAsync(Guid userId, string fullName, string firstName, string previousAddress, string newAddress)
    {
        if (!email.Enabled) return false;
        var message = $"StajDesk hesabınızın e-posta adresi {LoginCodeService.MaskEmail(newAddress)} olarak değiştirildi. Giriş kodları ve bildirimler artık yeni adrese gidecek. Bu değişikliği beklemiyorsanız hemen BT ile iletişime geçiniz.";
        var link = $"{options.Value.PortalUrl.TrimEnd('/')}/login";
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            await email.SendAsync([new EmailMessage(fullName, previousAddress, "[StajDesk] E-posta adresiniz değiştirildi",
                $"Merhaba {firstName},\n\n{message}\n\n{link}",
                EmailTemplate.Render(firstName, "E-posta adresiniz değiştirildi", message, link))], timeout.Token);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError("E-posta değişikliği eski adrese bildirilemedi {UserId}: {Error}", userId, ex.Message);
            return false;
        }
    }
}