using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class CustomerFilter
{
    [StringLength(100)]
    public string? Search { get; set; }

    [Range(1, 100000)]
    public int Page { get; set; } = 1;
}

public class CustomerResponse
{
    public long Id { get; set; }
    public string? UserName { get; set; }
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsLocked { get; set; }
    public string? LockReason { get; set; }
}

[ApiController]
[Route("api/customers")]
[Authorize(Roles = "Admin")]
public class CustomerController(HotelDbContext db) : ControllerBase
{
    private const int PageSize = 20;
    private const long CustomerRoleId = 1;

    [HttpGet("count")]
    public async Task<IActionResult> Count()
    {
        int total = await GetCustomers().CountAsync();
        return Ok(new { total });
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] CustomerFilter filter)
    {
        IQueryable<AppUser> query = GetCustomers();

        if (string.IsNullOrWhiteSpace(filter.Search) == false)
        {
            string search = filter.Search.Trim();
            query = query.Where(x =>
                x.FullName.Contains(search) ||
                x.Email!.Contains(search) ||
                x.UserName!.Contains(search));
        }

        int total = await query.CountAsync();
        List<AppUser> users = await query
            .OrderByDescending(x => x.Id)
            .Skip((filter.Page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        List<CustomerResponse> items = new List<CustomerResponse>();
        foreach (AppUser user in users)
        {
            items.Add(ToResponse(user));
        }

        return Ok(new { total, page = filter.Page, pageSize = PageSize, items });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        AppUser? user = await GetCustomers().FirstOrDefaultAsync(x => x.Id == id);
        if (user == null)
        {
            return NotFound(new { code = "CUSTOMER_NOT_FOUND" });
        }

        return Ok(ToResponse(user));
    }

    private IQueryable<AppUser> GetCustomers()
    {
        return db.Users.Where(x => db.UserRoles.Any(r => r.UserId == x.Id && r.RoleId == CustomerRoleId));
    }

    private static CustomerResponse ToResponse(AppUser user)
    {
        CustomerResponse response = new CustomerResponse();
        response.Id = user.Id;
        response.UserName = user.UserName;
        response.FullName = user.FullName;
        response.Email = user.Email;
        response.Phone = user.PhoneNumber;
        response.CreatedAt = DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc);
        response.IsLocked = user.LockReason != null;
        response.LockReason = user.LockReason;
        return response;
    }
}
