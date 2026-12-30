using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace Hotel.Api.Controllers;

public record CreateRoomTierRequest(
    [Required, StringLength(100)] string Name,
    [StringLength(2000)] string? Description,
    [Range(1.0, 1000.0)] decimal Area,
    [Range(1,20)] int Capacity,
    [Required,StringLength(100)] string BedType,
    [Range(1.0, 1_000_000_000.0)] decimal BasePrice,
    [Range(1.0, 1_000_000_000.0)] decimal WeekendPrice
);

[ApiController]
[Route("api/room-tiers")]
public class RoomTiersController(HotelDbContext db) :  ControllerBase
{
    [HttpGet]
    public async Task<List<RoomTier>> GetAll() =>
        await db.RoomTier.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.BasePrice).ToListAsync();

    [HttpGet("{id:long}")]
    public async Task<ActionResult<RoomTier>> GetById(long id)
    {
        var tier = await db.RoomTier.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return tier is null ? NotFound() : tier;
    }

    [HttpPost]
    public async Task<ActionResult<RoomTier>> Create(CreateRoomTierRequest request)
    {
        var tier = new RoomTier
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            Area = request.Area,
            Capacity = request.Capacity,
            BedType = request.BedType,
            BasePrice = request.BasePrice,
            WeekendPrice = request.WeekendPrice,
        };
        db.RoomTier.Add(tier);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is MySqlException { Number: 1062})
        {
            return Conflict(new {code = "ROOM_TIER_NAME_EXISTS"});
        }
        return CreatedAtAction(nameof(GetById), new {id = tier.Id}, tier);
    }
}