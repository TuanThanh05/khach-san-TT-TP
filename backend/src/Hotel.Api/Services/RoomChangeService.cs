using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class NewRoomChange
{
    public long BookingId { get; set; }
    public long FromRoomId { get; set; }
    public long ToRoomId { get; set; }
    public bool IsRoomIssue { get; set; }
    public string Reason { get; set; } = "";
}

public class RoomChangeService(HotelDbContext db, CheckInService checkInService, AuditService auditService)
{
    public async Task<string?> ChangeAsync(NewRoomChange request, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", request.BookingId);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", Math.Min(request.FromRoomId, request.ToRoomId));
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", Math.Max(request.FromRoomId, request.ToRoomId));

        Booking? booking = await db.Booking.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == request.BookingId);
        if (booking == null)
        {
            return "BOOKING_NOT_FOUND";
        }

        RoomStay? oldStay = await db.RoomStay
            .Include(x => x.Room)
            .FirstOrDefaultAsync(x => x.BookingId == booking.Id && x.RoomId == request.FromRoomId && x.LeftAt == null);
        if (oldStay == null)
        {
            return "ROOM_NOT_IN_USE";
        }

        Room? newRoom = await db.Room.FirstOrDefaultAsync(x => x.Id == request.ToRoomId);
        string? roomError = await checkInService.CheckRoomAsync(newRoom, booking.Items[0].RoomTierId);
        if (roomError != null)
        {
            return roomError;
        }

        DateTime now = DateTime.UtcNow;
        oldStay.LeftAt = now;
        oldStay.LeaveReason = request.Reason;

        RoomStay newStay = new RoomStay();
        newStay.BookingId = booking.Id;
        newStay.RoomId = request.ToRoomId;
        newStay.CheckedInAt = now;
        newStay.CheckedInByName = user.Name;
        db.RoomStay.Add(newStay);

        Room oldRoom = oldStay.Room!;
        oldRoom.CleaningStatus = "Dirty";
        if (request.IsRoomIssue)
        {
            ReportIssue(oldRoom, request.Reason, user, now);
        }

        await db.SaveChangesAsync();

        AuditLog log = new AuditLog();
        log.Category = "Booking";
        log.Action = "ChangeRoom";
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.Reason = request.Reason;
        log.OldValues = JsonSerializer.Serialize(new { booking.Code, oldRoom.RoomNumber });
        log.NewValues = JsonSerializer.Serialize(new { booking.Code, newRoom!.RoomNumber, request.IsRoomIssue });
        await auditService.LogAsync(log);

        await transaction.CommitAsync();
        return null;
    }

    private void ReportIssue(Room room, string reason, CurrentUser user, DateTime now)
    {
        RoomConditionLog log = new RoomConditionLog();
        log.RoomId = room.Id;
        log.Action = "ChangeRoom";
        log.IsFromHousekeeper = false;
        log.Reason = reason;
        log.OldCondition = room.Condition;
        log.NewCondition = "HasIssue";
        log.UserId = user.Id;
        log.UserName = user.Name;
        log.CreatedAt = now;
        db.RoomConditionLog.Add(log);

        room.Condition = "HasIssue";
    }
}
