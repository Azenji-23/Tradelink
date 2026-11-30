namespace TradeLink.Models;

// optional table (FR-017, Could)
// the key is CustomerId + TradesmanProfileId together, set in AppDbContext
public class Favorite
{
    public int CustomerId { get; set; }
    public User? Customer { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }
}
