using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class DeclaredGuest
{
    public string FullName { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentNumber { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsRepresentative { get; set; }
}

public class NewCheckIn
{
    public long BookingId { get; set; }
    public string? CheckInCode { get; set; }
    public string? NoCodeReason { get; set; }
    public string StayReason { get; set; } = "";
    public int PresentCount { get; set; }
    public List<DeclaredGuest> Guests { get; set; } = new List<DeclaredGuest>();
    public List<long> RoomIds { get; set; } = new List<long>();
}

public class CheckInResult
{
    public string? Error { get; set; }
    public string? RoomNumber { get; set; }
    public List<string> RoomNumbers { get; set; } = new List<string>();

    public static CheckInResult Fail(string error)
    {
        CheckInResult result = new CheckInResult();
        result.Error = error;
        return result;
    }
}

public class RoomChoice
{
    public long Id { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public string CleaningStatus { get; set; } = "";
}

public class RoomChoices
{
    public int Quantity { get; set; }
    public List<long> SuggestedRoomIds { get; set; } = new List<long>();
    public List<RoomChoice> ReadyRooms { get; set; } = new List<RoomChoice>();
    public List<RoomChoice> WaitingRooms { get; set; } = new List<RoomChoice>();
}

public class CheckInService(HotelDbContext db, DocumentProtector documentProtector, AuditService auditService)
{
    public const string CitizenId = "CitizenId";
    public const string Passport = "Passport";
    private const int AdultAge = 18;

    public async Task<bool> IsOccupiedAsync(long roomId)
    {
        return await db.RoomStay.AnyAsync(x => x.RoomId == roomId && x.LeftAt == null);
    }

    public async Task<RoomChoices?> GetRoomChoicesAsync(long bookingId)
    {
        Booking? booking = await db.Booking.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == bookingId);
        if (booking == null)
        {
            return null;
        }

        BookingItem item = booking.Items[0];
        List<Room> rooms = await db.Room
            .Where(x => x.RoomTierId == item.RoomTierId && x.IsActive && x.Condition == "Normal")
            .OrderBy(x => x.RoomNumber)
            .ToListAsync();
        List<RoomStay> openStays = await db.RoomStay.Where(x => x.LeftAt == null).ToListAsync();

        RoomChoices choices = new RoomChoices();
        choices.Quantity = item.Quantity;
        foreach (Room room in rooms)
        {
            if (openStays.Any(x => x.RoomId == room.Id))
            {
                continue;
            }

            RoomChoice choice = new RoomChoice();
            choice.Id = room.Id;
            choice.RoomNumber = room.RoomNumber;
            choice.Floor = room.Floor;
            choice.CleaningStatus = room.CleaningStatus;

            if (room.CleaningStatus == "Clean")
            {
                choices.ReadyRooms.Add(choice);
            }
            else
            {
                choices.WaitingRooms.Add(choice);
            }
        }

        choices.SuggestedRoomIds = SuggestRooms(choices.ReadyRooms, item.Quantity);
        return choices;
    }

    public async Task<CheckInResult> CheckInAsync(NewCheckIn request, CurrentUser user)
    {
        if (documentProtector.IsConfigured() == false)
        {
            return CheckInResult.Fail("DOCUMENT_KEY_MISSING");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", request.BookingId);

        Booking? booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == request.BookingId);
        if (booking == null)
        {
            return CheckInResult.Fail("BOOKING_NOT_FOUND");
        }

        string? error = CheckBooking(booking, request);
        if (error == null)
        {
            error = await CheckGuestsAsync(booking, request.Guests, request.PresentCount);
        }

        if (error != null)
        {
            return CheckInResult.Fail(error);
        }

        List<long> roomIds = request.RoomIds.Distinct().Order().ToList();
        if (roomIds.Count != booking.Items[0].Quantity)
        {
            return CheckInResult.Fail("WRONG_ROOM_COUNT");
        }

        CheckInResult result = new CheckInResult();
        foreach (long roomId in roomIds)
        {
            await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", roomId);
            Room? room = await db.Room.FirstOrDefaultAsync(x => x.Id == roomId);
            string? roomError = await CheckRoomAsync(room, booking.Items[0].RoomTierId);
            if (roomError != null)
            {
                CheckInResult failed = CheckInResult.Fail(roomError);
                failed.RoomNumber = room?.RoomNumber;
                return failed;
            }

            RoomStay stay = new RoomStay();
            stay.BookingId = booking.Id;
            stay.RoomId = roomId;
            stay.CheckedInAt = DateTime.UtcNow;
            stay.CheckedInByName = user.Name;
            db.RoomStay.Add(stay);
            result.RoomNumbers.Add(room!.RoomNumber);
        }

        AddGuests(booking.Id, request.Guests);
        booking.Status = BookingStatus.CheckedIn;
        booking.HoldUntil = null;
        booking.StayReason = request.StayReason;
        await db.SaveChangesAsync();

        await LogAsync("CheckIn", booking, request.NoCodeReason, new
        {
            booking.Code,
            result.RoomNumbers,
            GuestCount = request.Guests.Count
        });
        await transaction.CommitAsync();
        return result;
    }

    public async Task<string?> UpdateGuestsAsync(long bookingId, List<DeclaredGuest> guests, int presentCount)
    {
        if (documentProtector.IsConfigured() == false)
        {
            return "DOCUMENT_KEY_MISSING";
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", bookingId);

        Booking? booking = await db.Booking.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == bookingId);
        if (booking == null)
        {
            return "BOOKING_NOT_FOUND";
        }

        if (booking.Status != BookingStatus.CheckedIn)
        {
            return "BOOKING_NOT_CHECKED_IN";
        }

        string? error = await CheckGuestsAsync(booking, guests, presentCount);
        if (error != null)
        {
            return error;
        }

        List<StayGuest> oldGuests = await db.StayGuest.Where(x => x.BookingId == bookingId).ToListAsync();
        db.StayGuest.RemoveRange(oldGuests);
        AddGuests(bookingId, guests);
        await db.SaveChangesAsync();

        await LogAsync("UpdateStayGuests", booking, null, new { booking.Code, GuestCount = guests.Count });
        await transaction.CommitAsync();
        return null;
    }

    public async Task LogPrintAsync(Booking booking)
    {
        await LogAsync("PrintDeclaration", booking, null, new { booking.Code });
    }

    private static List<long> SuggestRooms(List<RoomChoice> readyRooms, int quantity)
    {
        foreach (var floor in readyRooms.GroupBy(x => x.Floor).OrderBy(x => x.Key))
        {
            if (floor.Count() >= quantity)
            {
                return floor.Take(quantity).Select(x => x.Id).ToList();
            }
        }

        if (readyRooms.Count < quantity)
        {
            return new List<long>();
        }

        return readyRooms.Take(quantity).Select(x => x.Id).ToList();
    }

    private static string? CheckBooking(Booking booking, NewCheckIn request)
    {
        if (BookingService.GetCurrentStatus(booking) != BookingStatus.Confirmed)
        {
            return "BOOKING_NOT_READY";
        }

        if (StayRuleService.GetToday() < booking.StartDate)
        {
            return "TOO_EARLY";
        }

        if (BookingCalculator.IsRoomPaid(booking) == false)
        {
            return "ROOM_NOT_PAID";
        }

        if (string.IsNullOrWhiteSpace(request.CheckInCode))
        {
            return string.IsNullOrWhiteSpace(request.NoCodeReason) ? "CODE_OR_REASON_REQUIRED" : null;
        }

        if (request.CheckInCode.Trim().ToUpperInvariant() != booking.CheckInCode)
        {
            return "WRONG_CHECK_IN_CODE";
        }

        return null;
    }

    private async Task<string?> CheckGuestsAsync(Booking booking, List<DeclaredGuest> guests, int presentCount)
    {
        if (guests.Count != presentCount)
        {
            return "GUEST_COUNT_MISMATCH";
        }

        RoomTier tier = await db.RoomTier.FirstAsync(x => x.Id == booking.Items[0].RoomTierId);
        if (guests.Count > tier.Capacity * booking.Items[0].Quantity)
        {
            return "TOO_MANY_GUESTS";
        }

        DateOnly today = StayRuleService.GetToday();
        foreach (DeclaredGuest guest in guests)
        {
            if (guest.BirthDate > today || guest.BirthDate.Year < 1900)
            {
                return "INVALID_BIRTH_DATE";
            }

            if (IsValidDocument(guest) == false)
            {
                return "INVALID_DOCUMENT";
            }
        }

        List<DeclaredGuest> representatives = guests.Where(x => x.IsRepresentative).ToList();
        if (representatives.Count != 1)
        {
            return "ONE_REPRESENTATIVE_REQUIRED";
        }

        DeclaredGuest representative = representatives[0];
        bool isAdult = representative.BirthDate.AddYears(AdultAge) <= today;
        if (isAdult == false || string.IsNullOrEmpty(representative.DocumentNumber))
        {
            return "INVALID_REPRESENTATIVE";
        }

        return null;
    }

    private static bool IsValidDocument(DeclaredGuest guest)
    {
        if (string.IsNullOrEmpty(guest.DocumentNumber))
        {
            return true;
        }

        if (guest.DocumentType == CitizenId)
        {
            return Regex.IsMatch(guest.DocumentNumber, "^[0-9]{12}\\z");
        }

        if (guest.DocumentType == Passport)
        {
            return Regex.IsMatch(guest.DocumentNumber, "^[A-Z0-9]{6,15}\\z");
        }

        return false;
    }

    private async Task<string?> CheckRoomAsync(Room? room, long roomTierId)
    {
        if (room == null)
        {
            return "ROOM_NOT_FOUND";
        }

        if (room.RoomTierId != roomTierId)
        {
            return "WRONG_ROOM_TIER";
        }

        if (room.IsActive == false || room.Condition != "Normal" || room.CleaningStatus != "Clean")
        {
            return "ROOM_NOT_READY";
        }

        if (await IsOccupiedAsync(room.Id))
        {
            return "ROOM_OCCUPIED";
        }

        return null;
    }

    private void AddGuests(long bookingId, List<DeclaredGuest> guests)
    {
        foreach (DeclaredGuest item in guests)
        {
            StayGuest guest = new StayGuest();
            guest.BookingId = bookingId;
            guest.FullName = item.FullName;
            guest.BirthDate = item.BirthDate;
            guest.Address = item.Address;
            guest.Phone = item.Phone;
            guest.IsRepresentative = item.IsRepresentative;

            if (string.IsNullOrEmpty(item.DocumentNumber) == false)
            {
                guest.DocumentType = item.DocumentType;
                guest.DocumentEncrypted = documentProtector.Encrypt(item.DocumentNumber);
                guest.DocumentLastDigits = item.DocumentNumber.Substring(item.DocumentNumber.Length - 4);
            }

            db.StayGuest.Add(guest);
        }
    }

    private async Task LogAsync(string action, Booking booking, string? reason, object values)
    {
        AuditLog log = new AuditLog();
        log.Category = "Booking";
        log.Action = action;
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.Reason = reason;
        log.NewValues = JsonSerializer.Serialize(values);
        await auditService.LogAsync(log);
    }
}
