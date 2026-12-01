namespace TradeLink.Models;

// one row for every admin action (verify, cancel a job, resolve a report...)
public class AuditLog
{
    public int Id { get; set; }

    public int AdminId { get; set; }
    public User? Admin { get; set; }

    public string Action { get; set; } = "";       // example: "Cancelled job"
    public string TargetType { get; set; } = "";   // example: "JobRequest"
    public int TargetId { get; set; }
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
