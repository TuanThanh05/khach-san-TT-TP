namespace Hotel.Api.Data;

public class StayCharge
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public string? RoomNumber { get; set; }
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidedByName { get; set; }
    public string? VoidReason { get; set; }
}
