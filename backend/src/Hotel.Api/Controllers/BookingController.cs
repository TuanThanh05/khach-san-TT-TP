using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class GuestRequest
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = "";

    [Required, Range(1900, 2100)]
    public int? BirthYear { get; set; }

    [RegularExpression("^0[0-9]{9}$")]
    public string? Phone { get; set; }
}

public class CreateBookingRequest
{
    [Range(1, long.MaxValue)]
    public long RoomTierId { get; set; }

    [Required]
    public DateOnly? StartDate { get; set; }

    [Range(1, 365)]
    public int Nights { get; set; }

    [Range(1, 100)]
    public int Quantity { get; set; }

    [Required]
    public decimal? ExpectedTotal { get; set; }

    [Required, AllowedValues(PaymentTypes.OnlineDeposit, PaymentTypes.OnlineFull, PaymentTypes.AtHotel)]
    public string PaymentType { get; set; } = "";

    [Required, StringLength(150)]
    public string ContactName { get; set; } = "";

    [Required, RegularExpression("^0[0-9]{9}$")]
    public string ContactPhone { get; set; } = "";

    public bool IsForOthers { get; set; }

    [MaxLength(100)]
    public List<GuestRequest>? Guests { get; set; }

    public bool IsPolicyAccepted { get; set; }
}

[ApiController]
[Route("api/bookings")]
[Authorize(Roles = "Customer")]
public class BookingController(HotelDbContext db, BookingService bookingService) : ControllerBase
{
    private const int AdultAge = 18;

    [HttpPost]
    public async Task<IActionResult> Create(CreateBookingRequest request)
    {
        if (request.IsPolicyAccepted == false)
        {
            return BadRequest(new { code = "POLICY_NOT_ACCEPTED" });
        }

        string? guestError = CheckGuests(request);
        if (guestError != null)
        {
            return BadRequest(new { code = guestError });
        }

        NewBooking newBooking = new NewBooking();
        newBooking.UserId = GetUserId();
        newBooking.RoomTierId = request.RoomTierId;
        newBooking.StartDate = request.StartDate!.Value;
        newBooking.Nights = request.Nights;
        newBooking.Quantity = request.Quantity;
        newBooking.ExpectedTotal = request.ExpectedTotal!.Value;
        newBooking.PaymentType = request.PaymentType;
        newBooking.ContactName = request.ContactName.Trim();
        newBooking.ContactPhone = request.ContactPhone;
        newBooking.ContactEmail = User.FindFirst("email")?.Value;
        newBooking.IsForOthers = request.IsForOthers;
        newBooking.Guests = CreateGuests(request);

        BookingResult result = await bookingService.CreateAsync(newBooking);
        if (result.Error != null)
        {
            return ToErrorResponse(result);
        }

        return StatusCode(201, ToResponse(result.Booking!));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        long userId = GetUserId();
        Booking? booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Nights)
            .Include(x => x.Guests)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (booking == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(ToResponse(booking));
    }

