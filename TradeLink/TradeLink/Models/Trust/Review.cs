namespace TradeLink.Models;

// one review per job (unique index in AppDbContext)
// rating must be 1 to 5 (check constraint in AppDbContext)
public class Review
{
    public int Id { get; set; }

    public int JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public int CustomerId { get; set; }
    public User? Customer { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string? TradesmanReply { get; set; }
    public DateTime? RepliedAt { get; set; }
}
