using System.Net;
using System.Net.Mail;

namespace Hotel.Api.Services;

public class EmailService(IConfiguration config)
{
    public async Task SendAsync(string toEmail, string subject, string html)
    {
        string host = config["Email:Host"]!;
        int port = int.Parse(config["Email:Port"]!);
        string fromEmail = config["Email:Address"]!;
        string password = config["Email:Password"]!;

        using MailMessage message = new MailMessage();
        message.From = new MailAddress(fromEmail, "Khách sạn TT TP");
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