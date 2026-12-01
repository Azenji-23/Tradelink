namespace TradeLink.Models;

// optional table: the FSD says users are "notified" but has no requirement for it
public class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public string Message { get; set; } = "";

    public int? JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
