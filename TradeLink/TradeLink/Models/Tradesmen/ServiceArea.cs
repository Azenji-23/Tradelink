namespace TradeLink.Models;

// optional table: if a tradesman only has ONE service area,
// put CityId and TravelRadiusKm on TradesmanProfile instead
public class ServiceArea
{
    public int Id { get; set; }

    public int TradesmanProfileId { get; set; }
    public TradesmanProfile? TradesmanProfile { get; set; }

    public int CityId { get; set; }
    public City? City { get; set; }

    public int? TravelRadiusKm { get; set; }       // optional
}
