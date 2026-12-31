using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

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
    AccountRuleService accountRuleService) : ControllerBase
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

        IdentityResult result = await userManager.DeleteAsync(user);
        if (result.Succeeded == false)
        {
            return Conflict(new { code = "DELETE_FAILED" });
        }

        return NoContent();
    }
}
