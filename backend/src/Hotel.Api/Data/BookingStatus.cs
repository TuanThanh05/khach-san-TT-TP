namespace Hotel.Api.Data;

public static class BookingStatus
{
    public const string PendingPayment = "PendingPayment";
    public const string Confirmed = "Confirmed";
    public const string CheckedIn = "CheckedIn";
    public const string AwaitingSettlement = "AwaitingSettlement";
    public const string CheckedOut = "CheckedOut";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";
}
