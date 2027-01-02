using System.ComponentModel.DataAnnotations;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class ChangeRoomRequest
{
    [Range(1, long.MaxValue)]
    public long FromRoomId { get; set; }

    [Range(1, long.MaxValue)]
    public long ToRoomId { get; set; }

    public bool IsRoomIssue { get; set; }

    [Required, StringLength(500)]
    public string Reason { get; set; } = "";
}

[ApiController]
[Route("api/reception/bookings/{id}/change-room")]
[Authorize(Roles = "Receptionist")]
public class RoomChangeController(RoomChangeService roomChangeService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Change(long id, ChangeRoomRequest request)
    {
        NewRoomChange change = new NewRoomChange();
        change.BookingId = id;
        change.FromRoomId = request.FromRoomId;
        change.ToRoomId = request.ToRoomId;
        change.IsRoomIssue = request.IsRoomIssue;
        change.Reason = request.Reason.Trim();

        string? error = await roomChangeService.ChangeAsync(change, CurrentUser.From(User));
        if (error == "BOOKING_NOT_FOUND" || error == "ROOM_NOT_FOUND")
        {
            return NotFound(new { code = error });
        }

        if (error != null)
        {
            return Conflict(new { code = error });
        }

        return NoContent();
    }
}
