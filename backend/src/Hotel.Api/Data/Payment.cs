namespace Hotel.Api.Data;

public class Payment
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public Booking? Booking { get; set; }
    public string Code { get; set; } = "";
    public string Method { get; set; } = "Vnpay";
    public decimal Amount { get; set; }
    public string Status { get; set; } = PaymentStatus.Pending;
    public string? TransactionNo { get; set; }
    public string? BankCode { get; set; }
    public string? ResponseCode { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}
