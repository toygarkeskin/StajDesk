namespace StajDesk.Domain;

/// <summary>
/// Kullanıcının doğrulama uygulaması (TOTP) kaydı; kullanıcı başına en fazla bir tane. Gizli anahtar alan düzeyinde şifreli saklanır.
/// <see cref="ConfirmedAt"/> boşsa kurulum yarım kalmıştır ve girişte kod istenmez.
/// </summary>
public class TotpCredential
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    /// <summary>Base32 gizli anahtar.</summary>
    public required string Secret { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    /// <summary>Kabul edilen son kodun zaman adımı; aynı ya da daha eski adımın kodu yeniden kullanılamaz. Eşzamanlılık belirtecidir.</summary>
    public long LastUsedStep { get; set; }
}

/// <summary>Telefon kaybolursa kullanılan tek kullanımlık yedek kod. Yalnızca özeti saklanır; kullanılınca silinir.</summary>
public class TotpRecoveryCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public required string CodeHash { get; set; }
}
