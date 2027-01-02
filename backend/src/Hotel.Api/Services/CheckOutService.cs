using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class NewCharge
{
    public long BookingId { get; set; }
    public string? RoomNumber { get; set; }
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class CheckOutResult
{
    public string? Error { get; set; }
    public string Status { get; set; } = "";
    public decimal LateFee { get; set; }
    public decimal ChargeAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    public static CheckOutResult Fail(string error)
    {
        CheckOutResult result = new CheckOutResult();
        result.Error = error;
        return result;
    }
}

public class CheckOutService(HotelDbContext db, AuditService auditService)
{
    private const int GraceMinutes = 15;

    public async Task<object?> PreviewAsync(long bookingId)
    {
        Booking? booking = await LoadBookingAsync(bookingId);
        if (booking == null)
        {
            return null;
        }

        List<StayCharge> charges = await db.StayCharge.Where(x => x.BookingId == bookingId).OrderBy(x => x.Id).ToListAsync();
        List<RoomStay> openStays = await db.RoomStay
            .Include(x => x.Room)
            .Where(x => x.BookingId == bookingId && x.LeftAt == null)
            .ToListAsync();

        int latePercent = GetLatePercent(booking, DateTime.UtcNow);
        decimal lateFeePerRoom = GetLateFee(booking, latePercent);
        decimal expectedLateFee = lateFeePerRoom * openStays.Count;
        decimal remainingAmount = BookingCalculator.GetRemainingAmount(booking);

        return new
        {
            bookingId = booking.Id,
            code = booking.Code,
            status = BookingService.GetCurrentStatus(booking),
            now = DateTime.UtcNow,
            roomPrice = booking.TotalPrice,
            chargeAmount = booking.ChargeAmount,
            paidAmount = BookingCalculator.GetPaidAmount(booking),
            remainingAmount,
            openRooms = openStays.Select(x => new { roomId = x.RoomId, roomNumber = x.Room!.RoomNumber }),
            latePercent,
            lateFeePerRoom,
            expectedLateFee,
            expectedRemaining = remainingAmount + expectedLateFee,
            charges = charges.Select(x => new
            {
                id = x.Id,
                roomNumber = x.RoomNumber,
                type = x.Type,
                name = x.Name,
                quantity = x.Quantity,
                unitPrice = x.UnitPrice,
                amount = x.Amount,
                createdByName = x.CreatedByName,
                createdAt = DateTime.SpecifyKind(x.CreatedAt, DateTimeKind.Utc),
                isVoided = x.VoidedAt != null,
                voidedByName = x.VoidedByName,
                voidReason = x.VoidReason
            })
        };
    }

    public async Task<CheckOutResult> AddChargeAsync(NewCharge request, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await LockBookingAsync(request.BookingId);

        Booking? booking = await LoadBookingAsync(request.BookingId);
        if (booking == null)
        {
            return CheckOutResult.Fail("BOOKING_NOT_FOUND");
        }

        if (CanChangeCharges(booking) == false)
        {
            return CheckOutResult.Fail("BOOKING_NOT_IN_HOUSE");
        }

        if (request.RoomNumber != null)
        {
            bool isOwnRoom = await db.RoomStay.AnyAsync(x =>
                x.BookingId == booking.Id && x.Room!.RoomNumber == request.RoomNumber);
            if (isOwnRoom == false)
            {
                return CheckOutResult.Fail("ROOM_NOT_IN_BOOKING");
            }
        }

        StayCharge charge = new StayCharge();
        charge.BookingId = booking.Id;
        charge.RoomNumber = request.RoomNumber;
        charge.Type = request.Type;
        charge.Name = request.Name;
        charge.Quantity = request.Quantity;
        charge.UnitPrice = request.UnitPrice;
        charge.Amount = request.UnitPrice * request.Quantity;
        charge.CreatedByName = user.Name;
        charge.CreatedAt = DateTime.UtcNow;
        db.StayCharge.Add(charge);
        booking.ChargeAmount += charge.Amount;

        await db.SaveChangesAsync();
        await LogAsync("AddCharge", booking, null, new { charge.Id, charge.Type, charge.Name, charge.Amount });
        await transaction.CommitAsync();
        return CreateResult(booking);
    }

    public async Task<CheckOutResult> VoidChargeAsync(long chargeId, string reason, CurrentUser user)
    {
        StayCharge? found = await db.StayCharge.AsNoTracking().FirstOrDefaultAsync(x => x.Id == chargeId);
        if (found == null)
        {
            return CheckOutResult.Fail("CHARGE_NOT_FOUND");
        }

        if (found.Type == ChargeTypes.LateCheckout && user.Role != "Manager")
        {
            return CheckOutResult.Fail("MANAGER_ONLY");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await LockBookingAsync(found.BookingId);

        Booking booking = (await LoadBookingAsync(found.BookingId))!;
        StayCharge charge = await db.StayCharge.FirstAsync(x => x.Id == chargeId);
        if (charge.VoidedAt != null)
        {
            return CheckOutResult.Fail("CHARGE_ALREADY_VOIDED");
        }

        if (CanChangeCharges(booking) == false || charge.Amount > BookingCalculator.GetRemainingAmount(booking))
        {
            return CheckOutResult.Fail("CHARGE_ALREADY_PAID");
        }

        charge.VoidedAt = DateTime.UtcNow;
        charge.VoidedByName = user.Name;
        charge.VoidReason = reason;
        booking.ChargeAmount -= charge.Amount;
        BookingCalculator.CloseIfSettled(booking);

        await db.SaveChangesAsync();
        await LogAsync("VoidCharge", booking, reason, new { charge.Id, charge.Type, charge.Name, charge.Amount });
        await transaction.CommitAsync();
        return CreateResult(booking);
    }

    public async Task<CheckOutResult> LeaveRoomAsync(long bookingId, long roomId, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await LockBookingAsync(bookingId);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", roomId);

        Booking? booking = await LoadBookingAsync(bookingId);
        if (booking == null)
        {
            return CheckOutResult.Fail("BOOKING_NOT_FOUND");
        }

        List<RoomStay> openStays = await db.RoomStay
            .Include(x => x.Room)
            .Where(x => x.BookingId == bookingId && x.LeftAt == null)
            .ToListAsync();
        RoomStay? stay = openStays.FirstOrDefault(x => x.RoomId == roomId);
        if (stay == null)
        {
            return CheckOutResult.Fail("ROOM_NOT_IN_USE");
        }

        DateTime now = DateTime.UtcNow;
        int latePercent = GetLatePercent(booking, now);
        decimal lateFee = GetLateFee(booking, latePercent);
        if (lateFee > 0)
        {
            StayCharge charge = new StayCharge();
            charge.BookingId = booking.Id;
            charge.RoomNumber = stay.Room!.RoomNumber;
            charge.Type = ChargeTypes.LateCheckout;
            charge.Name = $"Trả phòng muộn ({latePercent}% giá đêm cuối)";
            charge.Quantity = 1;
            charge.UnitPrice = lateFee;
            charge.Amount = lateFee;
            charge.CreatedByName = user.Name;
            charge.CreatedAt = now;
            db.StayCharge.Add(charge);
            booking.ChargeAmount += lateFee;
        }

        stay.LeftAt = now;
        stay.Room!.CleaningStatus = "Dirty";
        if (openStays.Count == 1)
        {
            booking.Status = BookingStatus.AwaitingSettlement;
            BookingCalculator.CloseIfSettled(booking);
        }

        await db.SaveChangesAsync();
        await LogAsync("LeaveRoom", booking, null, new { stay.Room.RoomNumber, LateFee = lateFee, booking.Status });
        await transaction.CommitAsync();

        CheckOutResult result = CreateResult(booking);
        result.LateFee = lateFee;
        return result;
    }

    public static int GetLatePercent(Booking booking, DateTime utcNow)
    {
        DateTime checkOutTime = booking.EndDate.ToDateTime(new TimeOnly(booking.CheckOutHour, 0));
        DateTime vietnamNow = utcNow.AddHours(7);
        if (vietnamNow <= checkOutTime.AddMinutes(GraceMinutes))
        {
            return 0;
        }

        int lateDays = DateOnly.FromDateTime(vietnamNow).DayNumber - booking.EndDate.DayNumber;
        int percent = lateDays * 100;

        DateTime todayCheckOutTime = checkOutTime.AddDays(lateDays);
        if (vietnamNow > todayCheckOutTime.AddMinutes(GraceMinutes))
        {
            List<LateCheckoutFee> fees = JsonSerializer.Deserialize<List<LateCheckoutFee>>(booking.LateCheckoutRules)!;
            LateCheckoutFee? fee = fees.FirstOrDefault(x =>
                vietnamNow >= vietnamNow.Date.AddHours(x.FromHour) && vietnamNow < vietnamNow.Date.AddHours(x.ToHour));
            if (fee != null)
            {
                percent += fee.Percent;
            }
        }

        return percent;
    }

    private static decimal GetLateFee(Booking booking, int latePercent)
    {
        BookingNight lastNight = booking.Nights.OrderByDescending(x => x.Date).First();
        return Math.Round(lastNight.Price * latePercent / 100, 0, MidpointRounding.AwayFromZero);
    }

    private static bool CanChangeCharges(Booking booking)
    {
        return booking.Status == BookingStatus.CheckedIn || booking.Status == BookingStatus.AwaitingSettlement;
    }

    private static CheckOutResult CreateResult(Booking booking)
    {
        CheckOutResult result = new CheckOutResult();
        result.Status = booking.Status;
        result.ChargeAmount = booking.ChargeAmount;
        result.RemainingAmount = BookingCalculator.GetRemainingAmount(booking);
        return result;
    }

    private async Task LockBookingAsync(long bookingId)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", bookingId);
    }

    private async Task<Booking?> LoadBookingAsync(long bookingId)
    {
        return await db.Booking
            .Include(x => x.Nights)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == bookingId);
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
