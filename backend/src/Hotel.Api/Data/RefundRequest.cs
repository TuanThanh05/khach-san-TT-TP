namespace Hotel.Api.Data;

public class RefundRequest
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public Booking? Booking { get; set; }
    public long? PaymentId { get; set; }

    public string Source { get; set; } = "";
    public string Status { get; set; } = RefundStatus.Created;
    public decimal Amount { get; set; }
    public string Nights { get; set; } = "";
    public int RoomCount { get; set; }
    public string Reason { get; set; } = "";

    public string CreatedByName { get; set; } = "";
    public string CreatedByRole { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string? AcceptedByName { get; set; }
    public DateTime? AcceptedAt { get; set; }

    public long? SubmittedByUserId { get; set; }
    public string? SubmittedByName { get; set; }
    public string? SubmittedByRole { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? StaffNote { get; set; }

    public string? DecidedByName { get; set; }
    public string? DecidedByRole { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectReason { get; set; }

    public string? RefundedByName { get; set; }
    public DateTime? RefundedAt { get; set; }
    public string? RefundMethod { get; set; }
    public string? TransactionNo { get; set; }
}
