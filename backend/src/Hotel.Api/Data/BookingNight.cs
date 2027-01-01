namespace Hotel.Api.Data;

public class BookingNight
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Price { get; set; }
    public string? SeasonName { get; set; }
}
