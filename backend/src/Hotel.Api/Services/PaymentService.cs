using System.Data;
using System.Globalization;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class PaymentLinkResult
{
    public string? Error { get; set; }
    public string? Url { get; set; }
}

public class PaymentResult
{
    public string? Error { get; set; }
    public bool IsAlreadyProcessed { get; set; }
    public string? Status { get; set; }
    public long BookingId { get; set; }
}

public class PaymentService(
    HotelDbContext db,
    SettingService settingService,
    VnpayService vnpayService,
    AvailabilityService availabilityService,
    BookingEmailService bookingEmailService,
    AuditService auditService)
{
    public async Task<PaymentLinkResult> CreateVnpayLinkAsync(long bookingId, long userId, string ipAddress)
    {
        PaymentLinkResult result = new PaymentLinkResult();

        Setting setting = await settingService.GetAsync();
        if (setting.IsVnpayEnabled == false || vnpayService.IsConfigured() == false)
        {
            result.Error = "ONLINE_PAYMENT_DISABLED";
            return result;
        }

        Booking? booking = await db.Booking.FirstOrDefaultAsync(x => x.Id == bookingId && x.UserId == userId);
        if (booking == null)
        {
            result.Error = "BOOKING_NOT_FOUND";
            return result;
        }

        if (BookingService.GetCurrentStatus(booking) != BookingStatus.PendingPayment)
        {
            result.Error = "BOOKING_NOT_PENDING";
            return result;
        }

        Payment payment = new Payment();
        payment.BookingId = booking.Id;
        payment.Code = CodeGenerator.Create("P", 15);
        payment.Amount = booking.AmountDueNow;
        payment.CreatedAt = DateTime.UtcNow;
        db.Payment.Add(payment);
        await db.SaveChangesAsync();

        result.Url = vnpayService.CreatePaymentUrl(payment, booking.Code, booking.HoldUntil!.Value, ipAddress);
        return result;
    }

    public async Task<PaymentResult> ProcessVnpayAsync(Dictionary<string, string> values)
    {
        if (vnpayService.IsConfigured() == false || vnpayService.IsValidSignature(values) == false)
        {
            return Fail("INVALID_SIGNATURE");
        }

        string code = values.GetValueOrDefault("vnp_TxnRef") ?? "";
        Payment? found = await db.Payment.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code);
        if (found == null)
        {
            return Fail("PAYMENT_NOT_FOUND");
        }

        string expectedAmount = (found.Amount * 100).ToString("0", CultureInfo.InvariantCulture);
        if (values.GetValueOrDefault("vnp_Amount") != expectedAmount)
        {
            return Fail("INVALID_AMOUNT");
        }

        BookingItem foundItem = await db.BookingItem.AsNoTracking().FirstAsync(x => x.BookingId == found.BookingId);
        bool isPaid = values.GetValueOrDefault("vnp_ResponseCode") == "00"
            && values.GetValueOrDefault("vnp_TransactionStatus") == "00";

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM RoomTier WHERE Id = {0} FOR UPDATE", foundItem.RoomTierId);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", found.BookingId);

        Payment payment = await db.Payment.FirstAsync(x => x.Id == found.Id);
        bool isFinished = payment.Status == PaymentStatus.Succeeded || payment.Status == PaymentStatus.NeedsRefund;
        bool isSameFailure = payment.Status == PaymentStatus.Failed && isPaid == false;
        if (isFinished || isSameFailure)
        {
            PaymentResult oldResult = CreateResult(payment);
            oldResult.IsAlreadyProcessed = true;
            return oldResult;
        }

        Booking booking = await db.Booking.Include(x => x.Items).FirstAsync(x => x.Id == found.BookingId);

        payment.TransactionNo = values.GetValueOrDefault("vnp_TransactionNo");
        payment.BankCode = values.GetValueOrDefault("vnp_BankCode");
        payment.ResponseCode = values.GetValueOrDefault("vnp_ResponseCode");

        if (isPaid == false)
        {
            payment.Status = PaymentStatus.Failed;
        }
        else
        {
            payment.PaidAt = DateTime.UtcNow;
            bool canConfirm = await CanConfirmAsync(booking);
            if (canConfirm)
            {
                payment.Status = PaymentStatus.Succeeded;
                booking.Status = BookingStatus.Confirmed;
                booking.HoldUntil = BookingCalculator.GetPaidCheckInDeadline(booking.StartDate);
                booking.CheckInCode = CodeGenerator.Create("", 10);
            }
            else
            {
                payment.Status = PaymentStatus.NeedsRefund;
            }
        }

        await db.SaveChangesAsync();
        await LogAsync(payment, booking);
        await transaction.CommitAsync();

        if (payment.Status == PaymentStatus.Succeeded)
        {
            await bookingEmailService.SendConfirmationAsync(booking, payment.Amount);
        }

        if (payment.Status == PaymentStatus.NeedsRefund)
        {
            await bookingEmailService.SendRefundNeededAsync(booking, payment.Amount);
        }

        return CreateResult(payment);
    }

    private async Task<bool> CanConfirmAsync(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        if (status == BookingStatus.PendingPayment)
        {
            return true;
        }

        if (status != BookingStatus.Expired)
        {
            return false;
        }

        BookingItem item = booking.Items[0];
        int nights = booking.EndDate.DayNumber - booking.StartDate.DayNumber;
        RoomAvailability availability = await availabilityService.LoadAsync(booking.StartDate, booking.EndDate);
        return availability.CountFreeRooms(item.RoomTierId, booking.StartDate, nights) >= item.Quantity;
    }

    private static PaymentResult CreateResult(Payment payment)
    {
        PaymentResult result = new PaymentResult();
        result.Status = payment.Status;
        result.BookingId = payment.BookingId;
        return result;
    }

    private static PaymentResult Fail(string error)
    {
        PaymentResult result = new PaymentResult();
        result.Error = error;
        return result;
    }

    private async Task LogAsync(Payment payment, Booking booking)
    {
        AuditLog log = new AuditLog();
        log.UserName = "VNPAY";
        log.Category = "Payment";
        log.Action = "ReceivePayment";
        log.Result = payment.Status == PaymentStatus.Failed ? "Failed" : "Succeeded";
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.NewValues = JsonSerializer.Serialize(new
        {
            BookingCode = booking.Code,
            PaymentCode = payment.Code,
            payment.Amount,
            payment.Status,
            payment.TransactionNo,
            payment.ResponseCode
        });
        await auditService.LogAsync(log);
    }
}
