namespace TradeLink.Models;

// optional table (FR-010, Should). Max 20 per tradesman, check in the controller
public class PortfolioPhoto
{
    public int Id { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public string FilePath { get; set; } = "";     // path to the file, not the image itself
    public string? Caption { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
