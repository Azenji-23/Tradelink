namespace TradeLink.Models;

// only used for direct requests (sent to chosen tradesmen)
// the key is JobRequestId + TradesmanProfileId together, set in AppDbContext
public class JobRequestRecipient
{
    public int JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public RecipientResponse Response { get; set; } = RecipientResponse.Pending;
    public DateTime? RespondedAt { get; set; }
}
