namespace StajDesk.Domain;

/// <summary>
/// Kullanıcının kayıtlı passkey'i (WebAuthn kimlik bilgisi). Yalnızca açık anahtar saklanır; özel anahtar cihazdan çıkmaz.
/// Biyometrik/PIN doğrulaması cihazda yapılır, sunucuya biyometrik veri hiç gitmez.
/// </summary>
public class PasskeyCredential
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public required byte[] CredentialId { get; set; }
    public required byte[] PublicKey { get; set; }
    public uint SignCount { get; set; }
    public Guid AaGuid { get; set; }
    /// <summary>Kullanıcının verdiği ad (ör. "İş telefonum").</summary>
    public required string Name { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
}

/// <summary>Passkey kayıt/giriş meydan okuması: kısa ömürlü ve tek kullanımlıdır; seçenekler sunucuda saklanır, istemciye güvenilmez.</summary>
public class PasskeyChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Kayıt için oturum açmış kullanıcı; usernameless girişte null.</summary>
    public Guid? UserId { get; set; }
    public PasskeyPurpose Purpose { get; set; }
    public required string OptionsJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
}

public enum PasskeyPurpose { Register = 1, Login = 2 }
