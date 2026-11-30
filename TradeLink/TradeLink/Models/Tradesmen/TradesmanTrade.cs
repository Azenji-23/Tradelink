namespace TradeLink.Models;

// join table for "other trades" (many-to-many)
// the key is TradesmanProfileId + TradeId together, set in AppDbContext
public class TradesmanTrade
{
    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public int TradeId { get; set; }
    public Trade? Trade { get; set; }
}
