namespace Hotel.Api.Data;

public class Booking
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string? CheckInCode { get; set; }
    public long? UserId { get; set; }
    public string Source { get; set; } = BookingSources.Web;
    public string? CreatedByName { get; set; }

    public string ContactName { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string? ContactEmail { get; set; }
    public bool IsForOthers { get; set; }
    public string? StayReason { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int CheckInHour { get; set; }
    public int CheckOutHour { get; set; }

    public string Status { get; set; } = BookingStatus.PendingPayment;
    public string PaymentType { get; set; } = "";
    public DateTime? HoldUntil { get; set; }

    public decimal TotalPrice { get; set; }
    public decimal ChargeAmount { get; set; }
    public string? TaxName { get; set; }
    public int TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public int DepositPercent { get; set; }
    public decimal AmountDueNow { get; set; }

    public string CancellationRules { get; set; } = "[]";
    public string LateCheckoutRules { get; set; } = "[]";

    public DateTime? CancelledAt { get; set; }
    public int CancellationPercent { get; set; }
    public decimal CancellationFee { get; set; }
    public decimal RefundAmount { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<BookingItem> Items { get; set; } = new List<BookingItem>();
    public List<BookingNight> Nights { get; set; } = new List<BookingNight>();
    public List<BookingGuest> Guests { get; set; } = new List<BookingGuest>();
    public List<Payment> Payments { get; set; } = new List<Payment>();
}
