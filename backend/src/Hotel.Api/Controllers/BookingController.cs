using System.ComponentModel.DataAnnotations;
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
public class BookingController(HotelDbContext db, BookingService bookingService, QrCodeService qrCodeService) : ControllerBase
{
    private const int AdultAge = 18;
    private const int PageSize = 10;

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

        Booking booking = result.Booking!;
        return StatusCode(201, BookingResponse.CreateDetail(booking, qrCodeService.CreateCheckInImage(booking)));
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([Range(1, 100000)] int page = 1)
    {
        long userId = GetUserId();
        IQueryable<Booking> query = db.Booking.Where(x => x.UserId == userId);

        int total = await query.CountAsync();
        List<Booking> bookings = await query
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return Ok(new { total, page, pageSize = PageSize, items = bookings.Select(BookingResponse.CreateListItem) });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        Booking? booking = await GetMyBookings().FirstOrDefaultAsync(x => x.Id == id);
        return CreateDetailResponse(booking);
    }

    [HttpGet("check-in/{code}")]
    public async Task<IActionResult> GetByCheckInCode(string code)
    {
        Booking? booking = await GetMyBookings().FirstOrDefaultAsync(x => x.CheckInCode == code);
        return CreateDetailResponse(booking);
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

    private IQueryable<Booking> GetMyBookings()
    {
        long userId = GetUserId();
        return db.Booking
            .Include(x => x.Items)
            .Include(x => x.Nights)
            .Include(x => x.Guests)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .Where(x => x.UserId == userId);
    }

    private IActionResult CreateDetailResponse(Booking? booking)
    {
        if (booking == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(BookingResponse.CreateDetail(booking, qrCodeService.CreateCheckInImage(booking)));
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
}
