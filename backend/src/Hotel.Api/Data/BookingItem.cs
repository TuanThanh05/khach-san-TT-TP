namespace Hotel.Api.Data;

public class BookingItem
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public Booking? Booking { get; set; }
    public long RoomTierId { get; set; }
    public string RoomTierName { get; set; } = "";
    public int Quantity { get; set; }
}
