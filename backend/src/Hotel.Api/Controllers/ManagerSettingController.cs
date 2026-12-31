using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class UpdateManagerSettingRequest
{
    [Range(1, 495)]
    public int TotalRooms { get; set; }

    [Required]
    public bool? AutoStartMaintenance { get; set; }

    [Required]
    public bool? AutoEndMaintenance { get; set; }
}

[ApiController]
[Route("api/manager-settings")]
[Authorize(Roles = "Manager")]
public class ManagerSettingController(HotelDbContext db, SettingService settingService, AuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        ManagerSetting setting = await settingService.GetManagerAsync();
        int usedRooms = await db.Room.CountAsync();

        return Ok(new { setting, usedRooms, remainingRooms = setting.TotalRooms - usedRooms });
    }

    [HttpPut]
    public async Task<IActionResult> Update(UpdateManagerSettingRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        int usedRooms = await db.Room.CountAsync();
        if (request.TotalRooms < usedRooms)
        {
            return Conflict(new { code = "TOTAL_ROOMS_TOO_SMALL", usedRooms });
        }

        ManagerSetting setting = await settingService.GetManagerAsync();
        string oldValues = JsonSerializer.Serialize(setting);

        setting.TotalRooms = request.TotalRooms;
        setting.AutoStartMaintenance = request.AutoStartMaintenance!.Value;
        setting.AutoEndMaintenance = request.AutoEndMaintenance!.Value;

        await db.SaveChangesAsync();
        await auditService.LogAsync(new AuditLog
        {
            Category = "Room",
            Action = "UpdateManagerSetting",
            EntityName = "ManagerSetting",
            EntityId = "1",
            OldValues = oldValues,
            NewValues = JsonSerializer.Serialize(setting)
        });
        await transaction.CommitAsync();

        return Ok(setting);
    }
}
