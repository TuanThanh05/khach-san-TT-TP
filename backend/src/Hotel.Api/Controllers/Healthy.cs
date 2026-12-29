using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/healthy")]
public class Healthy : ControllerBase
{
    [HttpGet]
    public IActionResult check() => Ok(new {status = "good"});
}