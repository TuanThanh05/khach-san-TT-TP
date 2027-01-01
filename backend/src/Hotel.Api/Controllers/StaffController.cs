using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

namespace Hotel.Api.Controllers;

public class CreateStaffRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(150)]
    public string FullName { get; set; } = "";

    [Required, RegularExpression("^0[0-9]{9}$")]
    public string Phone { get; set; } = "";

    [Required, AllowedValues("Manager", "Receptionist", "Housekeeper")]
    public string Role { get; set; } = "";
}

public class ChangeRoleRequest
{
    [Required, AllowedValues("Manager", "Receptionist", "Housekeeper")]
    public string Role { get; set; } = "";
}

public class StaffResponse
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string Role { get; set; } = "";
    public bool IsLocked { get; set; }
    [JsonIgnore(Condition =JsonIgnoreCondition.WhenWritingNull)]
    public string? LockReason {get; set;}
}

[ApiController]
[Route("api/staff")]
[Authorize(Roles = "Admin,Manager")]
public class StaffController(
    UserManager<AppUser> userManager,
    HotelDbContext db,
    SessionService sessionService,
    AccountEmailService accountEmailService,
    AccountRuleService accountRuleService,
    AuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        List<string> visibleRoles = new List<string> { "Admin", "Receptionist", "Housekeeper" };
        if (User.IsInRole("Admin"))
        {
            visibleRoles.Add("Manager");
        }

        List<StaffResponse> staff = new List<StaffResponse>();
        foreach (string role in visibleRoles)
        {
            IList<AppUser> users = await userManager.GetUsersInRoleAsync(role);
            foreach (AppUser user in users)
            {
                StaffResponse item = new StaffResponse();
                item.Id = user.Id;
                item.FullName = user.FullName;
                item.Email = user.Email;
                item.Phone = user.PhoneNumber;
                item.Role = role;
                item.IsLocked = user.LockReason != null;
                item.LockReason = user.LockReason;
                staff.Add(item);
            }
        }

        return Ok(staff);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateStaffRequest request)
    {
        if (request.Role == "Manager" && User.IsInRole("Admin") == false)
        {
            return Forbid();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        if (request.Role == "Manager" && await accountRuleService.HasActiveManagerAsync())
        {
            return Conflict(new { code = "MANAGER_EXISTS" });
        }

        AppUser user = new AppUser();
        user.UserName = request.Email;
        user.Email = request.Email;
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.Phone;

        IdentityResult result = await userManager.CreateAsync(user);
        if (result.Succeeded == false)
        {
            return Conflict(new { code = "EMAIL_EXISTS" });
        }

        await userManager.AddToRoleAsync(user, request.Role);
        await auditService.LogAsync(new AuditLog
        {
            Category = "Security",
            Action = "CreateStaff",
            EntityName = "AppUser",
            EntityId = user.Id.ToString(),
            NewValues = JsonSerializer.Serialize(new { user.Email, user.FullName, request.Role })
        });
        await transaction.CommitAsync();

        bool emailSent = true;
        try
        {
            await accountEmailService.SendConfirmationAsync(user);
        }
        catch (SmtpException)
        {
            emailSent = false;
        }

        return StatusCode(201, new { id = user.Id, emailSent });
    }

    [HttpPut("{id}/role")]
    public async Task<IActionResult> ChangeRole(long id, ChangeRoleRequest request)
    {
        AppUser? user = await userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { code = "STAFF_NOT_FOUND" });
        }

        IList<string> roles = await userManager.GetRolesAsync(user);
        string? oldRole = roles.FirstOrDefault();
        if (oldRole != "Manager" && oldRole != "Receptionist" && oldRole != "Housekeeper")
        {
            return NotFound(new { code = "STAFF_NOT_FOUND" });
        }

        bool touchesManager = oldRole == "Manager" || request.Role == "Manager";
        if (touchesManager && User.IsInRole("Admin") == false)
        {
            return Forbid();
        }

        if (oldRole == request.Role)
        {
            return NoContent();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        if (request.Role == "Manager" && await accountRuleService.HasActiveManagerAsync())
        {
            return Conflict(new { code = "MANAGER_EXISTS" });
        }

        await userManager.RemoveFromRoleAsync(user, oldRole);
        await userManager.AddToRoleAsync(user, request.Role);
        await userManager.UpdateSecurityStampAsync(user);
        await sessionService.RevokeAllAsync(user.Id);
        await auditService.LogAsync(new AuditLog
        {
            Category = "Security",
            Action = "ChangeRole",
            EntityName = "AppUser",
            EntityId = user.Id.ToString(),
            OldValues = JsonSerializer.Serialize(new { user.Email, Role = oldRole }),
            NewValues = JsonSerializer.Serialize(new { user.Email, request.Role })
        });
        await transaction.CommitAsync();

        return NoContent();
    }
}