    [HttpPost("{id}/release")]
    public async Task<IActionResult> Release(long id)
    {
        string? error = await bookingService.ReleaseAsync(id, GetUserId());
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

    private long GetUserId()
    {
        return long.Parse(User.FindFirst("sub")!.Value);
    }

    private static string? CheckGuests(CreateBookingRequest request)
    {
        if (request.IsForOthers == false)
        {
            return null;
        }

        if (request.Guests == null || request.Guests.Count == 0 || request.Guests.Contains(null!))
        {
            return "GUESTS_REQUIRED";
        }

        int currentYear = StayRuleService.GetToday().Year;
        if (request.Guests.Any(x => x.BirthYear > currentYear))
        {
            return "INVALID_BIRTH_YEAR";
        }

        if (request.Guests.Any(x => currentYear - x.BirthYear >= AdultAge) == false)
        {
            return "ADULT_REQUIRED";
        }

        return null;
    }

    private static List<BookingGuest> CreateGuests(CreateBookingRequest request)
    {
        List<BookingGuest> guests = new List<BookingGuest>();

        if (request.IsForOthers == false)
        {
            BookingGuest guest = new BookingGuest();
            guest.FullName = request.ContactName.Trim();
            guest.Phone = request.ContactPhone;
            guests.Add(guest);
            return guests;
        }

        foreach (GuestRequest item in request.Guests!)
        {
            BookingGuest guest = new BookingGuest();
            guest.FullName = item.FullName.Trim();
            guest.BirthYear = item.BirthYear;
            guest.Phone = string.IsNullOrEmpty(item.Phone) ? null : item.Phone;
            guests.Add(guest);
        }

        return guests;
    }

    private IActionResult ToErrorResponse(BookingResult result)
    {
        switch (result.Error)
        {
            case "ROOM_TIER_NOT_FOUND":
                return NotFound(new { code = result.Error });
            case "NOT_ENOUGH_ROOMS":
                return Conflict(new { code = result.Error });
            case "PRICE_CHANGED":
                return Conflict(new { code = result.Error, newTotal = result.NewTotal });
            case "UNPAID_BOOKING_EXISTS":
                return Conflict(new { code = result.Error, bookingId = result.ExistingBookingId });
            default:
                return BadRequest(new { code = result.Error });
        }
    }

    private static object ToResponse(Booking booking)
    {
        BookingItem item = booking.Items[0];
        string status = BookingService.GetCurrentStatus(booking);

        decimal paidAmount = booking.Payments.Where(x => x.Status == PaymentStatus.Succeeded).Sum(x => x.Amount);

        int secondsLeft = 0;
        if (status == BookingStatus.PendingPayment)
        {
            secondsLeft = (int)(booking.HoldUntil!.Value - DateTime.UtcNow).TotalSeconds;
        }

        DateTime? holdUntil = null;
        if (booking.HoldUntil != null)
        {
            holdUntil = DateTime.SpecifyKind(booking.HoldUntil.Value, DateTimeKind.Utc);
        }

        return new
        {
            id = booking.Id,
            code = booking.Code,
            checkInCode = booking.CheckInCode,
            status,
            paymentType = booking.PaymentType,
            holdUntil,
            secondsLeft,
            roomTierId = item.RoomTierId,
            roomTierName = item.RoomTierName,
            quantity = item.Quantity,
            startDate = booking.StartDate,
            endDate = booking.EndDate,
            checkInHour = booking.CheckInHour,
            checkOutHour = booking.CheckOutHour,
            contactName = booking.ContactName,
            contactPhone = booking.ContactPhone,
            contactEmail = booking.ContactEmail,
            isForOthers = booking.IsForOthers,
            guests = booking.Guests.Select(x => new { fullName = x.FullName, birthYear = x.BirthYear, phone = x.Phone }),
            nightPrices = booking.Nights.OrderBy(x => x.Date).Select(x => new { date = x.Date, price = x.Price, seasonName = x.SeasonName }),
            totalPrice = booking.TotalPrice,
            taxName = booking.TaxName,
            taxPercent = booking.TaxPercent,
            taxAmount = booking.TaxAmount,
            amountDueNow = booking.AmountDueNow,
            amountDueLater = booking.TotalPrice - booking.AmountDueNow,
            paidAmount,
            remainingAmount = booking.TotalPrice - paidAmount,
            cancellationSteps = GetCancellationSteps(booking),
            createdAt = DateTime.SpecifyKind(booking.CreatedAt, DateTimeKind.Utc)
        };
    }

    private static List<CancellationStep> GetCancellationSteps(Booking booking)
    {
        if (booking.PaymentType == PaymentTypes.AtHotel)
        {
            return new List<CancellationStep>();
        }

        List<CancellationFee> fees = JsonSerializer.Deserialize<List<CancellationFee>>(booking.CancellationRules)!;
        DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);
        return BookingCalculator.GetCancellationSteps(fees, checkInTime, DateTime.UtcNow, booking.TotalPrice, booking.DepositPercent);
    }
}
