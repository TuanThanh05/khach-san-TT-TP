using System.Net;
using System.Net.Mail;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class EmailService(IConfiguration config, SettingService settingService)
{
    public async Task SendAsync(string toEmail, string subject, string html)
    {
        string host = config["Email:Host"]!;
        int port = int.Parse(config["Email:Port"]!);
        string fromEmail = config["Email:Address"]!;
        string password = config["Email:Password"]!;

        Setting setting = await settingService.GetAsync();

        using MailMessage message = new MailMessage();
        message.From = new MailAddress(fromEmail, setting.EmailSenderName);
        message.To.Add(toEmail);
        message.Subject = subject;
        message.Body = html;
        message.IsBodyHtml = true;

        using SmtpClient client = new SmtpClient(host, port);
        client.EnableSsl = true;
        client.Credentials = new NetworkCredential(fromEmail, password);
        await client.SendMailAsync(message);
    }

}