using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class StayOption
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int AvailableRooms { get; set; }
    public decimal TotalPrice { get; set; }
    public bool IsCheapest { get; set; }
}

public class OtherTier
{
    public long RoomTierId { get; set; }
    public string Name { get; set; } = "";
    public int AvailableRooms { get; set; }
    public decimal TotalPrice { get; set; }
}

public class RoomSearchItem
{
    public long RoomTierId { get; set; }
    public string Name { get; set; } = "";
    public int Capacity { get; set; }
    public string BedType { get; set; } = "";
    public decimal Area { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsAvailable { get; set; }
    public int AvailableRooms { get; set; }
    public decimal TotalPrice { get; set; }
    public List<NightPrice> Nights { get; set; } = new List<NightPrice>();
    public List<StayOption> OtherDates { get; set; } = new List<StayOption>();
    public List<OtherTier> OtherTiers { get; set; } = new List<OtherTier>();
}

public class TierDateSuggestion
{
    public long RoomTierId { get; set; }
    public string Name { get; set; } = "";
    public List<StayOption> Options { get; set; } = new List<StayOption>();
}

public class RoomSearchService(AvailabilityService availabilityService, PriceService priceService)
{
    private const int MaxShiftDays = 3;
    private const int MaxDateOptions = 5;

    public async Task<List<RoomSearchItem>> SearchAsync(
        List<RoomTier> tiers, List<long> selectedIds, DateOnly startDate, int nights, DateOnly today, DateOnly lastStartDate)
    {
        DateOnly from = startDate.AddDays(-MaxShiftDays);
        DateOnly to = startDate.AddDays(MaxShiftDays + nights);
        RoomAvailability availability = await availabilityService.LoadAsync(from, to);

        List<RoomSearchItem> allItems = new List<RoomSearchItem>();
        foreach (RoomTier tier in tiers)
        {
            List<NightPrice> prices = await priceService.GetNightPricesAsync(tier, from, to);
            RoomSearchItem item = CreateItem(tier, prices, availability, startDate, nights);

            if (item.IsAvailable == false)
            {
                item.OtherDates = FindNearDates(tier.Id, prices, availability, startDate, nights, today, lastStartDate);
            }

            allItems.Add(item);
        }

        List<RoomSearchItem> result = ChooseItems(allItems, selectedIds);
        foreach (RoomSearchItem item in result)
        {
            if (item.IsAvailable == false)
            {
                item.OtherTiers = FindOtherTiers(item, allItems, selectedIds);
            }
        }

        return result
            .OrderByDescending(x => x.IsAvailable)
            .ThenBy(x => x.TotalPrice)
            .ThenBy(x => x.Name)
            .ToList();
    }

    public async Task<List<TierDateSuggestion>> FindDatesAsync(
        List<RoomTier> selectedTiers, int nights, DateOnly today, DateOnly lastStartDate)
    {
        DateOnly to = lastStartDate.AddDays(nights);
        RoomAvailability availability = await availabilityService.LoadAsync(today, to);

        List<TierDateSuggestion> result = new List<TierDateSuggestion>();
        foreach (RoomTier tier in selectedTiers)
        {
            List<NightPrice> prices = await priceService.GetNightPricesAsync(tier, today, to);

            TierDateSuggestion suggestion = new TierDateSuggestion();
            suggestion.RoomTierId = tier.Id;
            suggestion.Name = tier.Name;

            DateOnly date = today;
            while (date <= lastStartDate && suggestion.Options.Count < MaxDateOptions)
            {
                StayOption option = CreateOption(tier.Id, prices, availability, date, nights);
                if (option.AvailableRooms > 0)
                {
                    suggestion.Options.Add(option);
                }

                date = date.AddDays(1);
            }

            StayOption? cheapest = suggestion.Options.OrderBy(x => x.TotalPrice).ThenBy(x => x.StartDate).FirstOrDefault();
            if (cheapest != null)
            {
                cheapest.IsCheapest = true;
            }

            result.Add(suggestion);
        }

        return result;
    }

    private static List<RoomSearchItem> ChooseItems(List<RoomSearchItem> allItems, List<long> selectedIds)
    {
        if (selectedIds.Count > 0)
        {
            return allItems.Where(x => selectedIds.Contains(x.RoomTierId)).ToList();
        }

        List<RoomSearchItem> availableItems = allItems.Where(x => x.IsAvailable).ToList();
        if (availableItems.Count > 0)
        {
            return availableItems;
        }

        return allItems;
    }

    private static List<StayOption> FindNearDates(
        long tierId, List<NightPrice> prices, RoomAvailability availability, DateOnly startDate, int nights, DateOnly today, DateOnly lastStartDate)
    {
        List<StayOption> options = new List<StayOption>();
        for (int shift = 1; shift <= MaxShiftDays; shift++)
        {
            DateOnly[] dates = [startDate.AddDays(-shift), startDate.AddDays(shift)];
            foreach (DateOnly date in dates)
            {
                if (date < today || date > lastStartDate)
                {
                    continue;
                }

                StayOption option = CreateOption(tierId, prices, availability, date, nights);
                if (option.AvailableRooms > 0)
                {
                    options.Add(option);
                }
            }
        }

        return options;
    }

    private static List<OtherTier> FindOtherTiers(RoomSearchItem soldOutItem, List<RoomSearchItem> allItems, List<long> selectedIds)
    {
        List<RoomSearchItem> others = allItems
            .Where(x => x.IsAvailable && selectedIds.Contains(x.RoomTierId) == false)
            .OrderBy(x => Math.Abs(x.TotalPrice - soldOutItem.TotalPrice))
            .ThenBy(x => x.TotalPrice)
            .Take(3)
            .ToList();

        List<OtherTier> result = new List<OtherTier>();
        foreach (RoomSearchItem item in others)
        {
            OtherTier other = new OtherTier();
            other.RoomTierId = item.RoomTierId;
            other.Name = item.Name;
            other.AvailableRooms = item.AvailableRooms;
            other.TotalPrice = item.TotalPrice;
            result.Add(other);
        }

        return result;
    }

    private static RoomSearchItem CreateItem(
        RoomTier tier, List<NightPrice> prices, RoomAvailability availability, DateOnly startDate, int nights)
    {
        RoomSearchItem item = new RoomSearchItem();
        item.RoomTierId = tier.Id;
        item.Name = tier.Name;
        item.Capacity = tier.Capacity;
        item.BedType = tier.BedType;
        item.Area = tier.Area;
        item.ImageUrl = tier.Images.OrderBy(x => x.SortOrder).FirstOrDefault()?.Url;
        item.AvailableRooms = availability.CountFreeRooms(tier.Id, startDate, nights);
        item.IsAvailable = item.AvailableRooms > 0;
        item.Nights = GetStayNights(prices, startDate, nights);
        item.TotalPrice = item.Nights.Sum(x => x.Price);
        return item;
    }

    private static StayOption CreateOption(
        long tierId, List<NightPrice> prices, RoomAvailability availability, DateOnly startDate, int nights)
    {
        StayOption option = new StayOption();
        option.StartDate = startDate;
        option.EndDate = startDate.AddDays(nights);
        option.AvailableRooms = availability.CountFreeRooms(tierId, startDate, nights);
        option.TotalPrice = GetStayNights(prices, startDate, nights).Sum(x => x.Price);
        return option;
    }

    private static List<NightPrice> GetStayNights(List<NightPrice> prices, DateOnly startDate, int nights)
    {
        DateOnly endDate = startDate.AddDays(nights);
        return prices.Where(x => x.Date >= startDate && x.Date < endDate).ToList();
    }
}
