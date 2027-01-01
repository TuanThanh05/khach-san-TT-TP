namespace Hotel.Api.Data;

public class Booking
{
    public long Id { get; set; }
    public long? UserId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = BookingStatus.PendingPayment;
    public DateTime? HoldUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<BookingItem> Items { get; set; } = new List<BookingItem>();
}
