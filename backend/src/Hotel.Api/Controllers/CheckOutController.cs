using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class AddChargeRequest
{
    [Required, AllowedValues(ChargeTypes.Minibar, ChargeTypes.Laundry, ChargeTypes.Damage, ChargeTypes.Other)]
    public string Type { get; set; } = "";

    [Required, StringLength(200)]
    public string Name { get; set; } = "";

    [Range(1, 1000)]
    public int Quantity { get; set; } = 1;

    [Required, Range(1, 1_000_000_000)]
    public long? UnitPrice { get; set; }

    [StringLength(10)]
    public string? RoomNumber { get; set; }
}

public class VoidChargeRequest
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = "";
}

[ApiController]
[Route("api/reception")]
public class CheckOutController(CheckOutService checkOutService) : ControllerBase
{
    [Authorize(Roles = "Receptionist,Manager")]
    [HttpGet("bookings/{id}/check-out-preview")]
    public async Task<IActionResult> Preview(long id)
    {
        object? preview = await checkOutService.PreviewAsync(id);
        if (preview == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(preview);
    }

    [Authorize(Roles = "Receptionist")]
    [HttpPost("bookings/{id}/charges")]
    public async Task<IActionResult> AddCharge(long id, AddChargeRequest request)
    {
        NewCharge charge = new NewCharge();
        charge.BookingId = id;
        charge.Type = request.Type;
        charge.Name = request.Name.Trim();
        charge.Quantity = request.Quantity;
        charge.UnitPrice = request.UnitPrice!.Value;
        charge.RoomNumber = string.IsNullOrWhiteSpace(request.RoomNumber) ? null : request.RoomNumber.Trim();

        CheckOutResult result = await checkOutService.AddChargeAsync(charge, CurrentUser.From(User));
        return ToResponse(result);
    }

    [Authorize(Roles = "Receptionist,Manager")]
    [HttpPost("charges/{chargeId}/void")]
    public async Task<IActionResult> VoidCharge(long chargeId, VoidChargeRequest request)
    {
        CheckOutResult result = await checkOutService.VoidChargeAsync(chargeId, request.Reason.Trim(), CurrentUser.From(User));
        return ToResponse(result);
    }

    [Authorize(Roles = "Receptionist")]
    [HttpPost("bookings/{id}/rooms/{roomId}/leave")]
    public async Task<IActionResult> LeaveRoom(long id, long roomId)
    {
        CheckOutResult result = await checkOutService.LeaveRoomAsync(id, roomId, CurrentUser.From(User));
        return ToResponse(result);
    }

    private IActionResult ToResponse(CheckOutResult result)
    {
        if (result.Error == "BOOKING_NOT_FOUND" || result.Error == "CHARGE_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error == "MANAGER_ONLY")
        {
            return StatusCode(403, new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error });
        }

        return Ok(new
        {
            status = result.Status,
            lateFee = result.LateFee,
            chargeAmount = result.ChargeAmount,
            remainingAmount = result.RemainingAmount
        });
    }
}
