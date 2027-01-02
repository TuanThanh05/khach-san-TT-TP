namespace Hotel.Api.Data;

public class Room
{
    public long Id { get; set; }
    public long RoomTierId { get; set; }
    public RoomTier? RoomTier { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public string CleaningStatus { get; set; } = "Clean";
    public string? CleaningByName { get; set; }
    public DateTime? CleaningUpdatedAt { get; set; }
    public string Condition { get; set; } = "Normal";
    public bool IsActive { get; set; } = true;
}
