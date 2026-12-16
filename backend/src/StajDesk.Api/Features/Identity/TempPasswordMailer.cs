using Microsoft.Extensions.Options;
using StajDesk.Infrastructure.Email;

namespace StajDesk.Api.Features;

/// <summary>
/// Geçici parolayı çalışanın kurumsal e-posta adresine gönderir. Parola kuyruğa ya da veritabanına yazılmaz, günlüğe düşmez.
/// Gönderilemezse hesap işlemi geri alınmaz: parola ekranda gösterilmeye devam eder ve yönetici elden iletir.
/// </summary>
public class TempPasswordMailer(IEmailSender email, IOptions<SmtpOptions> options, ILogger<TempPasswordMailer> logger)
{
    public async Task<bool> SendAsync(string fullName, string firstName, string address, string temporaryPassword, CancellationToken ct)
    {
        if (!email.Enabled) return false;
        const string message = "StajDesk hesabınız için geçici parola oluşturuldu. Kurumsal e-posta adresiniz ve aşağıdaki parola ile giriş yapın; ilk girişte kendi parolanızı belirlemeniz istenecek. Bu işlemi beklemiyorsanız BT ile iletişime geçiniz.";
        var link = $"{options.Value.PortalUrl.TrimEnd('/')}/login";
        try
        {
            await email.SendAsync([new EmailMessage(fullName, address, "[StajDesk] Geçici parolanız",
                $"Merhaba {firstName},\n\n{message}\n\nGeçici parola: {temporaryPassword}\n\n{link}",
                EmailTemplate.Render(firstName, "Geçici parolanız", message, link, temporaryPassword))], ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError("Geçici parola e-postası gönderilemedi: {Error}", ex.Message);
            return false;
        }
    }
}
