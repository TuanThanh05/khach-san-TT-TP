namespace Hotel.Api.Data;

public class Setting
{
    public int Id { get; set; }
    public string HotelName { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? LogoUrl { get; set; }
    public string? TaxCode { get; set; }
    public bool IsBookingOpen { get; set; }
    public int HoldMinutes { get; set; }
    public int MaxNights { get; set; }
    public int MaxRooms { get; set; }
    public int MaxAdvanceDays { get; set; }
    public bool IsVnpayEnabled { get; set; }
    public string EmailSenderName { get; set; } = "";
    public int CheckoutReminderHours { get; set; }
}
