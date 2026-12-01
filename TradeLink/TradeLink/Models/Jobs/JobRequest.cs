using Microsoft.EntityFrameworkCore;

namespace TradeLink.Models;

public class JobRequest
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public User? Customer { get; set; }

    public string Title { get; set; } = "";

    public int TradeId { get; set; }
    public Trade? Trade { get; set; }

    public string Description { get; set; } = "";

    // "location" in FR-018, kept as a city only
    public int CityId { get; set; }
    public City? City { get; set; }

    public DateOnly PreferredDate { get; set; }

    [Precision(10, 2)]
    public decimal? BudgetMin { get; set; }        // optional budget range
    [Precision(10, 2)]
    public decimal? BudgetMax { get; set; }

    public bool IsOpenRequest { get; set; }        // false = sent directly to chosen tradesmen
    public JobStatus Status { get; set; } = JobStatus.Open;

    // the tradesman marks it done, then the customer confirms
    // (or the system confirms after 7 days)
    public DateTime? MarkedDoneAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? CancelReason { get; set; }      // required when cancelled
    public int? CancelledByUserId { get; set; }
    public User? CancelledByUser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;   // used for the 14 day auto close
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }        // set when it reaches a final status (12 month history rule)

    public List<JobPhoto> Photos { get; set; } = new();
    public List<JobRequestRecipient> Recipients { get; set; } = new();
    public List<Quote> Quotes { get; set; } = new();
}
