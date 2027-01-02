using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class CleaningTask
{
    public long RoomId { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public string RoomTierName { get; set; } = "";
    public string CleaningStatus { get; set; } = "";
    public string Condition { get; set; } = "";
    public bool IsUrgent { get; set; }
    public string? CleaningByName { get; set; }
    public DateTime? CleaningUpdatedAt { get; set; }
}

public class HousekeepingService(HotelDbContext db, AuditService auditService)
{
    private const string Dirty = "Dirty";
    private const string Cleaning = "Cleaning";
    private const string Clean = "Clean";

    public async Task<List<CleaningTask>> GetTasksAsync()
    {
        List<Room> rooms = await db.Room
            .Include(x => x.RoomTier)
            .Where(x => x.IsActive && x.Condition != "Maintenance")
            .ToListAsync();
        List<RoomStay> openStays = await db.RoomStay.Where(x => x.LeftAt == null).ToListAsync();
        Dictionary<long, int> arrivals = await CountArrivalsAsync();

        List<CleaningTask> tasks = new List<CleaningTask>();
        foreach (Room room in rooms)
        {
            if (room.CleaningStatus == Clean)
            {
                continue;
            }

            int readyRooms = rooms.Count(x =>
                x.RoomTierId == room.RoomTierId &&
                x.CleaningStatus == Clean &&
                x.Condition == "Normal" &&
                openStays.Any(s => s.RoomId == x.Id) == false);

            CleaningTask task = new CleaningTask();
            task.RoomId = room.Id;
            task.RoomNumber = room.RoomNumber;
            task.Floor = room.Floor;
            task.RoomTierName = room.RoomTier!.Name;
            task.CleaningStatus = room.CleaningStatus;
            task.Condition = room.Condition;
            task.IsUrgent = arrivals.GetValueOrDefault(room.RoomTierId) > readyRooms;
            if (room.CleaningStatus == Cleaning && room.CleaningUpdatedAt != null)
            {
                task.CleaningByName = room.CleaningByName;
                task.CleaningUpdatedAt = DateTime.SpecifyKind(room.CleaningUpdatedAt.Value, DateTimeKind.Utc);
            }

            tasks.Add(task);
        }

        return tasks
            .OrderByDescending(x => x.IsUrgent)
            .ThenBy(x => x.RoomNumber)
            .ToList();
    }

    public async Task<string?> UpdateStatusAsync(long roomId, string newStatus, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", roomId);

        Room? room = await db.Room.FirstOrDefaultAsync(x => x.Id == roomId);
        if (room == null)
        {
            return "ROOM_NOT_FOUND";
        }

        if (room.Condition == "Maintenance")
        {
            return "ROOM_IN_MAINTENANCE";
        }

        bool isOccupied = await db.RoomStay.AnyAsync(x => x.RoomId == roomId && x.LeftAt == null);
        if (isOccupied)
        {
            return "ROOM_OCCUPIED";
        }

        string oldStatus = room.CleaningStatus;
        if (CanChange(oldStatus, newStatus) == false)
        {
            return "INVALID_CLEANING_STATUS";
        }

        room.CleaningStatus = newStatus;
        room.CleaningByName = user.Name;
        room.CleaningUpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        AuditLog log = new AuditLog();
        log.Category = "Room";
        log.Action = "UpdateCleaning";
        log.EntityName = "Room";
        log.EntityId = roomId.ToString();
        log.OldValues = JsonSerializer.Serialize(new { room.RoomNumber, CleaningStatus = oldStatus });
        log.NewValues = JsonSerializer.Serialize(new { room.RoomNumber, CleaningStatus = newStatus });
        await auditService.LogAsync(log);

        await transaction.CommitAsync();
        return null;
    }

    private static bool CanChange(string oldStatus, string newStatus)
    {
        switch (oldStatus)
        {
            case Dirty:
                return newStatus == Cleaning;
            case Cleaning:
                return newStatus == Clean || newStatus == Dirty;
            default:
                return newStatus == Dirty;
        }
    }

    private async Task<Dictionary<long, int>> CountArrivalsAsync()
    {
        DateOnly today = StayRuleService.GetToday();
        DateTime now = DateTime.UtcNow;
        List<BookingItem> items = await db.BookingItem
            .Include(x => x.Booking)
            .Where(x =>
                x.Booking!.StartDate <= today &&
                x.Booking.Status == BookingStatus.Confirmed &&
                (x.Booking.HoldUntil == null || x.Booking.HoldUntil > now))
            .ToListAsync();

        Dictionary<long, int> arrivals = new Dictionary<long, int>();
        foreach (BookingItem item in items)
        {
            arrivals[item.RoomTierId] = arrivals.GetValueOrDefault(item.RoomTierId) + item.Quantity;
        }

        return arrivals;
    }
}
