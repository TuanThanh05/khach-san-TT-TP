using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class RoomSearchRequest
{
    [MaxLength(50)]
    public List<long>? RoomTierIds { get; set; }

    public DateOnly? StartDate { get; set; }

    [Range(1, 365)]
    public int Nights { get; set; } = 1;
}

[ApiController]
[Route("api/room-search")]
[AllowAnonymous]
public class RoomSearchController(HotelDbContext db, SettingService settingService, RoomSearchService roomSearchService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] RoomSearchRequest request)
    {
        Setting setting = await settingService.GetAsync();
        ManagerSetting managerSetting = await settingService.GetManagerAsync();

        if (setting.IsBookingOpen == false)
        {
            return Conflict(new { code = "BOOKING_CLOSED" });
        }

        if (request.Nights > setting.MaxNights)
        {
            return BadRequest(new { code = "TOO_MANY_NIGHTS", maxNights = setting.MaxNights });
        }

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        DateOnly lastStartDate = today.AddDays(managerSetting.MaxAdvanceDays);
        if (request.StartDate < today || request.StartDate > lastStartDate)
        {
            return BadRequest(new { code = "INVALID_START_DATE", firstDate = today, lastDate = lastStartDate });
        }

        List<RoomTier> tiers = await db.RoomTier
            .Include(x => x.Images)
            .Where(x => x.IsActive)
            .ToListAsync();

        List<long> selectedIds = new List<long>();
        if (request.RoomTierIds != null)
        {
            selectedIds = request.RoomTierIds.Distinct().ToList();
        }

        foreach (long id in selectedIds)
        {
            if (tiers.Any(x => x.Id == id) == false)
            {
                return NotFound(new { code = "ROOM_TIER_NOT_FOUND", roomTierId = id });
            }
        }

        if (selectedIds.Count > 0 && request.StartDate == null)
        {
            List<RoomTier> selectedTiers = tiers.Where(x => selectedIds.Contains(x.Id)).ToList();
            List<TierDateSuggestion> suggestions = await roomSearchService.FindDatesAsync(selectedTiers, request.Nights, today, lastStartDate);
            return Ok(new { type = "Dates", nights = request.Nights, suggestions });
        }

        DateOnly startDate = request.StartDate ?? today;
        List<RoomSearchItem> rooms = await roomSearchService.SearchAsync(tiers, selectedIds, startDate, request.Nights, today, lastStartDate);

        return Ok(new
        {
            type = "Rooms",
            startDate,
            endDate = startDate.AddDays(request.Nights),
            nights = request.Nights,
            rooms
        });
    }
}
