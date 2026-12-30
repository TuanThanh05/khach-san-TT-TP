using System.ComponentModel.DataAnnotations;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class RegisterRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 12)]
    public string Password { get; set; } = "";

    [Compare("Password")]
    public string ConfirmPassword {get; set; } = "";

    [Required, StringLength(150)]
    public string FullName { get; set; } = "";
}

public class LoginRequest
{
    [Required]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> userManager, HotelDbContext db, TokenService tokenService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        AppUser user = new AppUser();
        user.UserName = request.Email;
        user.Email = request.Email;
        user.FullName = request.FullName.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync();

        IdentityResult result = await userManager.CreateAsync(user, request.Password);

        if (result.Succeeded == false)
        {
            List<string> errorCodes = new List<string>();
            foreach (IdentityError error in result.Errors)
            {
                errorCodes.Add(error.Code);
            }

            if (errorCodes.Contains("DuplicateEmail") || errorCodes.Contains("DuplicateUserName"))
            {
                return Conflict(new { code = "EMAIL_EXISTS" });
            }

            return BadRequest(new { code = "INVALID_REGISTRATION", errors = errorCodes });
        }

        await userManager.AddToRoleAsync(user, "Customer");

        await transaction.CommitAsync();

        return StatusCode(201);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }

        bool isLocked = await userManager.IsLockedOutAsync(user);
        if (isLocked)
        {
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }

        bool isPasswordCorrect = await userManager.CheckPasswordAsync(user, request.Password);
        if (isPasswordCorrect == false)
        {
            await userManager.AccessFailedAsync(user);
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }

        await userManager.ResetAccessFailedCountAsync(user);

        IList<string> roles = await userManager.GetRolesAsync(user);
        string token = tokenService.Create(user, roles);

        return Ok(new { accessToken = token });
    }

    [HttpGet("me")]
    public IActionResult Me()
    {
        string? id = User.FindFirst("sub")?.Value;
        string? email = User.FindFirst("email")?.Value;
        string? fullName = User.FindFirst("name")?.Value;

        List<string> roles = new List<string>();
        foreach (var claim in User.FindAll("role"))
        {
            roles.Add(claim.Value);
        }

        return Ok(new { id, email, fullName, roles });
    }
}