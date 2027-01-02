using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class DeclaredGuestRequest
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = "";

    [Required]
    public DateOnly? BirthDate { get; set; }

    [AllowedValues(null, "", CheckInService.CitizenId, CheckInService.Passport)]
    public string? DocumentType { get; set; }

    [StringLength(20)]
    public string? DocumentNumber { get; set; }

    [StringLength(300)]
    public string? Address { get; set; }

    [RegularExpression("^0[0-9]{9}$")]
    public string? Phone { get; set; }

    public bool IsRepresentative { get; set; }
}

public class UpdateGuestsRequest
{
    [Range(1, 100)]
    public int PresentCount { get; set; }

    [Required, MinLength(1), MaxLength(100)]
    public List<DeclaredGuestRequest>? Guests { get; set; }
}

public class CheckInRequest : UpdateGuestsRequest
{
    [StringLength(20)]
    public string? CheckInCode { get; set; }

    [StringLength(500)]
    public string? NoCodeReason { get; set; }

    [Required, StringLength(200)]
    public string StayReason { get; set; } = "Du lịch";

    [Required, MinLength(1), MaxLength(100)]
    public List<long>? RoomIds { get; set; }
}

[ApiController]
[Route("api/reception/bookings/{id}")]
[Authorize(Roles = "Receptionist")]
public class CheckInController(
    HotelDbContext db,
    CheckInService checkInService,
    SettingService settingService,
    DeclarationPage declarationPage) : ControllerBase
{
    [HttpGet("rooms")]
    public async Task<IActionResult> GetRooms(long id)
    {
        RoomChoices? choices = await checkInService.GetRoomChoicesAsync(id);
        if (choices == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(choices);
    }

    [HttpGet("payment-check")]
    public async Task<IActionResult> CheckPayment(long id)
    {
        Booking? booking = await db.Booking.Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == id);
        if (booking == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        string status = BookingService.GetCurrentStatus(booking);
        decimal remainingAmount = BookingCalculator.GetRemainingAmount(booking);
        bool isRoomPaid = BookingCalculator.IsRoomPaid(booking);

        return Ok(new
        {
            status,
            paymentType = booking.PaymentType,
            totalPrice = booking.TotalPrice,
            chargeAmount = booking.ChargeAmount,
            paidAmount = BookingCalculator.GetPaidAmount(booking),
            remainingAmount,
            isRoomPaid,
            isFullyPaid = BookingCalculator.GetPaidAmount(booking) >= booking.TotalPrice + booking.ChargeAmount,
            canCheckIn = status == BookingStatus.Confirmed && isRoomPaid
        });
    }

    [HttpPost("check-in")]
    public async Task<IActionResult> CheckIn(long id, CheckInRequest request)
    {
        if (request.Guests!.Contains(null!))
        {
            return BadRequest(new { code = "GUESTS_REQUIRED" });
        }

        NewCheckIn checkIn = new NewCheckIn();
        checkIn.BookingId = id;
        checkIn.CheckInCode = request.CheckInCode;
        checkIn.NoCodeReason = request.NoCodeReason?.Trim();
        checkIn.StayReason = request.StayReason.Trim();
        checkIn.PresentCount = request.PresentCount;
        checkIn.Guests = CreateGuests(request.Guests);
        checkIn.RoomIds = request.RoomIds!;

        CheckInResult result = await checkInService.CheckInAsync(checkIn, CurrentUser.From(User));
        if (result.Error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error, roomNumber = result.RoomNumber });
        }

        return Ok(new { roomNumbers = result.RoomNumbers });
    }

    [HttpGet("stay")]
    public async Task<IActionResult> GetStay(long id)
    {
        List<RoomStay> stays = await db.RoomStay.Include(x => x.Room).Where(x => x.BookingId == id).ToListAsync();
        if (stays.Count == 0)
        {
            return NotFound(new { code = "STAY_NOT_FOUND" });
        }

        List<StayGuest> guests = await db.StayGuest.Where(x => x.BookingId == id).ToListAsync();
        return Ok(new
        {
            rooms = stays.OrderBy(x => x.Id).Select(x => new
            {
                roomId = x.RoomId,
                roomNumber = x.Room!.RoomNumber,
                checkedInAt = DateTime.SpecifyKind(x.CheckedInAt, DateTimeKind.Utc),
                checkedInByName = x.CheckedInByName,
                leftAt = x.LeftAt == null ? (DateTime?)null : DateTime.SpecifyKind(x.LeftAt.Value, DateTimeKind.Utc),
                leaveReason = x.LeaveReason
            }),
            guests = guests.OrderBy(x => x.Id).Select(x => new
            {
                fullName = x.FullName,
                birthDate = x.BirthDate,
                documentType = x.DocumentType,
                documentNumber = x.DocumentLastDigits == null ? null : "********" + x.DocumentLastDigits,
                address = x.Address,
                phone = x.Phone,
                isRepresentative = x.IsRepresentative
            })
        });
    }

    [HttpPut("guests")]
    public async Task<IActionResult> UpdateGuests(long id, UpdateGuestsRequest request)
    {
        if (request.Guests!.Contains(null!))
        {
            return BadRequest(new { code = "GUESTS_REQUIRED" });
        }

        string? error = await checkInService.UpdateGuestsAsync(id, CreateGuests(request.Guests), request.PresentCount);
        if (error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = error });
        }

        if (error != null)
        {
            return Conflict(new { code = error });
        }

        return NoContent();
    }

    [HttpGet("declaration")]
    public async Task<IActionResult> PrintDeclaration(long id)
    {
        Booking? booking = await db.Booking.FirstOrDefaultAsync(x => x.Id == id);
        List<RoomStay> stays = await db.RoomStay.Include(x => x.Room).Where(x => x.BookingId == id).ToListAsync();
        List<StayGuest> guests = await db.StayGuest.Where(x => x.BookingId == id).ToListAsync();
        if (booking == null || stays.Count == 0 || guests.Count == 0)
        {
            return NotFound(new { code = "STAY_NOT_FOUND" });
        }

        Setting setting = await settingService.GetAsync();
        string html = declarationPage.Create(setting, booking, stays, guests);
        await checkInService.LogPrintAsync(booking);

        Response.Headers.CacheControl = "no-store";
        return Content(html, "text/html; charset=utf-8");
    }

    private static List<DeclaredGuest> CreateGuests(List<DeclaredGuestRequest> requests)
    {
        List<DeclaredGuest> guests = new List<DeclaredGuest>();
        foreach (DeclaredGuestRequest item in requests)
        {
            DeclaredGuest guest = new DeclaredGuest();
            guest.FullName = item.FullName.Trim();
            guest.BirthDate = item.BirthDate!.Value;
            guest.DocumentType = item.DocumentType;
            guest.DocumentNumber = item.DocumentNumber?.Trim().ToUpperInvariant();
            guest.Address = item.Address?.Trim();
            guest.Phone = string.IsNullOrEmpty(item.Phone) ? null : item.Phone;
            guest.IsRepresentative = item.IsRepresentative;
            guests.Add(guest);
        }

        return guests;
    }
}
