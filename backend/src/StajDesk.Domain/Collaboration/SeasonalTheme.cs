namespace StajDesk.Domain;

/// <summary>Yönetimden açılıp kapatılan dönemsel görünüm (ör. yılbaşı). Kayıt yoksa görünüm kapalıdır.</summary>
public class SeasonalTheme : Entity, IAuditable
{
    public const string NewYear = "new-year";

    public required string Key { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Boşsa elle kapatılana kadar sürer.</summary>
    public DateTime? EndsAt { get; set; }

    public bool IsLive(DateTime now) => IsActive && (EndsAt is null || EndsAt > now);
}
