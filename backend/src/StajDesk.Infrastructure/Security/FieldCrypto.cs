using System.Security.Cryptography;
using System.Text;

namespace StajDesk.Infrastructure.Security;

/// <summary>
/// Alan düzeyinde şifreleme (AES-256-GCM). Depolama biçimi: <c>enc:v{sürüm}:{base64url(nonce‖şifreli‖etiket)}</c>.
///
/// <list type="bullet">
/// <item>Ana anahtarlar (KEK) uygulama kodunda ya da veritabanında değil, ortam gizli değerlerinde tutulur (<c>Encryption:Keys:{sürüm}</c>).</item>
/// <item>Her alan için ayrı veri anahtarı HKDF-SHA256 ile ana anahtardan türetilir (bağlam: "Varlık.Alan"); bir alanın anahtarı diğerinin yerine kullanılamaz.</item>
/// <item>Her değer için rastgele 12 baytlık nonce; GCM etiketi bütünlüğü doğrular, kurcalanan değer çözülmez. Bağlam ve sürüm AAD olarak bağlanır.</item>
/// <item>Anahtar döndürme: yeni sürüm eklenir ve <c>CurrentVersion</c> yükseltilir; eski sürümle şifreli veri okunmaya devam eder, <see cref="NeedsRotation"/> ile yeniden şifrelenir.</item>
/// <item>Blind index: şifreli alanda eşitlik araması gerekirse <see cref="BlindIndex"/> (HMAC-SHA256) ayrı sütunda saklanır; ayrı türetilmiş anahtar kullanır.</item>
/// </list>
/// Not: Bu bir uygulama katmanı şifrelemesidir; veritabanı yöneticisi ya da yedek sızıntısına karşı korur, uygulama sunucusunun ele geçirilmesine karşı korumaz.
/// </summary>
public sealed class FieldCrypto
{
    public const string Prefix = "enc:v";
    private const int NonceSize = 12, TagSize = 16, KeySize = 32;

    private readonly Dictionary<int, byte[]> keys;
    public int CurrentVersion { get; }

    public FieldCrypto(IReadOnlyDictionary<int, byte[]> masterKeys, int currentVersion)
    {
        if (masterKeys.Count == 0) throw new InvalidOperationException("Şifreleme anahtarı tanımlı değil (Encryption:Keys).");
        foreach (var (v, k) in masterKeys)
            if (k.Length != KeySize) throw new InvalidOperationException($"Şifreleme anahtarı v{v} tam 32 bayt (base64) olmalıdır.");
        if (!masterKeys.ContainsKey(currentVersion)) throw new InvalidOperationException($"Encryption:CurrentVersion={currentVersion} için anahtar yok.");
        keys = masterKeys.ToDictionary(p => p.Key, p => p.Value);
        CurrentVersion = currentVersion;
    }

    /// <summary>Yapılandırma değerlerinden kurar: <paramref name="base64Keys"/> sürüm → base64 anahtar.</summary>
    public static FieldCrypto FromConfig(IReadOnlyDictionary<string, string?> base64Keys, int currentVersion)
    {
        var parsed = new Dictionary<int, byte[]>();
        foreach (var (name, value) in base64Keys)
        {
            if (!int.TryParse(name, out var v) || v <= 0) throw new InvalidOperationException($"Encryption:Keys:{name} geçersiz sürüm.");
            if (string.IsNullOrWhiteSpace(value)) continue;
            try { parsed[v] = Convert.FromBase64String(value.Trim().Replace('-', '+').Replace('_', '/').PadRight((value.Trim().Length + 3) / 4 * 4, '=')); }
            catch (FormatException) { throw new InvalidOperationException($"Encryption:Keys:{name} geçerli base64 değil."); }
        }
        return new FieldCrypto(parsed, currentVersion);
    }

    public static bool IsEncrypted(string? s) => s is not null && s.StartsWith(Prefix, StringComparison.Ordinal);

