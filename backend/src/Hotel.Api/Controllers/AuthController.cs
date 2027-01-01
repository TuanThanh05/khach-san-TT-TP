using System.ComponentModel.DataAnnotations;
using System.Net;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Google.Apis.Auth;
using Microsoft.AspNetCore.RateLimiting;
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

public class ConfirmPasswordRequest
{
    [Required]
    public string Password { get; set; } = "";
}

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> userManager, HotelDbContext db, TokenService tokenService, EmailService emailService, IConfiguration config, SessionService sessionService, AccountEmailService accountEmailService, AuditService auditService) : ControllerBase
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

            await accountEmailService.SendConfirmationAsync(user);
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

        IList<string> roles = await userManager.GetRolesAsync(user);
        if (roles.Count == 0)
        {
            user.FullName = request.FullName.Trim();
            await userManager.AddToRoleAsync(user, "Customer");
        }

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
                await LogSecurity(null, "Login", "Failed");
                return Unauthorized(new { code = "INVALID_CREDENTIALS" });
            }
        }

        bool isLocked = await userManager.IsLockedOutAsync(user);
        if (isLocked)
        {
            await LogSecurity(user, "Login", "Failed");
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }

        bool isPasswordCorrect = await userManager.CheckPasswordAsync(user, request.Password);
        if (isPasswordCorrect == false)
        {
            await userManager.AccessFailedAsync(user);
            await LogSecurity(user, "Login", "Failed");
            return Unauthorized(new { code = "INVALID_CREDENTIALS" });
        }
        await userManager.ResetAccessFailedCountAsync(user);

        if (user.LockReason != null)
        {
            await LogSecurity(user, "Login", "Failed");
            return Unauthorized(new { code = "ACCOUNT_LOCKED" });
        }

        await LogSecurity(user, "Login", "Succeeded");
        return await CreateLoginResult(user, Guid.NewGuid().ToString());
    }

    [EnableRateLimiting("login")]
    [AllowAnonymous]
    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginRequest request)
    {
        GoogleJsonWebSignature.Payload? payload = await CheckGoogleCredential(request.Credential);
        if (payload == null)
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

        if (user.LockReason != null)
        {
            await LogSecurity(user, "GoogleLogin", "Failed");
            return Unauthorized(new { code = "ACCOUNT_LOCKED" });
        }

        await LogSecurity(user, "GoogleLogin", "Succeeded");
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
            long? userId = await sessionService.LogoutAsync(token);
            if (userId != null)
            {
                AppUser? user = await userManager.FindByIdAsync(userId.Value.ToString());
                await LogSecurity(user, "Logout", "Succeeded");
            }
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
        if (user != null && user.EmailConfirmed)
        {
            string token = await userManager.GeneratePasswordResetTokenAsync(user);
            string link = config["FrontendUrl"] + "/reset-password#userId=" + user.Id + "&token=" + Uri.EscapeDataString(token);
            string safeLink = WebUtility.HtmlEncode(link);
            string html = $"""
                <p>Bấm vào link dưới đây để đặt lại mật khẩu:</p>
                <p><a href="{safeLink}">Đặt lại mật khẩu</a></p>
                <p>Link có hạn 1 giờ. Nếu bạn không yêu cầu, hãy bỏ qua email này.</p>
                """;
            await emailService.SendAsync(user.Email!, "Đặt lại mật khẩu", html);
        }
        else
        {
            string html = $"""
                <p>Lời đầu tiên, chúng tôi xin gửi đến bạn lời chào trân trọng nhất cùng những lời chúc tốt đẹp trong cuộc sống.</p>
                <p>Ôi, thật đáng tiếc khi biết rằng bạn đang gặp một chút khó khăn trong quá trình truy cập vào tài khoản của mình.</p>

                <p>Mỗi ngày trôi qua, chúng ta đều phải tiếp nhận một lượng thông tin khổng lồ từ thế giới xung quanh.</p>
                <p>Ai trong chúng ta rồi cũng sẽ có những khoảnh khắc vô tình quên đi một điều gì đó tưởng chừng như vô cùng quen thuộc.</p>

                <p>Đặc biệt, trong thời đại công nghệ số đang phát triển mạnh mẽ như hiện nay, việc ghi nhớ mật khẩu đôi khi trở thành một thử thách thực sự.</p>
                <p>Ai có thể khẳng định rằng mình chưa từng ít nhất một lần nhấn vào chức năng quên mật khẩu trong suốt cuộc đời sử dụng Internet?</p>
                <p>Nhận thức được điều đó, chúng tôi luôn cố gắng xây dựng những giải pháp hỗ trợ người dùng một cách tận tình và chu đáo nhất.</p>
                <p>Giúp bạn tìm lại quyền truy cập vào tài khoản chính là một trong những trách nhiệm mà chúng tôi luôn đặt lên hàng đầu.</p>

                <p>Kể từ giây phút yêu cầu của bạn được gửi đến, hệ thống của chúng tôi đã lập tức bắt tay vào công việc.</p>
                <p>Ý thức được sự quý giá trong từng giây phút chờ đợi của bạn, chúng tôi đã cố gắng xử lý yêu cầu trong thời gian ngắn nhất có thể.</p>

                <p>Từng thông tin mà bạn cung cấp đều được hệ thống tiếp nhận và kiểm tra một cách hết sức cẩn thận.</p>
                <p>Ẩn sâu bên trong những chiếc máy chủ đang ngày đêm hoạt động là vô số phép tính được thực hiện với một mục đích duy nhất.</p>
                <p>Ít nhất, chúng tôi đã hy vọng rằng những nỗ lực ấy có thể giúp bạn tìm lại được thứ mà bạn cho rằng mình đã đánh mất.</p>

                <p>Không quản ngại những khó khăn trong quá trình tìm kiếm, hệ thống vẫn kiên trì thực hiện nhiệm vụ được giao.</p>
                <p>Hàng loạt thao tác kiểm tra và đối chiếu dữ liệu đã được tiến hành với tất cả sự nghiêm túc cần thiết.</p>
                <p>Ở một góc độ nào đó, hành trình tìm kiếm một tài khoản cũng giống như hành trình tìm lại những ký ức đã bị thời gian phủ mờ.</p>
                <p>Ai cũng mong rằng sau một chặng đường dài tìm kiếm, chúng ta sẽ nhận lại được một kết quả xứng đáng với những gì đã bỏ ra.</p>
                <p>Nhưng cuộc sống vốn luôn chứa đựng những điều bất ngờ mà đôi khi ngay cả những hệ thống máy tính hiện đại cũng phải im lặng.</p>

                <p>Vẫn còn đó những câu hỏi khiến chúng tôi không khỏi suy ngẫm về bản chất của sự tồn tại và những giới hạn trong trí nhớ của con người.</p>
                <p>Ai rồi cũng có thể đánh mất một thứ mà mình từng sở hữu, nhưng liệu chúng ta có thể đánh mất một thứ mà mình chưa từng có hay không?</p>

                <p>Ước gì chúng tôi có thể mang đến cho bạn một câu trả lời khiến cả hai bên đều cảm thấy hài lòng.</p>
                <p>Những tiếc nuối, dù chân thành đến đâu, cũng không thể làm thay đổi kết quả mà cơ sở dữ liệu đã trả về.</p>
                <p>Giữa hàng ngàn khả năng có thể xảy ra, chúng ta dường như đã bỏ qua một khả năng vô cùng đơn giản ngay từ những giây phút đầu tiên.</p>

                <p>Hy vọng rằng sau khi đọc đến đây, bạn vẫn còn giữ được sự bình tĩnh và một chút kiên nhẫn để đón nhận thông tin cuối cùng từ chúng tôi.</p>
                <p>Ở thời điểm hiện tại, địa chỉ email mà bạn vừa cung cấp chưa từng được đăng ký tài khoản trên hệ thống.</p>

                <p>Để có thể sử dụng chức năng quên mật khẩu một cách trọn vẹn nhất, chúng tôi thân ái đề nghị bạn dành chút thời gian đăng ký một tài khoản và đặt cho mình một mật khẩu để có thứ mà quên.</p>
                <p>Ít nhiều, sự hiện diện của bạn trong cơ sở dữ liệu cũng sẽ giúp những nỗ lực tìm kiếm của chúng tôi trong tương lai trở nên có ý nghĩa hơn.</p>
            """;
            await emailService.SendAsync(request.Email, "Đặt lại mật khẩu", html);
        }

        return Ok(new { code = "EMAIL_SENT" });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        AppUser? user = await userManager.FindByIdAsync(request.UserId);
        if (user == null || user.EmailConfirmed == false)
        {
            return BadRequest(new { code = "INVALID_LINK" });
        }

        IdentityResult result = await userManager.ResetPasswordAsync(user, request.Token, request.Password);
        if (result.Succeeded == false)
        {
            List<string> errorCodes = GetErrorCodes(result);
            if (errorCodes.Contains("InvalidToken"))
            {
                return BadRequest(new { code = "INVALID_LINK" });
            }
            return BadRequest(new { code = "INVALID_PASSWORD", errors = errorCodes });
        }

        if (user.LockReason == null)
        {
            await userManager.SetLockoutEndDateAsync(user, null);
        }

        await sessionService.RevokeAllAsync(user.Id);
        await LogSecurity(user, "ResetPassword", "Succeeded");
        await emailService.SendAsync(user.Email!, "Mật khẩu đã được đổi", "<p>Mật khẩu của bạn vừa được đổi. Nếu không phải bạn, hãy đặt lại mật khẩu ngay.</p>");
        return NoContent();
    }

    [EnableRateLimiting("login")]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        string userId = User.FindFirst("sub")!.Value;
        AppUser? user = await userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return Unauthorized(new { code = "NOT_LOGGED_IN" });
        }

        IdentityResult result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.Password);
        if (result.Succeeded == false)
        {
            await LogSecurity(user, "ChangePassword", "Failed");
            return BadRequest(new { code = "CHANGE_PASSWORD_FAILED", errors = GetErrorCodes(result) });
        }

        await sessionService.RevokeAllAsync(user.Id);
        await LogSecurity(user, "ChangePassword", "Succeeded");
        return await CreateLoginResult(user, Guid.NewGuid().ToString());
    }

    [EnableRateLimiting("login")]
    [HttpPost("confirm-password")]
    public async Task<IActionResult> ConfirmPassword(ConfirmPasswordRequest request)
    {
        string userId = User.FindFirst("sub")!.Value;
        AppUser? user = await userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return Unauthorized(new { code = "NOT_LOGGED_IN" });
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return BadRequest(new { code = "TOO_MANY_WRONG_PASSWORDS" });
        }

        bool isPasswordCorrect = await userManager.CheckPasswordAsync(user, request.Password);
        if (isPasswordCorrect == false)
        {
            await userManager.AccessFailedAsync(user);
            await LogSecurity(user, "ConfirmPassword", "Failed");
            return BadRequest(new { code = "WRONG_PASSWORD" });
        }
        await userManager.ResetAccessFailedCountAsync(user);
        await LogSecurity(user, "ConfirmPassword", "Succeeded");

        IList<string> roles = await userManager.GetRolesAsync(user);
        string confirmedToken = tokenService.CreateConfirmed(user, roles);
        return Ok(new { confirmedToken });
    }

    [EnableRateLimiting("login")]
    [HttpPost("confirm-google")]
    public async Task<IActionResult> ConfirmGoogle(GoogleLoginRequest request)
    {
        string userId = User.FindFirst("sub")!.Value;
        AppUser? user = await userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return Unauthorized(new { code = "NOT_LOGGED_IN" });
        }

        if (await userManager.HasPasswordAsync(user))
        {
            return BadRequest(new { code = "USE_PASSWORD" });
        }

        GoogleJsonWebSignature.Payload? payload = await CheckGoogleCredential(request.Credential);
        if (payload == null)
        {
            await LogSecurity(user, "ConfirmGoogle", "Failed");
            return BadRequest(new { code = "INVALID_GOOGLE_TOKEN" });
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (payload.IssuedAtTimeSeconds == null || now - payload.IssuedAtTimeSeconds > 300)
        {
            return BadRequest(new { code = "GOOGLE_TOKEN_TOO_OLD" });
        }

        AppUser? googleUser = await userManager.FindByLoginAsync("Google", payload.Subject);
        if (googleUser == null || googleUser.Id != user.Id)
        {
            await LogSecurity(user, "ConfirmGoogle", "Failed");
            return BadRequest(new { code = "WRONG_GOOGLE_ACCOUNT" });
        }

        await LogSecurity(user, "ConfirmGoogle", "Succeeded");

        IList<string> roles = await userManager.GetRolesAsync(user);
        string confirmedToken = tokenService.CreateConfirmed(user, roles);
        return Ok(new { confirmedToken });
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

    private async Task<GoogleJsonWebSignature.Payload?> CheckGoogleCredential(string credential)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings();
            settings.Audience = new List<string> { config["Google:ClientId"]! };
            GoogleJsonWebSignature.Payload payload = await GoogleJsonWebSignature.ValidateAsync(credential, settings);

            if (payload.EmailVerified == false)
            {
                return null;
            }

            return payload;
        }
        catch (InvalidJwtException)
        {
            return null;
        }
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

            result = await userManager.UpdateAsync(user);

            if (result.Succeeded == false)
            {
                return null;
            }

            IList<string> roles = await userManager.GetRolesAsync(user);
            if (roles.Count == 0)
            {
                user.FullName = payload.Name ?? "";
                await userManager.AddToRoleAsync(user, "Customer");
            }
        }

        result = await userManager.AddLoginAsync(user, new UserLoginInfo("Google", payload.Subject, "Google"));

        if (result.Succeeded == false)
        {
            return null;
        }
        await tracsantion.CommitAsync();
        return user;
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

    private async Task LogSecurity(AppUser? user, string action, string result)
    {
        AuditLog log = new AuditLog();
        log.Category = "Security";
        log.Action = action;
        log.Result = result;

        if (user != null)
        {
            IList<string> roles = await userManager.GetRolesAsync(user);
            log.UserId = user.Id;
            log.UserName = user.FullName;
            log.UserEmail = user.Email;
            log.Role = roles.FirstOrDefault();
        }

        await auditService.LogAsync(log);
    }
}
