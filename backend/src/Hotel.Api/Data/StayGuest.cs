namespace Hotel.Api.Data;

public class StayGuest
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public string FullName { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentEncrypted { get; set; }
    public string? DocumentLastDigits { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsRepresentative { get; set; }
}
