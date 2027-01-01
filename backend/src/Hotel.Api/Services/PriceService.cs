using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class NightPrice
{
    public DateOnly Date { get; set; }
    public decimal Price { get; set; }
    public string? SeasonName { get; set; }
}

public class PriceService(HotelDbContext db)
{
    public async Task<List<NightPrice>> GetNightPricesAsync(RoomTier tier, DateOnly from, DateOnly to)
    {
        List<PriceSeason> seasons = await db.PriceSeason
            .Where(x => x.StartDate < to && x.EndDate >= from && x.Tiers.Any(t => t.RoomTierId == tier.Id))
            .ToListAsync();

        List<NightPrice> nights = new List<NightPrice>();
        for (DateOnly date = from; date < to; date = date.AddDays(1))
        {
            PriceSeason? season = seasons.FirstOrDefault(x => x.StartDate <= date && x.EndDate >= date);

            NightPrice night = new NightPrice();
            night.Date = date;
            night.Price = ApplySeason(GetNormalPrice(tier, date), season);
            night.SeasonName = season?.Name;
            nights.Add(night);
        }

        return nights;
    }

    public static decimal GetNormalPrice(RoomTier tier, DateOnly date)
    {
        bool isWeekend = date.DayOfWeek == DayOfWeek.Friday || date.DayOfWeek == DayOfWeek.Saturday;
        return isWeekend ? tier.WeekendPrice : tier.BasePrice;
    }

    public static decimal ApplySeason(decimal price, PriceSeason? season)
    {
        if (season == null)
        {
            return price;
        }

        decimal change = season.Value;
        if (season.Unit == "Percent")
        {
            change = price * season.Value / 100;
        }

        decimal result = season.IsIncrease ? price + change : price - change;
        decimal rounded = Math.Round(result / 1000, MidpointRounding.AwayFromZero) * 1000;
        return Math.Max(rounded, 1000);
    }
}
