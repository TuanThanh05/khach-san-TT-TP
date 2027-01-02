using System.ComponentModel.DataAnnotations;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class UpdateCleaningRequest
{
    [Required, AllowedValues("Dirty", "Cleaning", "Clean")]
    public string Status { get; set; } = "";
}

[ApiController]
[Route("api/housekeeping")]
[Authorize(Roles = "Housekeeper,Receptionist")]
public class HousekeepingController(HousekeepingService housekeepingService) : ControllerBase
{
    [HttpGet("rooms")]
    public async Task<IActionResult> GetTasks()
    {
        return Ok(await housekeepingService.GetTasksAsync());
    }

    [HttpPut("rooms/{id}/status")]
    public async Task<IActionResult> UpdateStatus(long id, UpdateCleaningRequest request)
    {
        string? error = await housekeepingService.UpdateStatusAsync(id, request.Status, CurrentUser.From(User));
        if (error == "ROOM_NOT_FOUND")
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
