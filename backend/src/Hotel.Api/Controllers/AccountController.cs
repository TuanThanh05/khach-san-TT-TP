using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class LockAccountRequest
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = "";
}

[ApiController]
[Route("api/accounts")]
[Authorize(Roles = "Admin,Manager")]
public class AccountController(
    UserManager<AppUser> userManager,
    HotelDbContext db,
    SessionService sessionService,
    AccountRuleService accountRuleService,
    AuditService auditService) : ControllerBase
{
    [HttpGet("customer")]
    public async Task<IActionResult> FindCustomer([Required, EmailAddress] string email)
    {
        AppUser? user = await userManager.FindByEmailAsync(email);
        if (user == null || await accountRuleService.GetRoleAsync(user) != "Customer")
        {
            return NotFound(new { code = "ACCOUNT_NOT_FOUND" });
        }

        return Ok(new
        {
            id = user.Id,
            fullName = user.FullName,
            email = user.Email,
            phone = user.PhoneNumber,
            isLocked = user.LockReason != null,
            lockReason = user.LockReason
        });
    }

    [Authorize(Policy = "Confirmed")]
    [HttpPost("{id}/lock")]
    public async Task<IActionResult> Lock(long id, LockAccountRequest request)
    {
        AppUser? user = await userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { code = "ACCOUNT_NOT_FOUND" });
        }

        string role = await accountRuleService.GetRoleAsync(user);
        if (accountRuleService.CanLock(User.IsInRole("Admin"), role) == false)
        {
            return Forbid();
        }

        if (user.LockReason != null)
        {
            return Conflict(new { code = "ALREADY_LOCKED" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        user.LockReason = request.Reason.Trim();
        await userManager.UpdateSecurityStampAsync(user);
        await sessionService.RevokeAllAsync(user.Id);
        await auditService.LogAsync(new AuditLog
        {
            Category = "Security",
            Action = "LockAccount",
            EntityName = "AppUser",
            EntityId = user.Id.ToString(),
            Reason = user.LockReason,
            OldValues = JsonSerializer.Serialize(new { user.Email, Role = role })
        });
        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Policy = "Confirmed")]
    [HttpPost("{id}/unlock")]
    public async Task<IActionResult> Unlock(long id)
    {
        AppUser? user = await userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { code = "ACCOUNT_NOT_FOUND" });
        }

        string role = await accountRuleService.GetRoleAsync(user);
        if (accountRuleService.CanLock(User.IsInRole("Admin"), role) == false)
        {
            return Forbid();
        }

        if (user.LockReason == null)
        {
            return Conflict(new { code = "NOT_LOCKED" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        if (role == "Manager" && await accountRuleService.HasActiveManagerAsync())
        {
            return Conflict(new { code = "MANAGER_EXISTS" });
        }

        user.LockReason = null;
        await userManager.UpdateAsync(user);
        await auditService.LogAsync(new AuditLog
        {
            Category = "Security",
            Action = "UnlockAccount",
            EntityName = "AppUser",
            EntityId = user.Id.ToString(),
            OldValues = JsonSerializer.Serialize(new { user.Email, Role = role })
        });
        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin", Policy = "Confirmed")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(long id)
    {
        AppUser? user = await userManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return NotFound(new { code = "ACCOUNT_NOT_FOUND" });
        }

        string role = await accountRuleService.GetRoleAsync(user);
        if (role == "Admin" || role == "Customer")
        {
            return Forbid();
        }

        bool hasWork = await db.AuditLog.AnyAsync(x => x.UserId == id && x.IsBusiness);
        if (hasWork && user.LockReason == null)
        {
            return Conflict(new { code = "MUST_LOCK_FIRST" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        IdentityResult result = await userManager.DeleteAsync(user);
        if (result.Succeeded == false)
        {
            return Conflict(new { code = "DELETE_FAILED" });
        }

        await auditService.LogAsync(new AuditLog
        {
            Category = "Security",
            Action = "DeleteAccount",
            EntityName = "AppUser",
            EntityId = user.Id.ToString(),
            OldValues = JsonSerializer.Serialize(new { user.Email, user.FullName, Role = role })
        });
        await transaction.CommitAsync();

        return NoContent();
    }
}
