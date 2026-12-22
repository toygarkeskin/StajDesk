namespace StajDesk.Domain;

public class Notification
{
    public const int MaxTitle = 200, MaxMessage = 1000;

    /// <summary>Metni sütun sınırına sığdırır: uzun ret gerekçesi bildirimi tümden kaybettirmesin (tam metin başvuruda durur).</summary>
    public static string Fit(string text, int max)
    {
        if (text.Length <= max) return text;
        var end = char.IsHighSurrogate(text[max - 2]) ? max - 2 : max - 1; // emoji ortadan bölünmesin
        return text[..end] + "…";
    }

    public long Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public required string Title { get; set; }
    public required string Message { get; set; }
    /// <summary>ticket | approval | success | warning | info | message | account</summary>
    public string Kind { get; set; } = "info";
    /// <summary>Frontend'de tıklanınca gidilecek yol (ör. /tickets/12).</summary>
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public Guid? SourceEventId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
