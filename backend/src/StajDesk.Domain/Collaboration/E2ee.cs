namespace StajDesk.Domain;

/// <summary>
/// Uçtan uca şifreli mesajlaşma cihazı (bir tarayıcı profili). Özel anahtarlar yalnızca cihazdadır; sunucu yalnızca açık anahtarları bilir.
/// Protokol: Olm (Double Ratchet, libolm). Sunucu mesaj içeriğini okuyamaz; yalnızca kimin kime ne zaman yazdığını (üstveri) görür.
/// </summary>
public class E2eeDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public required string Name { get; set; }
    /// <summary>Curve25519 kimlik anahtarı (base64, dolgusuz, 43 karakter).</summary>
    public required string IdentityKey { get; set; }
    /// <summary>Ed25519 imza anahtarı (base64, dolgusuz, 43 karakter).</summary>
    public required string SigningKey { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>Cihazın yayımladığı tek kullanımlık açık anahtar; oturum başlatan göndericiye bir kez verilir.</summary>
public class E2eeOneTimeKey
{
    public long Id { get; set; }
    public Guid DeviceId { get; set; }
    public E2eeDevice Device { get; set; } = null!;
    public required string KeyId { get; set; }
    public required string PublicKey { get; set; }
    /// <summary>Verildiği an. Eşzamanlılık belirteci: aynı anahtar iki göndericiye verilemez.</summary>
    public DateTime? ClaimedAt { get; set; }
}

/// <summary>Bir mesajın üstverisi. İçerik <see cref="E2eeEnvelope"/> kayıtlarında, her hedef cihaza ayrı şifreli durur.</summary>
public class E2eeMessage
{
    public long Id { get; set; }
    public Guid SenderId { get; set; }
    public User Sender { get; set; } = null!;
    public Guid SenderDeviceId { get; set; }
    public Guid RecipientId { get; set; }
    public User Recipient { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
    public List<E2eeEnvelope> Envelopes { get; set; } = [];
}

/// <summary>Mesajın tek bir hedef cihaz için şifreli hâli (Olm: 0 = ön anahtar mesajı, 1 = normal mesaj).</summary>
public class E2eeEnvelope
{
    public long Id { get; set; }
    public long MessageId { get; set; }
    public E2eeMessage Message { get; set; } = null!;
    public Guid TargetDeviceId { get; set; }
    public int Type { get; set; }
    public required string Ciphertext { get; set; }
}
