using System.ComponentModel.DataAnnotations;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    [Required, StringLength(150)] string FullName);

public record LoginRequest([Required] string Email, [Required] string Password);

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> users, HotelDbContext db, TokenService tokens) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var user = new AppUser { UserName = request.Email, Email = request.Email, FullName = request.FullName.Trim() };

        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? Conflict(new { code = "EMAIL_EXISTS" })
                : BadRequest(new { code = "INVALID_REGISTRATION", errors = result.Errors.Select(e => e.Code) });
        }
        await users.AddToRoleAsync(user, "Customer"); 
        await transaction.CommitAsync();

        return StatusCode(StatusCodes.Status201Created);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var failed = Unauthorized(new { code = "INVALID_CREDENTIALS" });

        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || await users.IsLockedOutAsync(user)) return failed;

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user); 
            return failed;
        }

        await users.ResetAccessFailedCountAsync(user);
        return Ok(new { accessToken = tokens.Create(user, await users.GetRolesAsync(user)) });
    }

    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        id = User.FindFirst("sub")?.Value,
        email = User.FindFirst("email")?.Value,
        fullName = User.FindFirst("name")?.Value,
        roles = User.FindAll("role").Select(c => c.Value),
    });
}