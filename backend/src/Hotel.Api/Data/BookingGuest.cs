namespace Hotel.Api.Data;

public class BookingGuest
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public string FullName { get; set; } = "";
    public int? BirthYear { get; set; }
    public string? Phone { get; set; }
}
