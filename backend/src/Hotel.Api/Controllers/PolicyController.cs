using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class UpdateDepositRequest
{
    [Required, Range(0, 100)]
    public int? Percent { get; set; }
}

public class UpdateAdvanceDaysRequest
{
    [Range(1, 365)]
    public int MaxAdvanceDays { get; set; }
}

public class LateFeeRequest
{
    [Range(0, 23)]
    public int FromHour { get; set; }

    [Range(1, 24)]
    public int ToHour { get; set; }

    [Range(1, 100)]
    public int Percent { get; set; }
}

public class UpdateStayTimeRequest
{
    [Range(1, 23)]
    public int CheckInHour { get; set; }

    [Range(1, 23)]
    public int CheckOutHour { get; set; }

    [Required, MaxLength(10)]
    public List<LateFeeRequest>? LateFees { get; set; }
}

public class CancellationFeeRequest
{
    [Required, Range(0, 720)]
    public int? MinHours { get; set; }

    [Required, Range(0, 100)]
    public int? Percent { get; set; }
}

public class UpdateCancellationRequest
{
    [Required, MinLength(1), MaxLength(10)]
    public List<CancellationFeeRequest>? Fees { get; set; }
}

[ApiController]
[Route("api/policies")]
[Authorize(Roles = "Manager")]
public class PolicyController(HotelDbContext db, SettingService settingService, AuditService auditService) : ControllerBase
{
    private const int DepositStep = 5;

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        ManagerSetting setting = await settingService.GetManagerAsync();
        List<LateCheckoutFee> lateFees = await db.LateCheckoutFee.OrderBy(x => x.FromHour).ToListAsync();
        List<CancellationFee> cancellationFees = await db.CancellationFee.OrderByDescending(x => x.MinHours).ToListAsync();
        Tax? tax = await db.Tax.FirstOrDefaultAsync(x => x.IsActive);

