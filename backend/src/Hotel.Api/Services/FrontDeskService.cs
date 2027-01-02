using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class RoomMapItem
{
    public long RoomId { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public string RoomTierName { get; set; } = "";
    public string Label { get; set; } = "";
    public string CleaningStatus { get; set; } = "";
    public string Condition { get; set; } = "";
    public long? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public string? CustomerName { get; set; }
    public DateOnly? EndDate { get; set; }
}

public class FloorMap
{
    public int Floor { get; set; }
    public List<RoomMapItem> Rooms { get; set; } = new List<RoomMapItem>();
}

public class DeskBooking
{
    public long BookingId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string RoomTierName { get; set; } = "";
    public int Quantity { get; set; }
    public List<string> RoomNumbers { get; set; } = new List<string>();
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsRoomPaid { get; set; }
    public decimal RemainingAmount { get; set; }
    public bool IsOverdue { get; set; }
    public DateTime? HoldUntil { get; set; }
}

public class TodayBoard
{
    public DateOnly Today { get; set; }
    public List<DeskBooking> Arrivals { get; set; } = new List<DeskBooking>();
    public List<DeskBooking> Staying { get; set; } = new List<DeskBooking>();
    public List<DeskBooking> Departures { get; set; } = new List<DeskBooking>();
    public List<DeskBooking> Settling { get; set; } = new List<DeskBooking>();
}

public class FrontDeskService(HotelDbContext db)
{
    private const int GraceMinutes = 15;

    public async Task<List<FloorMap>> GetRoomMapAsync()
    {
        List<Room> rooms = await db.Room
            .Include(x => x.RoomTier)
            .Where(x => x.IsActive)
            .OrderBy(x => x.RoomNumber)
            .ToListAsync();
        List<RoomStay> openStays = await db.RoomStay
            .Include(x => x.Booking)
            .Where(x => x.LeftAt == null)
            .ToListAsync();

        List<FloorMap> floors = new List<FloorMap>();
        foreach (Room room in rooms)
        {
            Booking? booking = openStays.FirstOrDefault(x => x.RoomId == room.Id)?.Booking;

            RoomMapItem item = new RoomMapItem();
            item.RoomId = room.Id;
            item.RoomNumber = room.RoomNumber;
            item.Floor = room.Floor;
            item.RoomTierName = room.RoomTier!.Name;
            item.CleaningStatus = room.CleaningStatus;
            item.Condition = room.Condition;
            item.Label = GetLabel(room, booking);
            item.BookingId = booking?.Id;
            item.BookingCode = booking?.Code;
            item.CustomerName = booking?.ContactName;
            item.EndDate = booking?.EndDate;

            FloorMap? floor = floors.FirstOrDefault(x => x.Floor == room.Floor);
            if (floor == null)
            {
                floor = new FloorMap();
                floor.Floor = room.Floor;
                floors.Add(floor);
            }

            floor.Rooms.Add(item);
        }

        return floors.OrderBy(x => x.Floor).ToList();
    }

    public async Task<TodayBoard> GetTodayAsync()
    {
        DateOnly today = StayRuleService.GetToday();
        DateTime now = DateTime.UtcNow;

        List<Booking> bookings = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .Where(x =>
                x.Status == BookingStatus.CheckedIn ||
                x.Status == BookingStatus.AwaitingSettlement ||
                (x.Status == BookingStatus.Confirmed && x.StartDate <= today && (x.HoldUntil == null || x.HoldUntil > now)))
            .ToListAsync();
        List<RoomStay> openStays = await db.RoomStay
            .Include(x => x.Room)
            .Where(x => x.LeftAt == null)
            .ToListAsync();

        TodayBoard board = new TodayBoard();
        board.Today = today;
        foreach (Booking booking in bookings.OrderBy(x => x.EndDate).ThenBy(x => x.Id))
        {
            DeskBooking item = CreateItem(booking, openStays);
            switch (booking.Status)
            {
                case BookingStatus.Confirmed:
                    board.Arrivals.Add(item);
                    break;
                case BookingStatus.AwaitingSettlement:
                    board.Settling.Add(item);
                    break;
                default:
                    board.Staying.Add(item);
                    if (booking.EndDate <= today)
                    {
                        board.Departures.Add(item);
                    }

                    break;
            }
        }

        return board;
    }

    private static DeskBooking CreateItem(Booking booking, List<RoomStay> openStays)
    {
        DeskBooking item = new DeskBooking();
        item.BookingId = booking.Id;
        item.Code = booking.Code;
        item.CustomerName = booking.ContactName;
        item.CustomerPhone = booking.ContactPhone;
        item.RoomTierName = booking.Items[0].RoomTierName;
        item.Quantity = booking.Items[0].Quantity;
        item.StartDate = booking.StartDate;
        item.EndDate = booking.EndDate;
        item.IsRoomPaid = BookingCalculator.IsRoomPaid(booking);
        item.RemainingAmount = BookingCalculator.GetRemainingAmount(booking);
        item.IsOverdue = booking.Status == BookingStatus.CheckedIn && IsOverdue(booking);
        item.RoomNumbers = openStays
            .Where(x => x.BookingId == booking.Id)
            .Select(x => x.Room!.RoomNumber)
            .Order()
            .ToList();

        if (booking.HoldUntil != null)
        {
            item.HoldUntil = DateTime.SpecifyKind(booking.HoldUntil.Value, DateTimeKind.Utc);
        }

        return item;
    }

    private static string GetLabel(Room room, Booking? booking)
    {
        if (booking != null)
        {
            return IsOverdue(booking) ? "Overdue" : "Occupied";
        }

        if (room.Condition != "Normal")
        {
            return room.Condition;
        }

        return room.CleaningStatus == "Clean" ? "Ready" : room.CleaningStatus;
    }

    private static bool IsOverdue(Booking booking)
    {
        DateTime checkOutTime = BookingCalculator.GetCheckInTime(booking.EndDate, booking.CheckOutHour);
        return DateTime.UtcNow > checkOutTime.AddMinutes(GraceMinutes);
    }
}
