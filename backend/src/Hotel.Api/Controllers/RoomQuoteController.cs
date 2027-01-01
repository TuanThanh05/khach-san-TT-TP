using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class RoomQuoteRequest
{
    public DateOnly? StartDate { get; set; }

    [Range(1, 365)]
    public int Nights { get; set; } = 1;

    [Range(1, 100)]
    public int Quantity { get; set; } = 1;
}

[ApiController]
[Route("api/room-tiers")]
[AllowAnonymous]
public class RoomQuoteController(
    HotelDbContext db,
    SettingService settingService,
    StayRuleService stayRuleService,
    PriceService priceService,
    AvailabilityService availabilityService) : ControllerBase
{
    [HttpGet("{id}/quote")]
    public async Task<IActionResult> GetQuote(long id, [FromQuery] RoomQuoteRequest request)
    {
        DateOnly startDate = request.StartDate ?? StayRuleService.GetToday();

        string? error = await stayRuleService.CheckAsync(startDate, request.Nights, request.Quantity);
        if (error != null)
        {
            return BadRequest(new { code = error });
        }

        RoomTier? tier = await db.RoomTier
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (tier == null)
        {
            return NotFound(new { code = "ROOM_TIER_NOT_FOUND" });
        }

        DateOnly endDate = startDate.AddDays(request.Nights);
        Setting setting = await settingService.GetAsync();
        ManagerSetting managerSetting = await settingService.GetManagerAsync();

        RoomAvailability availability = await availabilityService.LoadAsync(startDate, endDate);
        int availableRooms = availability.CountFreeRooms(id, startDate, request.Nights);

        List<NightPrice> nightPrices = await priceService.GetNightPricesAsync(tier, startDate, endDate);
        decimal totalPrice = BookingCalculator.GetTotal(nightPrices, request.Quantity);

        List<CancellationFee> fees = await db.CancellationFee.ToListAsync();
        DateTime checkInTime = BookingCalculator.GetCheckInTime(startDate, managerSetting.CheckInHour);
        List<CancellationStep> cancellationSteps = BookingCalculator.GetCancellationSteps(
            fees, checkInTime, DateTime.UtcNow, totalPrice, managerSetting.DepositPercent);

        return Ok(new
        {
            roomTier = tier,
            startDate,
            endDate,
            nights = request.Nights,
            quantity = request.Quantity,
            checkInHour = managerSetting.CheckInHour,
            checkOutHour = managerSetting.CheckOutHour,
            isAvailable = availableRooms >= request.Quantity,
            availableRooms,
            maxQuantity = Math.Min(availableRooms, setting.MaxRooms),
            nightPrices,
            totalPrice,
            tax = await GetTax(totalPrice),
            deposit = GetDeposit(totalPrice, managerSetting.DepositPercent),
            cancellationSteps
        });
    }

    private async Task<object?> GetTax(decimal totalPrice)
    {
        Tax? tax = await db.Tax.FirstOrDefaultAsync(x => x.IsActive);
        if (tax == null)
        {
            return null;
        }

        decimal amount = BookingCalculator.GetTaxAmount(totalPrice, tax.Percent);
        return new { name = tax.Name, percent = tax.Percent, amount, priceBeforeTax = totalPrice - amount };
    }

    private static object? GetDeposit(decimal totalPrice, int depositPercent)
    {
        if (BookingCalculator.CanPayDeposit(depositPercent) == false)
        {
            return null;
        }

        decimal amount = BookingCalculator.GetDeposit(totalPrice, depositPercent);
        return new { percent = depositPercent, amount, remaining = totalPrice - amount };
    }
}
