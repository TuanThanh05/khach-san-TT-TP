namespace Hotel.Api.Data;

public class RoomStay
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public Booking? Booking { get; set; }
    public long RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime CheckedInAt { get; set; }
    public string CheckedInByName { get; set; } = "";
    public DateTime? LeftAt { get; set; }
    public string? LeaveReason { get; set; }
}
