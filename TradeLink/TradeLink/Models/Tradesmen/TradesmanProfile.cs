namespace TradeLink.Models;

public class TradesmanProfile
{
    public int Id { get; set; }

    // one profile per tradesman
    public int UserId { get; set; }
    public User? User { get; set; }

    public string DisplayName { get; set; } = "";

    public int MainTradeId { get; set; }
    public Trade? MainTrade { get; set; }

    public string Description { get; set; } = "";
    public int YearsOfExperience { get; set; }
    public string? PhotoPath { get; set; }

    public Availability Availability { get; set; } = Availability.Available;
    public bool IsVerified { get; set; }       // the Verified badge, set by an admin

    public List<TradesmanTrade> OtherTrades { get; set; } = new();
    public List<Service> Services { get; set; } = new();
    public List<ServiceArea> ServiceAreas { get; set; } = new();
    public List<PortfolioPhoto> PortfolioPhotos { get; set; } = new();
}
