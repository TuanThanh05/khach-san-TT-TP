namespace Hotel.Api.Data;

public class PriceSeason
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsIncrease { get; set; } = true;
    public string Unit { get; set; } = "Percent";
    public decimal Value { get; set; }
    public List<PriceSeasonTier> Tiers { get; set; } = new List<PriceSeasonTier>();
}
