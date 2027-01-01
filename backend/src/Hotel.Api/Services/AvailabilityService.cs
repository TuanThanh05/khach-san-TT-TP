using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class RoomAvailability
{
    public Dictionary<long, int> TotalRooms { get; } = new Dictionary<long, int>();
    public Dictionary<(long TierId, DateOnly Date), int> BookedRooms { get; } = new Dictionary<(long TierId, DateOnly Date), int>();

    public int CountFreeRooms(long tierId, DateOnly startDate, int nights)
    {
        int total = TotalRooms.GetValueOrDefault(tierId);
        int lowest = total;

        for (int i = 0; i < nights; i++)
        {
            int booked = BookedRooms.GetValueOrDefault((tierId, startDate.AddDays(i)));
            int free = total - booked;
            if (free < lowest)
            {
                lowest = free;
            }
        }

        return Math.Max(lowest, 0);
    }
}

public class AvailabilityService(HotelDbContext db)
{
    public async Task<RoomAvailability> LoadAsync(DateOnly from, DateOnly to)
    {
        RoomAvailability availability = new RoomAvailability();

        List<Room> rooms = await db.Room
            .Where(x => x.IsActive && x.Condition != "Maintenance")
            .ToListAsync();
        foreach (Room room in rooms)
        {
            int count = availability.TotalRooms.GetValueOrDefault(room.RoomTierId);
            availability.TotalRooms[room.RoomTierId] = count + 1;
        }

        DateTime now = DateTime.UtcNow;
        List<BookingItem> items = await db.BookingItem
            .Include(x => x.Booking)
            .Where(x => x.Booking!.StartDate < to && x.Booking.EndDate > from)
            .Where(x =>
                (x.Booking!.Status == BookingStatus.Confirmed && (x.Booking.HoldUntil == null || x.Booking.HoldUntil > now)) ||
                x.Booking.Status == BookingStatus.CheckedIn ||
                (x.Booking.Status == BookingStatus.PendingPayment && x.Booking.HoldUntil > now))
            .ToListAsync();

        foreach (BookingItem item in items)
        {
            for (DateOnly date = item.Booking!.StartDate; date < item.Booking.EndDate; date = date.AddDays(1))
            {
                int booked = availability.BookedRooms.GetValueOrDefault((item.RoomTierId, date));
                availability.BookedRooms[(item.RoomTierId, date)] = booked + item.Quantity;
            }
        }

        return availability;
    }
}
