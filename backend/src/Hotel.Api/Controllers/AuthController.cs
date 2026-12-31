using System.ComponentModel.DataAnnotations;
using System.Security;
using System.Net;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Google.Apis.Auth;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity.Data;
using System.Data.Common;
using System.Text.Encodings.Web;
namespace Hotel.Api.Controllers;


public class RegisterRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";
}
public class CompleteRegistrationRequest
{
    [Required]
    public string UserId {get; set;} = "";
    [Required]
    public string Token {get; set;} = "";
    [Required, RegularExpression("^[a-zA-Z0-9_]{4,30}$")]
    public string Username {get; set; } = "";
    [Required, StringLength(150)]
    public string FullName {get; set; } = "";

    [Required, StringLength(100, MinimumLength = 12)]
    public string Password {get; set; } = "";
    [Required, Compare("Password")] 
    public string ConfirmPassword {get; set;} = "";
}

public class GoogleLoginRequest
{
    [Required]
    public string Credential {get; set;} = "";
}

public class LoginRequest
{
    [Required]
    public string Account { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public class ForgotPasswordRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email {get; set;} = "";
}

public class ResetPasswordRequest
{
    [Required]
    public string UserId {get; set;} ="";
    [Required]
    public string Token {get; set;} ="";
    [Required, StringLength(100, MinimumLength =12)]
    public string Password {get; set;} ="";
    [Required, Compare("Password")]
    public string ConfirmPassword {get; set;} ="";
}

public class ChangePasswordRequest
{
    [Required, StringLength(100, MinimumLength =12)]
    public string CurrentPassword { get; set;}="";
    [Required, StringLength(100, MinimumLength =12)]
    public string Password {get; set;} ="";
    [Required, Compare("Password")]
    public string ConfirmPassword {get; set;} ="";
}

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> userManager, HotelDbContext db, TokenService tokenService, EmailService emailService, IConfiguration config, SessionService sessionService) : ControllerBase
{
    [EnableRateLimiting("email")]
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email);
        if (user != null && user.EmailConfirmed)
        {
            await emailService.SendAsync(request.Email, "Thông báo", "<p>Bạn đã có tài khoản, chỉ cần đăng nhập</p>");
        }
        else
        {
            if (user == null)
            {
                user = new AppUser();
                user.UserName = request.Email;
                user.Email = request.Email;

                IdentityResult result = await userManager.CreateAsync(user);
                if (result.Succeeded == false)
                {
                    return BadRequest(new { code = "INVALID_REGISTRATION", errors = GetErrorCodes(result) });
                }
            }

            await SendConfirmationEmail(user);
        }
        return Ok(new { code = "EMAIL_SENT" });
    }

    [AllowAnonymous]
    [HttpPost("complete-registration")]
    public async Task<IActionResult> CompleteRegistration(CompleteRegistrationRequest request)
    {
        AppUser? user = await userManager.FindByIdAsync(request.UserId);

        if (user == null || user.EmailConfirmed)
        {
            return BadRequest(new {code = "INVALID_LINK"});
        }

        await using var tracsantion = await db.Database.BeginTransactionAsync();

        IdentityResult result = await userManager.ConfirmEmailAsync(user, request.Token);

        if (result.Succeeded == false)
        {
            return Conflict(new {code = "INVALID_LINK"});
        }

        user.FullName = request.FullName.Trim();
        result = await userManager.SetUserNameAsync(user, request.Username);
        if (result.Succeeded == false)
        {
            return Conflict(new { code = "USER_NAME_EXISTS" });
        }

        result = await userManager.AddPasswordAsync(user, request.Password) ;

        if (result.Succeeded == false)
        {
            return BadRequest(new{code = "INVALID_PASSWORD", errors = GetErrorCodes(result) });
        }

        await userManager.AddToRoleAsync(user, "Customer");

        await tracsantion.CommitAsync();

        return StatusCode(201);

    }

    [EnableRateLimiting("login")]
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        AppUser? user = await userManager.FindByNameAsync(request.Account);
        if (user == null)
        {
            user = await userManager.FindByEmailAsync(request.Account);
            if (user == null)
            {
                return Unauthorized(new { code = "INVALID_CREDENTIALS" });
            }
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
        return await CreateLoginResult(user, Guid.NewGuid().ToString());
    }
    
    [EnableRateLimiting("login")]
    [AllowAnonymous]
    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginRequest request)
    {
        GoogleJsonWebSignature.Payload payload;
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings();
            settings.Audience = new List<string> { config["Google:ClientId"]!};
            payload = await GoogleJsonWebSignature.ValidateAsync(request.Credential, settings);
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(new {code = "INVALID_GOOGLE_TOKEN"});
        }

        if (payload.EmailVerified == false)
        {
            return Unauthorized(new {code = "INVALID_GOOGLE_TOKEN"});
        }
        
        AppUser? user = await userManager.FindByLoginAsync("Google", payload.Subject);
        
        if (user == null)
        {
            
            user = await LinkGoogleAccount(payload); 
        }

        if (user == null)
        {
            return BadRequest(new {code = "GOOGLE_LOGIN_FAILED"});
        }

        bool isLocked = await userManager.IsLockedOutAsync(user);
        if (isLocked)
        {
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }

        return await CreateLoginResult(user, Guid.NewGuid().ToString());
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        string? refreshToken = Request.Cookies["refreshToken"];
        if (refreshToken == null)
        {
            return Unauthorized(new {code = "NOT_LOGGED_IN"});
        }

        RefreshToken? oldToken = await sessionService.UseAsync(refreshToken);
        if (oldToken == null)
        {
            return Unauthorized(new {code = "NOT_LOGGED_IN"});
        }

        AppUser? user = await userManager.FindByIdAsync(oldToken.UserId.ToString());
        if (user == null || user.LockReason != null)
        {
            return Unauthorized(new {code = "NOT_LOGGED_IN"});
        }
        return await CreateLoginResult(user, oldToken.SessionId);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        string? token = Request.Cookies["refreshToken"];
        if (token != null)
        {
            await sessionService.LogoutAsync(token);
        }
        CookieOptions options = new CookieOptions();
        options.Path = "/api/auth";
        Response.Cookies.Delete("refreshToken", options);
        return NoContent();
    }

    [EnableRateLimiting("email")]
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email);
        if (user != null || user.EmailConfirmed)
        {
            string token = await userManager.GeneratePasswordResetTokenAsync(user);
            string link = config["FrontendURL"] + "/complete-registration#userId=" + user.Id + "&token=" + Uri.EscapeDataString(token);
            string safeLink = WebUtility.HtmlEncode(link);
            string html = $"""
                <p>Xin chào, nếu bạn không phải là người yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này</p>
                <p>Đây là <a href="{safeLink}"> đặt mật khẩu, hãy chú ý</a> </p>
            """;
            await emailService.SendAsync(request.Email, "Cảnh báo", )
        }


    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        AppUser? user = await userManager.FindByIdAsync(request.UserId);
        if (user == null || user.EmailConfirmed)
        {
            return Unauthorized (new {code = "INVALID_CREDENTIALS"});
        }
        
        string? email = user.Email;
        IdentityResult result = await userManager.ResetPasswordAsync(user, request.Token, request.Password);
        if (result.Succeeded == false)
        {
            List<string> errorCodes = GetErrorCodes(result);
            if (errorCodes.Contains("InvalidToken"))
            {
                return BadRequest(new {code ="INVALID_LINK"});
            }
            return BadRequest (new {code = "INVALID_PASSWORD", errors = errorCodes});
        }

        if (user.LockReason == null)
        {
            await userManager.SetLockoutEndDateAsync(user, null);
        }
        await sessionService.RevokeAllAsync(user.Id);
        await emailService.SendAsync(email, "Cánh báo", "<p>Bạn đã đổi email thành công, bạn có thể đăng nhập lại</p>");
        return NoContent();       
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

    private static List<string> GetErrorCodes(IdentityResult result)
    {
        List<string> errorCodes = new List<string>();
        foreach(IdentityError error in result.Errors)
        {
            errorCodes.Add(error.Code);
        }
        return errorCodes;
    }

    private async Task<AppUser?> LinkGoogleAccount(GoogleJsonWebSignature.Payload payload)
    {
        await using var tracsantion = await db.Database.BeginTransactionAsync();
        AppUser? user = await userManager.FindByEmailAsync(payload.Email);
        IdentityResult result;
        
        if (user == null)
        {
            user = new AppUser();
            user.UserName = payload.Email;
            user.Email = payload.Email;
            user.EmailConfirmed = true;
            user.FullName = payload.Name ?? "";
            result = await userManager.CreateAsync(user);

            if (result.Succeeded == false)
            {
                return null;
            }

            await userManager.AddToRoleAsync(user, "Customer");
        }

        else if (user.EmailConfirmed == false)
        {
            user.EmailConfirmed = true;
            user.FullName = payload.Name ?? "";

            result = await userManager.UpdateAsync(user);

            if (result.Succeeded == false)
            {
                return null;
            }

            await userManager.AddToRoleAsync(user, "Customer");
        }

        result = await userManager.AddLoginAsync(user, new UserLoginInfo("Google", payload.Subject, "Google"));

        if (result.Succeeded == false)
        {
            return null;
        }
        await tracsantion.CommitAsync();
        return user;
    }

    private async Task SendConfirmationEmail(AppUser user)
    {
        string token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        string link = config["FrontendURL"] + "/complete-registration#userId=" + user.Id + "&token=" + Uri.EscapeDataString(token);
        string safeLink = WebUtility.HtmlEncode(link);

        string html = $"""
            <p>Bấm vào link dưới đây để đặt tên đăng nhập và mật khẩu:</p>
            <p><a href="{safeLink}">Hoàn tất đăng ký</a></p>
            <p>Link có hạn 1 giờ và chỉ dùng được một lần.</p>
        """;
        string titleRegistration = "Hoàn tất đăng ký";
        await emailService.SendAsync(user.Email!, titleRegistration, html);

    }

    private async Task<IActionResult> CreateLoginResult(AppUser user, string sessionId)
    {
        string refreshToken = await sessionService.CreateAsync(user.Id, sessionId);
        CookieOptions options = new CookieOptions();
        options.HttpOnly = true;
        options.Secure = true;
        options.SameSite = SameSiteMode.Strict;
        options.Path = "/api/auth";
        options.Expires = DateTimeOffset.UtcNow.AddDays(7);
        Response.Cookies.Append("refreshToken", refreshToken, options);

        IList<string> roles = await userManager.GetRolesAsync(user);
        string accessToken = tokenService.Create(user, roles);
        return Ok(new {accessToken});
    }

}