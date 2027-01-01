using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

public class SaveTaxRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, Range(1, 100)]
    public int? Percent { get; set; }
}

public class UpdateTaxStatusRequest
{
    [Required]
    public bool? IsActive { get; set; }
}

[ApiController]
[Route("api/taxes")]
[Authorize(Roles = "Manager")]
public class TaxController(HotelDbContext db, SettingService settingService, AuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        List<Tax> taxes = await db.Tax.OrderBy(x => x.Id).ToListAsync();
        return Ok(taxes);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SaveTaxRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        string name = request.Name.Trim();
        bool nameExists = await db.Tax.AnyAsync(x => x.Name == name);
        if (nameExists)
        {
            return Conflict(new { code = "TAX_NAME_EXISTS" });
        }

        Tax tax = new Tax();
        tax.Name = name;
        tax.Percent = request.Percent!.Value;
        tax.IsActive = false;
        db.Tax.Add(tax);

        await db.SaveChangesAsync();
        await Log("CreateTax", tax.Id, null, JsonSerializer.Serialize(tax));
        await transaction.CommitAsync();

        return StatusCode(201, tax);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, SaveTaxRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        Tax? tax = await db.Tax.FirstOrDefaultAsync(x => x.Id == id);
        if (tax == null)
        {
            return NotFound(new { code = "TAX_NOT_FOUND" });
        }

        string name = request.Name.Trim();
        bool nameExists = await db.Tax.AnyAsync(x => x.Name == name && x.Id != id);
        if (nameExists)
        {
            return Conflict(new { code = "TAX_NAME_EXISTS" });
        }

        string oldValues = JsonSerializer.Serialize(tax);
        tax.Name = name;
        tax.Percent = request.Percent!.Value;

        await db.SaveChangesAsync();
        await Log("UpdateTax", id, oldValues, JsonSerializer.Serialize(tax));
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(int id, UpdateTaxStatusRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await settingService.LockManagerAsync();

        List<Tax> taxes = await db.Tax.OrderBy(x => x.Id).ToListAsync();
        Tax? selectedTax = taxes.FirstOrDefault(x => x.Id == id);
        if (selectedTax == null)
        {
            return NotFound(new { code = "TAX_NOT_FOUND" });
        }

        string oldValues = JsonSerializer.Serialize(taxes);

        if (request.IsActive!.Value)
        {
            foreach (Tax tax in taxes)
            {
                tax.IsActive = false;
            }
        }

        selectedTax.IsActive = request.IsActive.Value;

        await db.SaveChangesAsync();
        await Log("UpdateTaxStatus", id, oldValues, JsonSerializer.Serialize(taxes));
        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task Log(string action, int id, string? oldValues, string newValues)
    {
        AuditLog log = new AuditLog();
        log.Category = "Policy";
        log.Action = action;
        log.EntityName = "Tax";
        log.EntityId = id.ToString();
        log.OldValues = oldValues;
        log.NewValues = newValues;
        await auditService.LogAsync(log);
    }
}
