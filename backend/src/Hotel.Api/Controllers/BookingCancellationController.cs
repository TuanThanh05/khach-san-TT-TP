using System.ComponentModel.DataAnnotations;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class CancelBookingRequest
{
    [Required]
    public decimal? ExpectedRefund { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}

[ApiController]
[Route("api/bookings/{id}")]
[Authorize(Roles = "Customer")]
public class BookingCancellationController(BookingCancellationService cancellationService) : ControllerBase
{
    [HttpGet("cancel-preview")]
    public async Task<IActionResult> Preview(long id)
    {
        CancellationResult result = await cancellationService.PreviewAsync(id, GetUserId());
        return ToResponse(result);
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel(long id, CancelBookingRequest request)
    {
        CancellationResult result = await cancellationService.CancelAsync(
            id, GetUserId(), request.ExpectedRefund!.Value, request.Reason?.Trim());
        return ToResponse(result);
    }

    private long GetUserId()
    {
        return long.Parse(User.FindFirst("sub")!.Value);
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
