using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class UpdateProfileRequest
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = "";

    [Required, RegularExpression("^0[0-9]{9}$")]
    public string Phone { get; set; } = "";
}

[ApiController]
[Route("api/profile")]
public class ProfileController(UserManager<AppUser> userManager, HotelDbContext db, TokenService tokenService, AuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        AppUser? user = await GetCurrentUser();
        if (user == null)
        {
            return Unauthorized(new { code = "NOT_LOGGED_IN" });
        }

        bool hasPassword = await userManager.HasPasswordAsync(user);

        return Ok(new
        {
            userName = user.UserName,
            email = user.Email,
            fullName = user.FullName,
            phone = user.PhoneNumber,
            hasPassword
        });
    }

    [Authorize(Roles = "Customer", Policy = "Confirmed")]
    [HttpPut("customer")]
    public async Task<IActionResult> UpdateCustomer(UpdateProfileRequest request)
    {
        return await SaveProfile(request);
    }

    [Authorize(Roles = "Receptionist", Policy = "Confirmed")]
    [HttpPut("receptionist")]
    public async Task<IActionResult> UpdateReceptionist(UpdateProfileRequest request)
    {
        return await SaveProfile(request);
    }

    [Authorize(Roles = "Housekeeper", Policy = "Confirmed")]
    [HttpPut("housekeeper")]
    public async Task<IActionResult> UpdateHousekeeper(UpdateProfileRequest request)
    {
        return await SaveProfile(request);
    }

    [Authorize(Roles = "Manager", Policy = "Confirmed")]
    [HttpPut("manager")]
    public async Task<IActionResult> UpdateManager(UpdateProfileRequest request)
    {
        return await SaveProfile(request);
    }

    [Authorize(Roles = "Admin", Policy = "Confirmed")]
    [HttpPut("admin")]
    public async Task<IActionResult> UpdateAdmin(UpdateProfileRequest request)
    {
        return await SaveProfile(request);
    }

    private async Task<IActionResult> SaveProfile(UpdateProfileRequest request)
    {
        AppUser? user = await GetCurrentUser();
        if (user == null)
        {
            return Unauthorized(new { code = "NOT_LOGGED_IN" });
        }

        string oldValues = ToJson(user);
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.Phone;

        await using var transaction = await db.Database.BeginTransactionAsync();

        IdentityResult result = await userManager.UpdateAsync(user);
        if (result.Succeeded == false)
        {
            return Conflict(new { code = "UPDATE_PROFILE_FAILED" });
        }

        AuditLog log = new AuditLog();
        log.Category = "Security";
        log.Action = "UpdateProfile";
        log.EntityName = "AppUser";
        log.EntityId = user.Id.ToString();
        log.OldValues = oldValues;
        log.NewValues = ToJson(user);
        await auditService.LogAsync(log);

        await transaction.CommitAsync();

        IList<string> roles = await userManager.GetRolesAsync(user);
        string accessToken = tokenService.Create(user, roles);
        return Ok(new { accessToken });
    }

    private async Task<AppUser?> GetCurrentUser()
    {
        string userId = User.FindFirst("sub")!.Value;
        return await userManager.FindByIdAsync(userId);
    }

    private static string ToJson(AppUser user)
    {
        return JsonSerializer.Serialize(new { user.FullName, Phone = HidePhone(user.PhoneNumber) });
    }

    private static string? HidePhone(string? phone)
    {
        if (phone == null || phone.Length < 3)
        {
            return phone;
        }

        return "*******" + phone.Substring(phone.Length - 3);
    }
}
