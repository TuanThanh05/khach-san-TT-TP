using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class CollectPaymentRequest
{
    [Required, AllowedValues(PaymentMethods.Cash, PaymentMethods.Card, PaymentMethods.Transfer)]
    public string Method { get; set; } = "";

    [Required, Range(1, 10_000_000_000)]
    public long? ReceivedAmount { get; set; }

    [StringLength(50)]
    public string? TransactionNo { get; set; }
}

[ApiController]
[Route("api/reception/bookings")]
[Authorize(Roles = "Receptionist")]
public class ReceptionBookingController(HotelDbContext db, PaymentService paymentService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> SearchByPhone([Required, RegularExpression("^0[0-9]{9}$")] string phone)
    {
        List<Booking> bookings = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .Where(x => x.ContactPhone == phone)
            .OrderByDescending(x => x.Id)
            .Take(20)
            .ToListAsync();

        return Ok(bookings.Select(x => new { customerName = x.ContactName, booking = BookingResponse.CreateListItem(x) }));
    }

    [HttpGet("{code}")]
    public async Task<IActionResult> GetByCode(string code)
    {
        string searchCode = code.Trim().ToUpperInvariant();
        Booking? booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Nights)
            .Include(x => x.Guests)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Code == searchCode || x.CheckInCode == searchCode);
        if (booking == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(BookingResponse.CreateDetail(booking, null, false));
    }

    [HttpPost("{id}/collect")]
    public async Task<IActionResult> Collect(long id, CollectPaymentRequest request)
    {
        NewCollection collection = new NewCollection();
        collection.BookingId = id;
        collection.Method = request.Method;
        collection.ReceivedAmount = request.ReceivedAmount!.Value;
        collection.TransactionNo = request.TransactionNo?.Trim();
        collection.StaffId = long.Parse(User.FindFirst("sub")!.Value);
        collection.StaffName = User.FindFirst("name")?.Value ?? "";

        CollectionResult result = await paymentService.CollectAsync(collection);
        if (result.Error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error, remainingAmount = result.RemainingAmount });
        }

        return Ok(new
        {
            paymentCode = result.PaymentCode,
            collectedAmount = result.CollectedAmount,
            change = result.Change,
            remainingAmount = result.RemainingAmount
        });
    }
}
