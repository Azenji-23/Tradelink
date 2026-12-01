namespace TradeLink.Models;

public class Conversation
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public User? Customer { get; set; }

    public int TradesmanUserId { get; set; }
    public User? TradesmanUser { get; set; }

    // null = a general inquiry started from the tradesman's profile (FR-028)
    public int? JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Message> Messages { get; set; } = new();
}