    public string Encrypt(string plaintext, string context)
    {
        var key = DeriveKey(CurrentVersion, "field/" + context);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var data = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[data.Length];
        var tag = new byte[TagSize];
        using (var gcm = new AesGcm(key, TagSize)) gcm.Encrypt(nonce, data, cipher, tag, Aad(context, CurrentVersion));
        var blob = new byte[NonceSize + cipher.Length + TagSize];
        nonce.CopyTo(blob, 0);
        cipher.CopyTo(blob, NonceSize);
        tag.CopyTo(blob, NonceSize + cipher.Length);
        return $"{Prefix}{CurrentVersion}:{ToB64U(blob)}";
    }

    /// <summary>Şifreli değeri çözer. Şifreli değilse (eski, henüz şifrelenmemiş kayıt) olduğu gibi döner.</summary>
    public string Decrypt(string stored, string context)
    {
        if (!IsEncrypted(stored)) return stored;
        var (version, blob) = Parse(stored);
        if (!keys.ContainsKey(version)) throw new CryptographicException($"v{version} şifreleme anahtarı yapılandırmada yok; veri çözülemez.");
        if (blob.Length < NonceSize + TagSize) throw new CryptographicException("Şifreli değer bozuk.");
        var key = DeriveKey(version, "field/" + context);
        var cipher = blob.AsSpan(NonceSize, blob.Length - NonceSize - TagSize);
        var plain = new byte[cipher.Length];
        using var gcm = new AesGcm(key, TagSize);
        gcm.Decrypt(blob.AsSpan(0, NonceSize), cipher, blob.AsSpan(blob.Length - TagSize), plain, Aad(context, version));
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Düz ya da eski sürümle şifreli değerin yeniden şifrelenmesi gerekir mi?</summary>
    public bool NeedsRotation(string? stored) => stored is not null && (!IsEncrypted(stored) || Parse(stored).Version != CurrentVersion);

    /// <summary>Eşitlik araması için deterministik, anahtarlı özet (küçük harfe ve boşluksuza normalize edilir). Şifreli alanın yanında ayrı sütunda saklanır.</summary>
    public string BlindIndex(string value, string context)
    {
        var key = DeriveKey(CurrentVersion, "blind/" + context);
        var mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant()));
        return $"v{CurrentVersion}:{Convert.ToHexString(mac).ToLowerInvariant()}";
    }

    /// <summary>
    /// Yapılandırılmış tüm anahtar sürümleri için <see cref="BlindIndex"/> değerleri. Anahtar döndürüldükten sonra eski sürümle
    /// yazılmış kayıtlar da aramada bulunsun diye kullanılır.
    /// </summary>
    public IEnumerable<string> BlindIndexAllVersions(string value, string context) =>
        keys.Keys.OrderBy(v => v).Select(v =>
        {
            var key = DeriveKey(v, "blind/" + context);
            return $"v{v}:{Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant()))).ToLowerInvariant()}";
        });

    private byte[] DeriveKey(int version, string info) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, keys[version], KeySize, salt: Encoding.UTF8.GetBytes("stajdesk-field-encryption"), info: Encoding.UTF8.GetBytes(info));

    private static byte[] Aad(string context, int version) => Encoding.UTF8.GetBytes($"{context}|v{version}");

    private static (int Version, byte[] Blob) Parse(string stored)
    {
        var rest = stored[Prefix.Length..];
        var i = rest.IndexOf(':');
        if (i <= 0 || !int.TryParse(rest.AsSpan(0, i), out var v)) throw new CryptographicException("Şifreli değer biçimi geçersiz.");
        return (v, FromB64U(rest[(i + 1)..]));
    }

    private static string ToB64U(byte[] b) => Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    private static byte[] FromB64U(string s) => Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/').PadRight((s.Length + 3) / 4 * 4, '='));
}

/// <summary>
/// EF Core model önbelleklendiği için dönüştürücüler bağlam örneğine değil bu süreç genelindeki tek örneğe bakar.
/// Uygulama başlangıcında <see cref="Configure"/> çağrılır; çağrılmadan şifreli alan okunur/yazılırsa açık bir hata verilir (sessizce düz yazılmaz).
/// </summary>
public static class FieldCryptoProvider
{
    private static volatile FieldCrypto? current;
    public static FieldCrypto Current => current ?? throw new InvalidOperationException("Alan şifreleme yapılandırılmadı (Encryption:Keys). Gizli değerleri kurmak için: node scripts/setup-secrets.mjs");
    public static void Configure(FieldCrypto crypto) => current = crypto;
}
