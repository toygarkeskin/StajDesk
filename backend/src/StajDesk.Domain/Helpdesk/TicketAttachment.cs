namespace StajDesk.Domain;

public class TicketAttachment
{
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public Guid FileId { get; set; }
    public StoredFile File { get; set; } = null!;
    /// <summary>İç nota eklenen dosya: talep sahibi görmez ve indiremez.</summary>
    public bool IsInternal { get; set; }
}
