using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/reception")]
[Authorize(Roles = "Receptionist,Manager")]
public class FrontDeskController(FrontDeskService frontDeskService) : ControllerBase
{
    [HttpGet("room-map")]
    public async Task<IActionResult> GetRoomMap()
    {
        return Ok(await frontDeskService.GetRoomMapAsync());
    }

    [HttpGet("today")]
    public async Task<IActionResult> GetToday()
    {
        return Ok(await frontDeskService.GetTodayAsync());
    }
}
