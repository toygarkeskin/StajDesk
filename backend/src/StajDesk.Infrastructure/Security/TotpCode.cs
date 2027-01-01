using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace StajDesk.Infrastructure.Security;

/// <summary>RFC 6238 zaman tabanlı tek kullanımlık kod: HMAC-SHA1, 30 saniye, 6 hane (doğrulama uygulamalarının ortak varsayılanı).</summary>
public static class TotpCode
{
    public const int Digits = 6, StepSeconds = 30, SecretBytes = 20;
    /// <summary>Telefon saati sapmasına karşı kabul edilen komşu adım sayısı (önceki ve sonraki 30 saniye).</summary>
    public const int Drift = 1;
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string NewSecret() => ToBase32(RandomNumberGenerator.GetBytes(SecretBytes));

    public static long StepAt(DateTime utc) => new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeSeconds() / StepSeconds;

    public static string Compute(string base32Secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> mac = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(FromBase32(base32Secret), counter, mac); // RFC 6238 varsayılanı; HMAC içinde SHA-1 çakışma zayıflığından etkilenmez
        var offset = mac[^1] & 0x0F;
        var value = BinaryPrimitives.ReadInt32BigEndian(mac[offset..]) & 0x7FFFFFFF;
        return (value % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Kodun ait olduğu adımı döner; <paramref name="lastUsedStep"/> ve öncesi (tekrar oynatma) kabul edilmez. Uymuyorsa null.</summary>
    public static long? Match(string base32Secret, string code, DateTime utcNow, long lastUsedStep)
    {
        var given = Encoding.UTF8.GetBytes(code);
        var now = StepAt(utcNow);
        long? match = null;
        for (var step = now - Drift; step <= now + Drift; step++)
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Compute(base32Secret, step)), given) && step > lastUsedStep) match ??= step;
        return match;
    }

    public static string ToBase32(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5) { sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
            buffer &= (1 << bits) - 1;
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    public static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>(text.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (var c in text)
        {
            var v = Alphabet.IndexOf(c);
            if (v < 0) throw new FormatException("Geçersiz base32 değeri.");
            buffer = (buffer << 5) | v;
            bits += 5;
            if (bits < 8) continue;
            bytes.Add((byte)(buffer >> (bits - 8)));
            bits -= 8;
            buffer &= (1 << bits) - 1;
        }
        return [.. bytes];
    }
}
