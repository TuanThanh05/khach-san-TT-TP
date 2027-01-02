using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class CancellationQuote
{
    public long BookingId { get; set; }
    public string Code { get; set; } = "";
    public DateTime Now { get; set; }
    public decimal TotalPrice { get; set; }
    public decimal PaidAmount { get; set; }
    public int Percent { get; set; }
    public decimal Fee { get; set; }
    public decimal RefundAmount { get; set; }
}

public class CancellationResult
{
    public string? Error { get; set; }
    public CancellationQuote? Quote { get; set; }
}

public class BookingCancellationService(
    HotelDbContext db,
    BookingEmailService bookingEmailService,
    RefundService refundService,
    AuditService auditService)
{
    public async Task<CancellationResult> PreviewAsync(long bookingId, long? userId)
    {
        Booking? booking = await FindBookingAsync(bookingId, userId);
        return CreateQuote(booking);
    }

    public async Task<CancellationResult> CancelAsync(long bookingId, long? userId, decimal expectedRefund, string? reason)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", bookingId);

        Booking? booking = await FindBookingAsync(bookingId, userId);
        CancellationResult result = CreateQuote(booking);
        if (result.Error != null)
        {
            return result;
        }

        CancellationQuote quote = result.Quote!;
        if (quote.RefundAmount != expectedRefund)
        {
            result.Error = "REFUND_CHANGED";
            return result;
        }

        booking!.Status = BookingStatus.Cancelled;
        booking.HoldUntil = null;
        booking.CancelledAt = quote.Now;
        booking.CancellationPercent = quote.Percent;
        booking.CancellationFee = quote.Fee;
        booking.RefundAmount = quote.RefundAmount;
        if (quote.RefundAmount > 0)
        {
            string refundReason = string.IsNullOrEmpty(reason) ? "Khách hủy đơn" : reason;
            refundService.AddAutomatic(booking, RefundSources.Cancellation, quote.RefundAmount, refundReason, null);
        }

        await db.SaveChangesAsync();

        await LogAsync(booking, reason);
        await transaction.CommitAsync();

        await bookingEmailService.SendCancelledAsync(booking);
        return result;
    }

    private async Task<Booking?> FindBookingAsync(long bookingId, long? userId)
    {
        IQueryable<Booking> query = db.Booking.Include(x => x.Payments);
        if (userId == null)
        {
            return await query.FirstOrDefaultAsync(x => x.Id == bookingId && x.Source == BookingSources.WalkIn);
        }

        return await query.FirstOrDefaultAsync(x => x.Id == bookingId && x.UserId == userId);
    }

    private static CancellationResult CreateQuote(Booking? booking)
    {
        CancellationResult result = new CancellationResult();
        if (booking == null)
        {
            result.Error = "BOOKING_NOT_FOUND";
            return result;
        }

        if (BookingService.GetCurrentStatus(booking) != BookingStatus.Confirmed)
        {
            result.Error = "BOOKING_CANNOT_CANCEL";
            return result;
        }

        DateTime now = DateTime.UtcNow;
        DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);
        List<CancellationFee> fees = JsonSerializer.Deserialize<List<CancellationFee>>(booking.CancellationRules)!;
        decimal paidAmount = BookingCalculator.GetPaidAmount(booking);

        CancellationQuote quote = new CancellationQuote();
        quote.BookingId = booking.Id;
        quote.Code = booking.Code;
        quote.Now = now;
        quote.TotalPrice = booking.TotalPrice;
        quote.PaidAmount = paidAmount;

        if (paidAmount > 0)
        {
            quote.Percent = BookingCalculator.GetCancellationPercent(fees, checkInTime, now);
            quote.Fee = BookingCalculator.GetCancellationFee(booking.TotalPrice, paidAmount, quote.Percent);
        }

        quote.RefundAmount = paidAmount - quote.Fee;
        result.Quote = quote;
        return result;
    }

    private async Task LogAsync(Booking booking, string? reason)
    {
        AuditLog log = new AuditLog();
        log.Category = "Booking";
        log.Action = "CancelBooking";
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.Reason = reason;
        log.NewValues = JsonSerializer.Serialize(new
        {
            booking.Code,
            booking.Status,
            booking.CancellationPercent,
            booking.CancellationFee,
            booking.RefundAmount
        });
        await auditService.LogAsync(log);
    }
}
