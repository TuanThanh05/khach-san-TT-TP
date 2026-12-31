using System.Net;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Hotel.Api.Services;

public class AccountEmailService(UserManager<AppUser> userManager, EmailService emailService, IConfiguration config)
{
    public async Task SendConfirmationAsync(AppUser user)
    {
        string token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        string link = config["FrontendUrl"] + "/complete-registration#userId=" + user.Id + "&token=" + Uri.EscapeDataString(token);
        string safeLink = WebUtility.HtmlEncode(link);

        string html = $"""
            <p>Bấm vào link dưới đây để đặt tên đăng nhập và mật khẩu:</p>
            <p><a href="{safeLink}">Hoàn tất đăng ký</a></p>
            <p>Link có hạn 1 giờ và chỉ dùng được một lần.</p>
            """;

        await emailService.SendAsync(user.Email!, "Hoàn tất đăng ký", html);
    }
}
