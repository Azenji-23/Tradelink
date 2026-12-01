namespace TradeLink.Models;

public class Report
{
    public int Id { get; set; }

    public int ReporterId { get; set; }
    public User? Reporter { get; set; }

    // exactly ONE of these three should be filled in, check in the controller
    public int? ReportedUserId { get; set; }
    public User? ReportedUser { get; set; }

    public int? ReportedMessageId { get; set; }
    public Message? ReportedMessage { get; set; }

    public int? ReportedReviewId { get; set; }
    public Review? ReportedReview { get; set; }

    public string Reason { get; set; } = "";
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public string? AdminNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
