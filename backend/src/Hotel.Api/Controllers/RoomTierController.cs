using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class RoomTierInfoRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    [Range(1.0, 1000.0)]
    public decimal Area { get; set; }

    [Range(1, 20)]
    public int Capacity { get; set; }

    [Required, StringLength(100)]
    public string BedType { get; set; } = "";
}

public class CreateRoomTierRequest : RoomTierInfoRequest
{
    [Range(1000.0, 1000000000.0)]
    public decimal BasePrice { get; set; }

    [Range(1000.0, 1000000000.0)]
    public decimal WeekendPrice { get; set; }
}

public class UpdateRoomTierRequest : RoomTierInfoRequest
{
    public List<long>? ImageIds { get; set; }
}

public class UpdatePriceRequest
{
    [Range(1000.0, 1000000000.0)]
    public decimal BasePrice { get; set; }

    [Range(1000.0, 1000000000.0)]
    public decimal WeekendPrice { get; set; }
}

public class UpdateStatusRequest
{
    [Required]
    public bool? IsActive { get; set; }
}

[ApiController]
[Route("api/room-tiers")]
public class RoomTiersController(
    HotelDbContext db,
    AuditService auditService,
    PriceService priceService,
    SettingService settingService,
    CloudinaryService cloudinaryService) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        List<RoomTier> tiers = await db.RoomTier
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .Where(x => x.IsActive)
            .OrderBy(x => x.BasePrice)
            .ToListAsync();

        return Ok(tiers);
    }

    [AllowAnonymous]
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        RoomTier? tier = await db.RoomTier
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);

        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        return Ok(tier);
    }

    [AllowAnonymous]
    [HttpGet("{id}/prices")]
    public async Task<IActionResult> GetPrices(long id, [Required] DateOnly? from, [Required] DateOnly? to)
    {
        int nights = to!.Value.DayNumber - from!.Value.DayNumber;
        if (nights < 1 || nights > 62)
        {
            return BadRequest(new { code = "INVALID_DATES" });
        }

        RoomTier? tier = await db.RoomTier.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        return Ok(await priceService.GetNightPricesAsync(tier, from.Value, to.Value));
    }

    [Authorize(Roles = "Manager")]
    [HttpGet("manage")]
    public async Task<IActionResult> GetAllForManager()
    {
        List<RoomTier> tiers = await db.RoomTier
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .OrderBy(x => x.Name)
            .ToListAsync();

        return Ok(tiers);
    }

    [Authorize(Roles = "Manager")]
    [HttpPost]
    public async Task<IActionResult> Create(CreateRoomTierRequest request)
    {
        if (request.BasePrice % 1000 != 0 || request.WeekendPrice % 1000 != 0)
        {
            return BadRequest(new { code = "INVALID_PRICE" });
        }

        string name = request.Name.Trim();
        bool nameExists = await db.RoomTier.AnyAsync(x => x.Name == name);
        if (nameExists)
        {
            return Conflict(new { code = "ROOM_TIER_NAME_EXISTS" });
        }

        RoomTier tier = new RoomTier
        {
            Name = name,
            Description = request.Description,
            Area = request.Area,
            Capacity = request.Capacity,
            BedType = request.BedType.Trim(),
            BasePrice = request.BasePrice,
            WeekendPrice = request.WeekendPrice
        };

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.RoomTier.Add(tier);
        await db.SaveChangesAsync();
        await Log("Room", "CreateRoomTier", tier.Id, null, JsonSerializer.Serialize(tier));
        await transaction.CommitAsync();

        return StatusCode(201, tier);
    }

    [Authorize(Roles = "Manager")]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(long id, UpdateRoomTierRequest request)
    {
        RoomTier? tier = await db.RoomTier
            .Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        string name = request.Name.Trim();
        bool nameExists = await db.RoomTier.AnyAsync(x => x.Name == name && x.Id != id);
        if (nameExists)
        {
            return Conflict(new { code = "ROOM_TIER_NAME_EXISTS" });
        }

        string oldValues = JsonSerializer.Serialize(tier);

        tier.Name = name;
        tier.Description = request.Description;
        tier.Area = request.Area;
        tier.Capacity = request.Capacity;
        tier.BedType = request.BedType.Trim();

        List<RoomTierImage> removedImages = new List<RoomTierImage>();
        if (request.ImageIds != null)
        {
            foreach (RoomTierImage image in tier.Images.ToList())
            {
                int position = request.ImageIds.IndexOf(image.Id);
                if (position == -1)
                {
                    tier.Images.Remove(image);
                    removedImages.Add(image);
                }
                else
                {
                    image.SortOrder = position;
                }
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        await Log("Room", "UpdateRoomTier", id, oldValues, JsonSerializer.Serialize(tier));
        await transaction.CommitAsync();

        foreach (RoomTierImage image in removedImages)
        {
            await cloudinaryService.DeleteAsync(image.PublicId);
        }

        return NoContent();
    }

    [Authorize(Roles = "Manager")]
    [HttpPut("{id}/price")]
    public async Task<IActionResult> UpdatePrice(long id, UpdatePriceRequest request)
    {
        if (request.BasePrice % 1000 != 0 || request.WeekendPrice % 1000 != 0)
        {
            return BadRequest(new { code = "INVALID_PRICE" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        RoomTier? tier = await db.RoomTier.FirstOrDefaultAsync(x => x.Id == id);
        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        decimal lowestPrice = Math.Min(request.BasePrice, request.WeekendPrice);
        PriceSeason? badSeason = await db.PriceSeason.FirstOrDefaultAsync(x =>
            x.EndDate >= today &&
            x.IsIncrease == false &&
            x.Unit == "Amount" &&
            x.Value > lowestPrice * 90 / 100 &&
            x.Tiers.Any(t => t.RoomTierId == id));
        if (badSeason != null)
        {
            return Conflict(new { code = "PRICE_TOO_LOW_FOR_SEASON", seasonName = badSeason.Name });
        }

        string oldValues = JsonSerializer.Serialize(new { tier.Name, tier.BasePrice, tier.WeekendPrice });
        tier.BasePrice = request.BasePrice;
        tier.WeekendPrice = request.WeekendPrice;
        string newValues = JsonSerializer.Serialize(new { tier.Name, tier.BasePrice, tier.WeekendPrice });

        await db.SaveChangesAsync();
        await Log("Pricing", "UpdateRoomTierPrice", id, oldValues, newValues);
        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Roles = "Manager")]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(long id, UpdateStatusRequest request)
    {
        RoomTier? tier = await db.RoomTier.FirstOrDefaultAsync(x => x.Id == id);
        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        string oldValues = JsonSerializer.Serialize(new { tier.Name, tier.IsActive });
        tier.IsActive = request.IsActive!.Value;
        string newValues = JsonSerializer.Serialize(new { tier.Name, tier.IsActive });

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        await Log("Room", "UpdateRoomTierStatus", id, oldValues, newValues);
        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task Log(string category, string action, long tierId, string? oldValues, string? newValues)
    {
        AuditLog log = new AuditLog();
        log.Category = category;
        log.Action = action;
        log.EntityName = "RoomTier";
        log.EntityId = tierId.ToString();
        log.OldValues = oldValues;
        log.NewValues = newValues;
        await auditService.LogAsync(log);
    }
}
