using Microsoft.EntityFrameworkCore;

namespace TradeLink.Models;

// optional table: if the first tradesman to accept simply wins,
// these columns can move onto JobRequest instead
public class Quote
{
    public int Id { get; set; }

    public int JobRequestId { get; set; }
    public JobRequest? JobRequest { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    [Precision(10, 2)]
    public decimal PriceMin { get; set; }
    [Precision(10, 2)]
    public decimal? PriceMax { get; set; }         // null = fixed price

    public string ScopeOfWork { get; set; } = "";
    public DateTime ProposedDateTime { get; set; }
    public DateTime ValidUntil { get; set; }

    public QuoteStatus Status { get; set; } = QuoteStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
