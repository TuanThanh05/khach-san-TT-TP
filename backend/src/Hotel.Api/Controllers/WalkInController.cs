using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class CreateWalkInRequest
{
    [Range(1, long.MaxValue)]
    public long RoomTierId { get; set; }

    [Range(1, 365)]
    public int Nights { get; set; }

    [Range(1, 100)]
    public int Quantity { get; set; }

    [Required]
    public decimal? ExpectedTotal { get; set; }

    [Required, StringLength(150)]
    public string ContactName { get; set; } = "";

    [Required, RegularExpression("^0[0-9]{9}$")]
    public string ContactPhone { get; set; } = "";

    [RegularExpression("^$|^[^@\\s]+@[^@\\s]+$"), StringLength(256)]
    public string? ContactEmail { get; set; }

    [Required, AllowedValues(PaymentMethods.Cash, PaymentMethods.Card, PaymentMethods.Transfer)]
    public string Method { get; set; } = "";

    [Required, Range(1, 10_000_000_000)]
    public long? ReceivedAmount { get; set; }

    [StringLength(50)]
    public string? TransactionNo { get; set; }
}

[ApiController]
[Route("api/reception")]
[Authorize(Roles = "Receptionist")]
public class WalkInController(WalkInService walkInService, BookingCancellationService cancellationService) : ControllerBase
{
    [HttpPost("walk-ins")]
    public async Task<IActionResult> Create(CreateWalkInRequest request)
    {
        NewWalkIn walkIn = new NewWalkIn();
        walkIn.RoomTierId = request.RoomTierId;
        walkIn.Nights = request.Nights;
        walkIn.Quantity = request.Quantity;
        walkIn.ExpectedTotal = request.ExpectedTotal!.Value;
        walkIn.ContactName = request.ContactName.Trim();
        walkIn.ContactPhone = request.ContactPhone;
        walkIn.ContactEmail = string.IsNullOrEmpty(request.ContactEmail) ? null : request.ContactEmail;
        walkIn.Method = request.Method;
        walkIn.ReceivedAmount = request.ReceivedAmount!.Value;
        walkIn.TransactionNo = request.TransactionNo?.Trim();

        BookingResult result = await walkInService.CreateAsync(walkIn, CurrentUser.From(User));
        if (result.Error == "ROOM_TIER_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error, newTotal = result.NewTotal });
        }

        Booking booking = result.Booking!;
        return StatusCode(201, new
        {
            change = walkIn.ReceivedAmount - booking.TotalPrice,
            isLinkedToAccount = booking.UserId != null,
            booking = BookingResponse.CreateDetail(booking, null)
        });
    }

    [HttpGet("walk-ins/{id}/cancel-preview")]
    public async Task<IActionResult> PreviewCancel(long id)
    {
        CancellationResult result = await cancellationService.PreviewAsync(id, null);
        return ToResponse(result);
    }

    [HttpPost("walk-ins/{id}/cancel")]
    public async Task<IActionResult> Cancel(long id, CancelBookingRequest request)
    {
        CancellationResult result = await cancellationService.CancelAsync(
            id, null, request.ExpectedRefund!.Value, request.Reason?.Trim());
        return ToResponse(result);
    }

    private IActionResult ToResponse(CancellationResult result)
    {
        if (result.Error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error, quote = result.Quote });
        }

        return Ok(result.Quote);
    }
}
