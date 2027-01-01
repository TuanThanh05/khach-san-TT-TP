using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class StayRuleService(SettingService settingService)
{
    public async Task<string?> CheckAsync(DateOnly startDate, int nights, int quantity)
    {
        Setting setting = await settingService.GetAsync();
        ManagerSetting managerSetting = await settingService.GetManagerAsync();
        DateOnly today = GetToday();

        if (setting.IsBookingOpen == false)
        {
            return "BOOKING_CLOSED";
        }

        if (startDate < today || startDate > today.AddDays(managerSetting.MaxAdvanceDays))
        {
            return "INVALID_START_DATE";
        }

        if (nights < 1 || nights > setting.MaxNights)
        {
            return "TOO_MANY_NIGHTS";
        }

        if (quantity < 1 || quantity > setting.MaxRooms)
        {
            return "TOO_MANY_ROOMS";
        }

        return null;
    }

    public static DateOnly GetToday()
    {
        return DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    }
}
