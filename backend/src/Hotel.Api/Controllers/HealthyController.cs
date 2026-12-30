using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/healthy")]
public class HealthyController : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Check() => Ok(new {status = "good"});
}