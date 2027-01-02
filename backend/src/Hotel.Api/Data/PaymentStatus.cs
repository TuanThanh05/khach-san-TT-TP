namespace Hotel.Api.Data;

public static class PaymentStatus
{
    public const string Pending = "Pending";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string NeedsRefund = "NeedsRefund";
    public const string Refunded = "Refunded";
}
