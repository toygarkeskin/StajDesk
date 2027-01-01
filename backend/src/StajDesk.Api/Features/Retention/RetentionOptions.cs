namespace StajDesk.Api.Features;

/// <summary>Teknik kayıtların saklama süreleri (gün). 0: süresiz saklanır.</summary>
public class RetentionOptions
{
    public const int MinDays = 7, MinAuditDays = 90, MaxDays = 36_500;

    public RetentionMode Mode { get; set; } = RetentionMode.Off;
    /// <summary>Oturum jetonları, giriş kodları ve passkey denemeleri: süreleri dolduktan sonra geçen gün.</summary>
    public int SessionDays { get; set; } = 30;
    /// <summary>Kuyruğa aktarılmış olaylar. Aktarılmamış olay yaşı ne olursa olsun silinmez.</summary>
    public int OutboxDays { get; set; } = 30;
    public int NotificationDays { get; set; } = 180;
    public int AuditDays { get; set; } = 730;

    /// <summary>Silme geri alınamaz: eksi ya da yanlışlıkla çok kısa yazılmış süreyle uygulama açılmaz.</summary>
    public bool IsValid() => Enum.IsDefined(Mode)
        && Allowed(SessionDays, MinDays) && Allowed(OutboxDays, MinDays) && Allowed(NotificationDays, MinDays) && Allowed(AuditDays, MinAuditDays);

    private static bool Allowed(int days, int min) => days == 0 || (days >= min && days <= MaxDays);
}