        return Ok(new
        {
            depositPercent = setting.DepositPercent,
            checkInHour = setting.CheckInHour,
            checkOutHour = setting.CheckOutHour,
            maxAdvanceDays = setting.MaxAdvanceDays,
            lateFees,
            cancellationFees,
            tax
        });
    }

    [HttpGet("deposit-options")]
    public IActionResult GetDepositOptions()
    {
        List<int> options = new List<int>();
        for (int percent = 0; percent <= 100; percent += DepositStep)
        {
            options.Add(percent);
        }

        return Ok(options);
    }

    [HttpPut("deposit")]
    public async Task<IActionResult> UpdateDeposit(UpdateDepositRequest request)
    {
        int percent = request.Percent!.Value;
        if (percent % DepositStep != 0)
        {
            return BadRequest(new { code = "INVALID_DEPOSIT_PERCENT" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        ManagerSetting setting = await settingService.GetManagerAsync();
        string oldValues = JsonSerializer.Serialize(new { setting.DepositPercent });
        setting.DepositPercent = percent;
        string newValues = JsonSerializer.Serialize(new { setting.DepositPercent });

        await db.SaveChangesAsync();
        await Log("UpdateDeposit", oldValues, newValues);
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpPut("advance-days")]
    public async Task<IActionResult> UpdateAdvanceDays(UpdateAdvanceDaysRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        ManagerSetting setting = await settingService.GetManagerAsync();
        string oldValues = JsonSerializer.Serialize(new { setting.MaxAdvanceDays });
        setting.MaxAdvanceDays = request.MaxAdvanceDays;
        string newValues = JsonSerializer.Serialize(new { setting.MaxAdvanceDays });

        await db.SaveChangesAsync();
        await Log("UpdateAdvanceDays", oldValues, newValues);
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpPut("stay-time")]
    public async Task<IActionResult> UpdateStayTime(UpdateStayTimeRequest request)
    {
        if (request.CheckOutHour >= request.CheckInHour)
        {
            return BadRequest(new { code = "INVALID_STAY_TIME" });
        }

        List<LateFeeRequest> newFees = request.LateFees!.OrderBy(x => x.FromHour).ToList();
        string? error = CheckLateFees(newFees, request.CheckOutHour);
        if (error != null)
        {
            return BadRequest(new { code = error });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        ManagerSetting setting = await settingService.GetManagerAsync();
        List<LateCheckoutFee> oldFees = await db.LateCheckoutFee.OrderBy(x => x.FromHour).ToListAsync();
        string oldValues = JsonSerializer.Serialize(new { setting.CheckInHour, setting.CheckOutHour, LateFees = oldFees });

        setting.CheckInHour = request.CheckInHour;
        setting.CheckOutHour = request.CheckOutHour;

        db.LateCheckoutFee.RemoveRange(oldFees);
        foreach (LateFeeRequest item in newFees)
        {
            LateCheckoutFee fee = new LateCheckoutFee();
            fee.FromHour = item.FromHour;
            fee.ToHour = item.ToHour;
            fee.Percent = item.Percent;
            db.LateCheckoutFee.Add(fee);
        }

        await db.SaveChangesAsync();
        await Log("UpdateStayTime", oldValues, JsonSerializer.Serialize(request));
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpPut("cancellation")]
    public async Task<IActionResult> UpdateCancellation(UpdateCancellationRequest request)
    {
        List<CancellationFeeRequest> newFees = request.Fees!.OrderByDescending(x => x.MinHours).ToList();
        string? error = CheckCancellationFees(newFees);
        if (error != null)
        {
            return BadRequest(new { code = error });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        List<CancellationFee> oldFees = await db.CancellationFee.OrderByDescending(x => x.MinHours).ToListAsync();
        string oldValues = JsonSerializer.Serialize(oldFees);

        db.CancellationFee.RemoveRange(oldFees);
        foreach (CancellationFeeRequest item in newFees)
        {
            CancellationFee fee = new CancellationFee();
            fee.MinHours = item.MinHours!.Value;
            fee.Percent = item.Percent!.Value;
            db.CancellationFee.Add(fee);
        }

        await db.SaveChangesAsync();
        await Log("UpdateCancellationFee", oldValues, JsonSerializer.Serialize(newFees));
        await transaction.CommitAsync();

        return NoContent();
    }

    private static string? CheckCancellationFees(List<CancellationFeeRequest> fees)
    {
        for (int i = 1; i < fees.Count; i++)
        {
            CancellationFeeRequest earlier = fees[i - 1];
            CancellationFeeRequest later = fees[i];

            if (later.MinHours == earlier.MinHours)
            {
                return "DUPLICATE_MIN_HOURS";
            }

            if (later.Percent <= earlier.Percent)
            {
                return "FEE_PERCENT_NOT_INCREASING";
            }
        }

        if (fees[fees.Count - 1].MinHours != 0)
        {
            return "FEE_MUST_START_AT_0";
        }

        return null;
    }

    private static string? CheckLateFees(List<LateFeeRequest> fees, int checkOutHour)
    {
        if (fees.Count == 0)
        {
            return null;
        }

        int expectedFrom = checkOutHour;
        int previousPercent = 0;
        foreach (LateFeeRequest fee in fees)
        {
            if (fee.ToHour <= fee.FromHour)
            {
                return "INVALID_FEE_HOURS";
            }

            if (fee.FromHour != expectedFrom)
            {
                return "FEE_GAP_OR_OVERLAP";
            }

            if (fee.Percent <= previousPercent)
            {
                return "FEE_PERCENT_NOT_INCREASING";
            }

            expectedFrom = fee.ToHour;
            previousPercent = fee.Percent;
        }

        if (expectedFrom != 24)
        {
            return "FEE_MUST_END_AT_24";
        }

        return null;
    }

    private async Task Log(string action, string oldValues, string newValues)
    {
        AuditLog log = new AuditLog();
        log.Category = "Policy";
        log.Action = action;
        log.EntityName = "ManagerSetting";
        log.EntityId = "1";
        log.OldValues = oldValues;
        log.NewValues = newValues;
        await auditService.LogAsync(log);
    }
}
