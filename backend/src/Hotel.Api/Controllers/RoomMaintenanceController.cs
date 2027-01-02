using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class RoomReasonRequest
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = "";
}

public class RoomNoteRequest
{
    [StringLength(500)]
    public string? Note { get; set; }
}

[ApiController]
[Route("api/rooms")]
[Authorize(Roles = "Manager,Housekeeper")]
public class RoomMaintenanceController(HotelDbContext db, SettingService settingService, CheckInService checkInService, AuditService auditService) : ControllerBase
{
    private const string Normal = "Normal";
    private const string HasIssue = "HasIssue";
    private const string Maintenance = "Maintenance";

    [HttpGet("issues")]
    public async Task<IActionResult> GetRoomsWithIssue()
    {
        List<Room> rooms = await db.Room
            .Where(x => x.Condition != Normal)
            .OrderBy(x => x.RoomNumber)
            .ToListAsync();

        List<object> result = new List<object>();
        foreach (Room room in rooms)
        {
            RoomConditionLog? lastLog = await db.RoomConditionLog
                .Where(x => x.RoomId == room.Id)
                .OrderByDescending(x => x.Id)
                .FirstOrDefaultAsync();

            result.Add(new
            {
                id = room.Id,
                roomNumber = room.RoomNumber,
                floor = room.Floor,
                condition = room.Condition,
                lastLog = lastLog == null ? null : ToResponse(lastLog)
            });
        }

        return Ok(result);
    }

    [HttpGet("{id}/condition-logs")]
    public async Task<IActionResult> GetLogs(long id)
    {
        bool roomExists = await db.Room.AnyAsync(x => x.Id == id);
        if (roomExists == false)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        List<RoomConditionLog> logs = await db.RoomConditionLog
            .Where(x => x.RoomId == id)
            .OrderByDescending(x => x.Id)
            .Take(50)
            .ToListAsync();

        return Ok(logs.Select(ToResponse));
    }

    [Authorize(Roles = "Housekeeper")]
    [HttpPost("{id}/report-issue")]
    public async Task<IActionResult> ReportIssue(long id, RoomReasonRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        Room? room = await LockRoom(id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (room.Condition == Maintenance)
        {
            return Conflict(new { code = "ROOM_IN_MAINTENANCE" });
        }

        ManagerSetting setting = await settingService.GetManagerAsync();
        string newCondition = HasIssue;
        bool isOccupied = await checkInService.IsOccupiedAsync(id);
        if (setting.AutoStartMaintenance && isOccupied == false)
        {
            newCondition = Maintenance;
        }

        await ChangeCondition(room, newCondition, "ReportIssue", request.Reason);
        await transaction.CommitAsync();

        return Ok(new { condition = room.Condition });
    }

    [Authorize(Roles = "Housekeeper")]
    [HttpPost("{id}/dismiss-issue")]
    public async Task<IActionResult> DismissIssue(long id, RoomNoteRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        Room? room = await LockRoom(id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (room.Condition != HasIssue)
        {
            return Conflict(new { code = "ROOM_HAS_NO_ISSUE" });
        }

        await ChangeCondition(room, Normal, "DismissIssue", request.Note);
        await transaction.CommitAsync();

        return Ok(new { condition = room.Condition });
    }

    [Authorize(Roles = "Housekeeper")]
    [HttpPost("{id}/report-fixed")]
    public async Task<IActionResult> ReportFixed(long id, RoomNoteRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        Room? room = await LockRoom(id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (room.Condition != Maintenance)
        {
            return Conflict(new { code = "ROOM_NOT_IN_MAINTENANCE" });
        }

        ManagerSetting setting = await settingService.GetManagerAsync();
        string newCondition = Maintenance;
        if (setting.AutoEndMaintenance)
        {
            newCondition = Normal;
            room.CleaningStatus = "Clean";
        }

        await ChangeCondition(room, newCondition, "ReportFixed", request.Note);
        await transaction.CommitAsync();

        return Ok(new { condition = room.Condition });
    }

    [Authorize(Roles = "Manager")]
    [HttpPost("{id}/start-maintenance")]
    public async Task<IActionResult> StartMaintenance(long id, RoomReasonRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        Room? room = await LockRoom(id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (room.Condition == Maintenance)
        {
            return Conflict(new { code = "ROOM_IN_MAINTENANCE" });
        }

        if (await checkInService.IsOccupiedAsync(id))
        {
            return Conflict(new { code = "ROOM_OCCUPIED" });
        }

        await ChangeCondition(room, Maintenance, "StartMaintenance", request.Reason);
        await transaction.CommitAsync();

        return Ok(new { condition = room.Condition });
    }

    [Authorize(Roles = "Manager")]
    [HttpPost("{id}/end-maintenance")]
    public async Task<IActionResult> EndMaintenance(long id, RoomReasonRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        Room? room = await LockRoom(id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (room.Condition != Maintenance)
        {
            return Conflict(new { code = "ROOM_NOT_IN_MAINTENANCE" });
        }

        room.CleaningStatus = "Clean";
        await ChangeCondition(room, Normal, "EndMaintenance", request.Reason);
        await transaction.CommitAsync();

        return Ok(new { condition = room.Condition });
    }

    private async Task<Room?> LockRoom(long id)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", id);
        return await db.Room.FirstOrDefaultAsync(x => x.Id == id);
    }

    private async Task ChangeCondition(Room room, string newCondition, string action, string? reason)
    {
        string oldCondition = room.Condition;
        room.Condition = newCondition;

        RoomConditionLog log = new RoomConditionLog();
        log.RoomId = room.Id;
        log.Action = action;
        log.IsFromHousekeeper = User.IsInRole("Housekeeper");
        log.Reason = reason?.Trim();
        log.OldCondition = oldCondition;
        log.NewCondition = newCondition;
        log.UserId = long.Parse(User.FindFirst("sub")!.Value);
        log.UserName = User.FindFirst("name")?.Value ?? "";
        log.CreatedAt = DateTime.UtcNow;
        db.RoomConditionLog.Add(log);
        await db.SaveChangesAsync();

        AuditLog auditLog = new AuditLog();
        auditLog.Category = "Room";
        auditLog.Action = action;
        auditLog.EntityName = "Room";
        auditLog.EntityId = room.Id.ToString();
        auditLog.Reason = log.Reason;
        auditLog.OldValues = JsonSerializer.Serialize(new { room.RoomNumber, Condition = oldCondition });
        auditLog.NewValues = JsonSerializer.Serialize(new { room.RoomNumber, Condition = newCondition });
        await auditService.LogAsync(auditLog);
    }

    private static object ToResponse(RoomConditionLog log)
    {
        return new
        {
            id = log.Id,
            action = log.Action,
            isFromHousekeeper = log.IsFromHousekeeper,
            reason = log.Reason,
            oldCondition = log.OldCondition,
            newCondition = log.NewCondition,
            userName = log.UserName,
            createdAt = DateTime.SpecifyKind(log.CreatedAt, DateTimeKind.Utc)
        };
    }
}
