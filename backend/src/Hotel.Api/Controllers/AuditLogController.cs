using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class AuditLogFilter
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Email { get; set; }
    public string? Category { get; set; }
    public string? Result { get; set; }

    [Range(1, 100000)]
    public int Page { get; set; } = 1;
}

[ApiController]
[Route("api/audit-logs")]
public class AuditLogController(HotelDbContext db) : ControllerBase
{
    private const int PageSize = 20;
    private const int VietnamOffset = 7;

    [Authorize(Roles = "Admin")]
    [HttpGet("system")]
    public async Task<IActionResult> GetSystem([FromQuery] AuditLogFilter filter)
    {
        IQueryable<AuditLog> query = db.AuditLog.Where(x => x.IsBusiness == false);
        return await Search(query, filter);
    }

    [Authorize(Roles = "Admin,Manager")]
    [HttpGet("business")]
    public async Task<IActionResult> GetBusiness([FromQuery] AuditLogFilter filter)
    {
        IQueryable<AuditLog> query = db.AuditLog.Where(x => x.IsBusiness);
        return await Search(query, filter);
    }

    private async Task<IActionResult> Search(IQueryable<AuditLog> query, AuditLogFilter filter)
    {
        if (filter.From != null)
        {
            DateTime from = filter.From.Value.ToDateTime(TimeOnly.MinValue).AddHours(-VietnamOffset);
            query = query.Where(x => x.CreatedAt >= from);
        }

        if (filter.To != null)
        {
            DateTime to = filter.To.Value.ToDateTime(TimeOnly.MinValue).AddDays(1).AddHours(-VietnamOffset);
            query = query.Where(x => x.CreatedAt < to);
        }

        if (string.IsNullOrEmpty(filter.Email) == false)
        {
            query = query.Where(x => x.UserEmail == filter.Email);
        }

        if (string.IsNullOrEmpty(filter.Category) == false)
        {
            query = query.Where(x => x.Category == filter.Category);
        }

        if (string.IsNullOrEmpty(filter.Result) == false)
        {
            query = query.Where(x => x.Result == filter.Result);
        }

        int total = await query.CountAsync();
        List<AuditLog> items = await query
            .OrderByDescending(x => x.Id)
            .Skip((filter.Page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        foreach (AuditLog item in items)
        {
            item.CreatedAt = DateTime.SpecifyKind(item.CreatedAt, DateTimeKind.Utc);
        }

        return Ok(new { total, page = filter.Page, pageSize = PageSize, items });
    }
}
