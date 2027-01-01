using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class SavePriceSeasonRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required]
    public DateOnly? StartDate { get; set; }

    [Required]
    public DateOnly? EndDate { get; set; }

    public bool IsIncrease { get; set; } = true;

    [Required, AllowedValues("Percent", "Amount")]
    public string Unit { get; set; } = "";

    [Range(1.0, 1000000000.0)]
    public decimal Value { get; set; }

    [Required, MinLength(1), MaxLength(50)]
    public List<long>? RoomTierIds { get; set; }
}

[ApiController]
[Route("api/price-seasons")]
[Authorize(Roles = "Manager")]
public class PriceSeasonController(HotelDbContext db, SettingService settingService, AuditService auditService) : ControllerBase
{
    private const decimal MaxIncreasePercent = 300;
    private const decimal MaxDecreasePercent = 90;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        List<PriceSeason> seasons = await db.PriceSeason
            .Include(x => x.Tiers)
            .OrderByDescending(x => x.StartDate)
            .ToListAsync();

        return Ok(seasons.Select(ToResponse));
    }

    [HttpPost]
    public async Task<IActionResult> Create(SavePriceSeasonRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        IActionResult? error = await Check(request, 0);
        if (error != null)
        {
            return error;
        }

        PriceSeason season = new PriceSeason();
        CopyValues(request, season);
        db.PriceSeason.Add(season);
        await db.SaveChangesAsync();
        await Log("CreatePriceSeason", season.Id, null, ToJson(season));
        await transaction.CommitAsync();

        return StatusCode(201, ToResponse(season));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(long id, SavePriceSeasonRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        PriceSeason? season = await db.PriceSeason.Include(x => x.Tiers).FirstOrDefaultAsync(x => x.Id == id);
        if (season == null)
        {
            return NotFound(new { code = "PRICE_SEASON_NOT_FOUND" });
        }

        IActionResult? error = await Check(request, id);
        if (error != null)
        {
            return error;
        }

        string oldValues = ToJson(season);
        CopyValues(request, season);
        await db.SaveChangesAsync();
        await Log("UpdatePriceSeason", id, oldValues, ToJson(season));
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(long id)
    {
        PriceSeason? season = await db.PriceSeason.Include(x => x.Tiers).FirstOrDefaultAsync(x => x.Id == id);
        if (season == null)
        {
            return NotFound(new { code = "PRICE_SEASON_NOT_FOUND" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.PriceSeason.Remove(season);
        await db.SaveChangesAsync();
        await Log("DeletePriceSeason", id, ToJson(season), null);
        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task<IActionResult?> Check(SavePriceSeasonRequest request, long currentId)
    {
        DateOnly start = request.StartDate!.Value;
        DateOnly end = request.EndDate!.Value;
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        if (end < start || end < today || end > today.AddYears(2))
        {
            return BadRequest(new { code = "INVALID_DATES" });
        }

        string? valueError = CheckValue(request);
        if (valueError != null)
        {
            return BadRequest(new { code = valueError });
        }

        string name = request.Name.Trim();
        bool nameExists = await db.PriceSeason.AnyAsync(x => x.Name == name && x.Id != currentId);
        if (nameExists)
        {
            return Conflict(new { code = "PRICE_SEASON_NAME_EXISTS" });
        }

        foreach (long tierId in request.RoomTierIds!.Distinct())
        {
            RoomTier? tier = await db.RoomTier.FirstOrDefaultAsync(x => x.Id == tierId);
            if (tier == null)
            {
                return NotFound(new { code = "ROOM_TIER_NOT_FOUND", roomTierId = tierId });
            }

            PriceSeason? overlap = await db.PriceSeason.FirstOrDefaultAsync(x =>
                x.Id != currentId &&
                x.StartDate <= end &&
                x.EndDate >= start &&
                x.Tiers.Any(t => t.RoomTierId == tierId));
            if (overlap != null)
            {
                return Conflict(new
                {
                    code = "PRICE_SEASON_OVERLAP",
                    roomTierName = tier.Name,
                    seasonName = overlap.Name,
                    startDate = overlap.StartDate,
                    endDate = overlap.EndDate
                });
            }

            bool isAmountDecrease = request.Unit == "Amount" && request.IsIncrease == false;
            decimal lowestPrice = Math.Min(tier.BasePrice, tier.WeekendPrice);
            if (isAmountDecrease && request.Value > lowestPrice * MaxDecreasePercent / 100)
            {
                return BadRequest(new { code = "DECREASE_TOO_LARGE", roomTierName = tier.Name });
            }
        }

        return null;
    }

    private static string? CheckValue(SavePriceSeasonRequest request)
    {
        if (request.Unit == "Amount")
        {
            return request.Value % 1000 == 0 ? null : "INVALID_AMOUNT";
        }

        decimal maxPercent = request.IsIncrease ? MaxIncreasePercent : MaxDecreasePercent;
        if (request.Value % 1 != 0 || request.Value > maxPercent)
        {
            return "INVALID_PERCENT";
        }

        return null;
    }

    private static void CopyValues(SavePriceSeasonRequest request, PriceSeason season)
    {
        season.Name = request.Name.Trim();
        season.StartDate = request.StartDate!.Value;
        season.EndDate = request.EndDate!.Value;
        season.IsIncrease = request.IsIncrease;
        season.Unit = request.Unit;
        season.Value = request.Value;

        List<long> tierIds = request.RoomTierIds!.Distinct().ToList();
        season.Tiers.RemoveAll(x => tierIds.Contains(x.RoomTierId) == false);
        foreach (long tierId in tierIds)
        {
            if (season.Tiers.Any(x => x.RoomTierId == tierId) == false)
            {
                season.Tiers.Add(new PriceSeasonTier { RoomTierId = tierId });
            }
        }
    }

    private static object ToResponse(PriceSeason season)
    {
        return new
        {
            id = season.Id,
            name = season.Name,
            startDate = season.StartDate,
            endDate = season.EndDate,
            isIncrease = season.IsIncrease,
            unit = season.Unit,
            value = season.Value,
            roomTierIds = season.Tiers.Select(x => x.RoomTierId)
        };
    }

    private static string ToJson(PriceSeason season)
    {
        return JsonSerializer.Serialize(ToResponse(season));
    }

    private async Task Log(string action, long id, string? oldValues, string? newValues)
    {
        AuditLog log = new AuditLog();
        log.Category = "Pricing";
        log.Action = action;
        log.EntityName = "PriceSeason";
        log.EntityId = id.ToString();
        log.OldValues = oldValues;
        log.NewValues = newValues;
        await auditService.LogAsync(log);
    }
}
