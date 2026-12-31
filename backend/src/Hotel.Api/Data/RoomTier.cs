namespace Hotel.Api.Data;

public class RoomTier
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Area { get; set; }
    public int Capacity { get; set; }
    public required string BedType { get; set; }
    public decimal BasePrice { get; set; }
    public decimal WeekendPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public List<RoomTierImage> Images { get; set; } = new List<RoomTierImage>();
}
