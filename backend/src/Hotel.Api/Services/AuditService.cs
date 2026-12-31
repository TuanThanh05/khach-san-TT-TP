using System.Security.Claims;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class AuditService(HotelDbContext db, IHttpContextAccessor httpContextAccessor)
{
    public async Task LogAsync(AuditLog log)
    {
        log.CreatedAt = DateTime.UtcNow;
        log.IsBusiness = log.Category != "Security" && log.Category != "Setting";
        log.Reason = Shorten(log.Reason, 500);

        HttpContext? context = httpContextAccessor.HttpContext;
        if (context != null)
        {
            if (log.UserId == null)
            {
                FillUser(log, context.User);
            }

            log.IpAddress = context.Connection.RemoteIpAddress?.ToString();
            log.UserAgent = Shorten(context.Request.Headers.UserAgent.ToString(), 300);
            log.RequestId = context.TraceIdentifier;
        }

        if (log.UserName == "")
        {
            log.UserName = "unknown";
        }

        db.AuditLog.Add(log);
        await db.SaveChangesAsync();
    }

    private static void FillUser(AuditLog log, ClaimsPrincipal user)
    {
        string? id = user.FindFirst("sub")?.Value;
        if (id == null)
        {
            return;
        }

        log.UserId = long.Parse(id);
        log.UserName = user.FindFirst("name")?.Value ?? "";
        log.UserEmail = user.FindFirst("email")?.Value;
        log.Role = user.FindFirst("role")?.Value;
    }

    private static string? Shorten(string? text, int maxLength)
    {
        if (text == null || text.Length <= maxLength)
        {
            return text;
        }

        return text.Substring(0, maxLength);
    }
}
