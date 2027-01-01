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
    public string? Action { get; set; }
    public string? Role { get; set; }
    public string? IpAddress { get; set; }
 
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
 
    [Authorize(Roles = "Admin")]
    [HttpGet("actions")]
    public async Task<IActionResult> GetActions()
    {
        List<string> actions = await db.AuditLog
            .Select(x => x.Action)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();
 
        return Ok(actions);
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
 
        if (string.IsNullOrEmpty(filter.Action) == false)
        {
            query = query.Where(x => x.Action == filter.Action);
        }
 
        if (string.IsNullOrEmpty(filter.Role) == false)
        {
            query = query.Where(x => x.Role == filter.Role);
        }
 
        if (string.IsNullOrEmpty(filter.IpAddress) == false)
        {
            query = query.Where(x => x.IpAddress != null && x.IpAddress.StartsWith(filter.IpAddress));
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
 