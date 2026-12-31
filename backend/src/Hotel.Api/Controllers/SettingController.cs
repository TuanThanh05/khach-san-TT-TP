using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class UpdateSettingRequest
{
    [Required, StringLength(150)]
    public string HotelName { get; set; } = "";

    [StringLength(300)]
    public string? Address { get; set; }

    [RegularExpression("^0[0-9]{9}$")]
    public string? Phone { get; set; }

    [EmailAddress, StringLength(256)]
    public string? Email { get; set; }

    [RegularExpression("^https://.+$"), StringLength(500)]
    public string? LogoUrl { get; set; }

    [RegularExpression("^[0-9]{10}(-[0-9]{3})?$")]
    public string? TaxCode { get; set; }

    [Required]
    public bool? IsBookingOpen { get; set; }

    [Range(10, 60)]
    public int HoldMinutes { get; set; }

    [Range(1, 90)]
    public int MaxNights { get; set; }

    [Range(1, 20)]
    public int MaxRooms { get; set; }

    [Range(30, 730)]
    public int MaxAdvanceDays { get; set; }

    [Required]
    public bool? IsVnpayEnabled { get; set; }

    [Required, StringLength(100), RegularExpression("^[^\\r\\n]+$")]
    public string EmailSenderName { get; set; } = "";

    [Range(1, 12)]
    public int CheckoutReminderHours { get; set; }
}

[ApiController]
[Route("api/settings")]
[Authorize(Roles = "Admin")]
public class SettingController(HotelDbContext db, SettingService settingService, AuditService auditService, IConfiguration config) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("public")]
    public async Task<IActionResult> GetPublic()
    {
        Setting setting = await settingService.GetAsync();

        return Ok(new
        {
            hotelName = setting.HotelName,
            address = setting.Address,
            phone = setting.Phone,
            email = setting.Email,
            logoUrl = setting.LogoUrl,
            isBookingOpen = setting.IsBookingOpen
        });
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        Setting setting = await settingService.GetAsync();
        bool isVnpayConfigured = string.IsNullOrEmpty(config["Vnpay:TmnCode"]) == false
            && string.IsNullOrEmpty(config["Vnpay:HashSecret"]) == false;

        return Ok(new { setting, isVnpayConfigured });
    }

    [HttpPut]
    public async Task<IActionResult> Update(UpdateSettingRequest request)
    {
        Setting setting = await settingService.GetAsync();
        string oldValues = JsonSerializer.Serialize(setting);

        setting.HotelName = request.HotelName.Trim();
        setting.Address = request.Address?.Trim();
        setting.Phone = request.Phone;
        setting.Email = request.Email;
        setting.LogoUrl = request.LogoUrl;
        setting.TaxCode = request.TaxCode;
        setting.IsBookingOpen = request.IsBookingOpen!.Value;
        setting.HoldMinutes = request.HoldMinutes;
        setting.MaxNights = request.MaxNights;
        setting.MaxRooms = request.MaxRooms;
        setting.MaxAdvanceDays = request.MaxAdvanceDays;
        setting.IsVnpayEnabled = request.IsVnpayEnabled!.Value;
        setting.EmailSenderName = request.EmailSenderName.Trim();
        setting.CheckoutReminderHours = request.CheckoutReminderHours;

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        await auditService.LogAsync(new AuditLog
        {
            Category = "Setting",
            Action = "UpdateSetting",
            EntityName = "Setting",
            EntityId = "1",
            OldValues = oldValues,
            NewValues = JsonSerializer.Serialize(setting)
        });
        await transaction.CommitAsync();

        return Ok(setting);
    }
}
