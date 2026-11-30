using Microsoft.EntityFrameworkCore;

namespace TradeLink.Models;

public class Service
{
    public int Id { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public string Name { get; set; } = "";
    public string Description { get; set; } = "";

    [Precision(10, 2)]
    public decimal? StartingPrice { get; set; }    // optional
    public RateType? RateType { get; set; }        // optional
}
