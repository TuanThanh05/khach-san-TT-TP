using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class AssignRoomsRequest
{
    [Range(1, long.MaxValue)]
    public long RoomTierId { get; set; }

    [MaxLength(100)]
    public List<string>? RoomNumbers { get; set; }
}

public class UpdateRoomStatusRequest
{
    [Required]
    public bool? IsActive { get; set; }
}

[ApiController]
[Route("api/rooms")]
[Authorize(Roles = "Manager,Housekeeper")]
public class RoomController(HotelDbContext db, SettingService settingService, CheckInService checkInService, AuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(long? roomTierId)
    {
        IQueryable<Room> query = db.Room;
        if (roomTierId != null)
        {
            query = query.Where(x => x.RoomTierId == roomTierId);
        }

        var rooms = await query
            .OrderBy(x => x.Floor)
            .ThenBy(x => x.RoomNumber)
            .Select(x => new
            {
                id = x.Id,
                roomNumber = x.RoomNumber,
                floor = x.Floor,
                roomTierId = x.RoomTierId,
                roomTierName = x.RoomTier!.Name,
                cleaningStatus = x.CleaningStatus,
                condition = x.Condition,
                isActive = x.IsActive
            })
            .ToListAsync();

        return Ok(rooms);
    }

    [Authorize(Roles = "Manager")]
    [HttpPost("assign")]
    public async Task<IActionResult> Assign(AssignRoomsRequest request)
    {
        if (request.RoomNumbers == null || request.RoomNumbers.Count == 0)
        {
            return BadRequest(new { code = "NO_ROOMS" });
        }

        List<string> numbers = new List<string>();
        List<string> invalidNumbers = new List<string>();
        foreach (string? item in request.RoomNumbers)
        {
            string number = (item ?? "").Trim();
            if (IsValidRoomNumber(number) == false)
            {
                invalidNumbers.Add(number);
            }
            else if (numbers.Contains(number) == false)
            {
                numbers.Add(number);
            }
        }

        if (invalidNumbers.Count > 0)
        {
            return BadRequest(new { code = "INVALID_ROOM_NUMBER", roomNumbers = invalidNumbers });
        }

        bool tierExists = await db.RoomTier.AnyAsync(x => x.Id == request.RoomTierId);
        if (tierExists == false)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        List<string> created = new List<string>();
        List<string> moved = new List<string>();
        List<string> unchanged = new List<string>();

        foreach (string number in numbers)
        {
            Room? room = await db.Room.FirstOrDefaultAsync(x => x.RoomNumber == number);
            if (room == null)
            {
                room = new Room();
                room.RoomNumber = number;
                room.Floor = int.Parse(number) / 100;
                room.RoomTierId = request.RoomTierId;
                db.Room.Add(room);
                created.Add(number);
            }
            else if (room.RoomTierId != request.RoomTierId)
            {
                if (await checkInService.IsOccupiedAsync(room.Id))
                {
                    return Conflict(new { code = "ROOM_OCCUPIED", roomNumber = number });
                }

                room.RoomTierId = request.RoomTierId;
                moved.Add(number);
            }
            else
            {
                unchanged.Add(number);
            }
        }

        ManagerSetting setting = await settingService.GetManagerAsync();
        int usedRooms = await db.Room.CountAsync();
        int remainingRooms = setting.TotalRooms - usedRooms;
        if (created.Count > remainingRooms)
        {
            return Conflict(new { code = "NOT_ENOUGH_ROOMS", remainingRooms, newRooms = created.Count });
        }

        await db.SaveChangesAsync();
        await auditService.LogAsync(new AuditLog
        {
            Category = "Room",
            Action = "AssignRooms",
            EntityName = "RoomTier",
            EntityId = request.RoomTierId.ToString(),
            NewValues = JsonSerializer.Serialize(new { created, moved })
        });
        await transaction.CommitAsync();

        return Ok(new { created, moved, unchanged });
    }

    [Authorize(Roles = "Manager")]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(long id, UpdateRoomStatusRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Room WHERE Id = {0} FOR UPDATE", id);

        Room? room = await db.Room.FirstOrDefaultAsync(x => x.Id == id);
        if (room == null)
        {
            return NotFound(new { code = "ROOM_NOT_FOUND" });
        }

        if (request.IsActive == false && await checkInService.IsOccupiedAsync(id))
        {
            return Conflict(new { code = "ROOM_OCCUPIED" });
        }

        string oldValues = JsonSerializer.Serialize(new { room.RoomNumber, room.IsActive });
        room.IsActive = request.IsActive!.Value;
        string newValues = JsonSerializer.Serialize(new { room.RoomNumber, room.IsActive });

        await db.SaveChangesAsync();
        await auditService.LogAsync(new AuditLog
        {
            Category = "Room",
            Action = "UpdateRoomStatus",
            EntityName = "Room",
            EntityId = id.ToString(),
            OldValues = oldValues,
            NewValues = newValues
        });
        await transaction.CommitAsync();

        return NoContent();
    }

    private static bool IsValidRoomNumber(string number)
    {
        return Regex.IsMatch(number, "^[1-5](0[1-9]|[1-9][0-9])\\z");
    }
}
