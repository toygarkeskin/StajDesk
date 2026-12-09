namespace StajDesk.Domain;

/// <summary>Bir kişinin bir takdiri beğenmesi; kişi başına en fazla bir kayıt (sayaç şişirilemez).</summary>
public class AchievementLike
{
    public int AchievementId { get; set; }
    public Achievement Achievement { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
