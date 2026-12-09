namespace StajDesk.Domain;

/// <summary>Bir kişinin bir makaleyi "yararlı" bulması; kişi başına en fazla bir kayıt.</summary>
public class KnowledgeVote
{
    public int ArticleId { get; set; }
    public KnowledgeArticle Article { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
