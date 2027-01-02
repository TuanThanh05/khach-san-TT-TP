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

public class RemainingResult
{
    public string? Error { get; set; }
    public long BookingId { get; set; }
    public string Code { get; set; } = "";
    public DateTime Now { get; set; }
    public decimal TotalPrice { get; set; }
    public decimal ChargeAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public bool CanPayOnline { get; set; }
    public int PayMinutes { get; set; }
}

public class NewCollection
{
    public long BookingId { get; set; }
    public string Method { get; set; } = "";
    public decimal ReceivedAmount { get; set; }
    public string? TransactionNo { get; set; }
    public long StaffId { get; set; }
    public string StaffName { get; set; } = "";
}

public class CollectionResult
{
    public string? Error { get; set; }
    public string? PaymentCode { get; set; }
    public decimal CollectedAmount { get; set; }
    public decimal Change { get; set; }
    public decimal RemainingAmount { get; set; }
}

public class PaymentService(
    HotelDbContext db,
    SettingService settingService,
    VnpayService vnpayService,
    AvailabilityService availabilityService,
    BookingEmailService bookingEmailService,
    RefundService refundService,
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

        result.Url = await CreateLinkAsync(
            booking, booking.AmountDueNow, PaymentPurposes.Booking, booking.HoldUntil!.Value, ipAddress);
        return result;
    }

    public async Task<RemainingResult> GetRemainingAsync(long bookingId, long userId)
    {
        RemainingResult result = new RemainingResult();
        Booking? booking = await db.Booking
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == bookingId && x.UserId == userId);
        if (booking == null)
        {
            result.Error = "BOOKING_NOT_FOUND";
            return result;
        }

        if (CanPayRemaining(booking) == false)
        {
            result.Error = "BOOKING_NOT_PAYABLE";
            return result;
        }

        Setting setting = await settingService.GetAsync();
        result.BookingId = booking.Id;
        result.Code = booking.Code;
        result.Now = DateTime.UtcNow;
        result.TotalPrice = booking.TotalPrice;
        result.ChargeAmount = booking.ChargeAmount;
        result.PaidAmount = BookingCalculator.GetPaidAmount(booking);
        result.RemainingAmount = BookingCalculator.GetRemainingAmount(booking);
        result.CanPayOnline = result.RemainingAmount > 0 && setting.IsVnpayEnabled && vnpayService.IsConfigured();
        result.PayMinutes = setting.HoldMinutes;
        return result;
    }

    public async Task<PaymentLinkResult> CreateRemainingLinkAsync(long bookingId, long userId, string ipAddress)
    {
        PaymentLinkResult result = new PaymentLinkResult();
        RemainingResult remaining = await GetRemainingAsync(bookingId, userId);
        if (remaining.Error != null)
        {
            result.Error = remaining.Error;
            return result;
        }

        if (remaining.RemainingAmount == 0)
        {
            result.Error = "NOTHING_TO_PAY";
            return result;
        }

        if (remaining.CanPayOnline == false)
        {
            result.Error = "ONLINE_PAYMENT_DISABLED";
            return result;
        }

        Booking booking = await db.Booking.FirstAsync(x => x.Id == bookingId);
        DateTime expireAt = DateTime.UtcNow.AddMinutes(remaining.PayMinutes);
        if (booking.HoldUntil != null && booking.HoldUntil < expireAt)
        {
            expireAt = booking.HoldUntil.Value;
        }

        result.Url = await CreateLinkAsync(
            booking, remaining.RemainingAmount, PaymentPurposes.Remaining, expireAt, ipAddress);
        return result;
    }

    public async Task<CollectionResult> CollectAsync(NewCollection request)
    {
        CollectionResult result = new CollectionResult();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", request.BookingId);

        Booking? booking = await db.Booking
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == request.BookingId);
        if (booking == null)
        {
            result.Error = "BOOKING_NOT_FOUND";
            return result;
        }

        if (CanPayRemaining(booking) == false)
        {
            result.Error = "BOOKING_NOT_PAYABLE";
            return result;
        }

        decimal remainingAmount = BookingCalculator.GetRemainingAmount(booking);
        result.RemainingAmount = remainingAmount;
        result.Error = CheckReceivedAmount(request.Method, request.ReceivedAmount, remainingAmount);
        if (result.Error != null)
        {
            return result;
        }

        Payment payment = new Payment();
        payment.BookingId = booking.Id;
        payment.Code = CodeGenerator.Create("P", 15);
        payment.Method = request.Method;
        payment.Purpose = PaymentPurposes.Remaining;
        payment.Amount = remainingAmount;
        payment.ReceivedAmount = request.ReceivedAmount;
        payment.TransactionNo = request.TransactionNo;
        payment.Status = PaymentStatus.Succeeded;
        payment.CollectedByUserId = request.StaffId;
        payment.CollectedByName = request.StaffName;
        payment.CreatedAt = DateTime.UtcNow;
        payment.PaidAt = payment.CreatedAt;
        db.Payment.Add(payment);
        ExtendCheckInDeadline(booking);
        BookingCalculator.CloseIfSettled(booking);

        await db.SaveChangesAsync();
        await LogAsync("CollectPayment", payment, booking);
        await transaction.CommitAsync();

        await bookingEmailService.SendRemainingPaidAsync(booking, payment.Amount);

        result.PaymentCode = payment.Code;
        result.CollectedAmount = remainingAmount;
        result.Change = request.ReceivedAmount - remainingAmount;
        result.RemainingAmount = 0;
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
        bool isFinished = payment.Status == PaymentStatus.Succeeded
            || payment.Status == PaymentStatus.NeedsRefund
            || payment.Status == PaymentStatus.Refunded;
        bool isSameFailure = payment.Status == PaymentStatus.Failed && isPaid == false;
        if (isFinished || isSameFailure)
        {
            PaymentResult oldResult = CreateResult(payment);
            oldResult.IsAlreadyProcessed = true;
            return oldResult;
        }

        Booking booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstAsync(x => x.Id == found.BookingId);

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
            payment.Status = await AcceptMoneyAsync(payment, booking);
            BookingCalculator.CloseIfSettled(booking);
            if (payment.Status == PaymentStatus.NeedsRefund)
            {
                refundService.AddAutomatic(
                    booking, RefundSources.Surplus, payment.Amount, "Khoản thanh toán dư hoặc tới trễ", payment.Id);
            }
        }

        await db.SaveChangesAsync();
        await LogAsync("ReceivePayment", payment, booking);
        await transaction.CommitAsync();

        if (payment.Status == PaymentStatus.Succeeded && payment.Purpose == PaymentPurposes.Booking)
        {
            await bookingEmailService.SendConfirmationAsync(booking, payment.Amount);
        }

        if (payment.Status == PaymentStatus.Succeeded && payment.Purpose == PaymentPurposes.Remaining)
        {
            await bookingEmailService.SendRemainingPaidAsync(booking, payment.Amount);
        }

        if (payment.Status == PaymentStatus.NeedsRefund)
        {
            await bookingEmailService.SendRefundNeededAsync(booking, payment.Amount);
        }

        return CreateResult(payment);
    }

    private async Task<string> CreateLinkAsync(
        Booking booking, decimal amount, string purpose, DateTime expireAt, string ipAddress)
    {
        Payment payment = new Payment();
        payment.BookingId = booking.Id;
        payment.Code = CodeGenerator.Create("P", 15);
        payment.Purpose = purpose;
        payment.Amount = amount;
        payment.CreatedAt = DateTime.UtcNow;
        db.Payment.Add(payment);
        await db.SaveChangesAsync();

        return vnpayService.CreatePaymentUrl(payment, booking.Code, expireAt, ipAddress);
    }

    private async Task<string> AcceptMoneyAsync(Payment payment, Booking booking)
    {
        if (payment.Purpose == PaymentPurposes.Remaining)
        {
            bool isStillOwed = payment.Amount <= BookingCalculator.GetRemainingAmount(booking);
            if (CanPayRemaining(booking) == false || isStillOwed == false)
            {
                return PaymentStatus.NeedsRefund;
            }

            ExtendCheckInDeadline(booking);
            return PaymentStatus.Succeeded;
        }

        if (await CanConfirmAsync(booking) == false)
        {
            return PaymentStatus.NeedsRefund;
        }

        booking.Status = BookingStatus.Confirmed;
        booking.HoldUntil = BookingCalculator.GetPaidCheckInDeadline(booking.StartDate);
        booking.CheckInCode = CodeGenerator.Create("", 10);
        return PaymentStatus.Succeeded;
    }

    private static bool CanPayRemaining(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        return status == BookingStatus.Confirmed
            || status == BookingStatus.CheckedIn
            || status == BookingStatus.AwaitingSettlement;
    }

    private static void ExtendCheckInDeadline(Booking booking)
    {
        if (booking.Status != BookingStatus.Confirmed)
        {
            return;
        }

        DateTime paidDeadline = BookingCalculator.GetPaidCheckInDeadline(booking.StartDate);
        if (booking.HoldUntil < paidDeadline)
        {
            booking.HoldUntil = paidDeadline;
        }
    }

    public static string? CheckReceivedAmount(string method, decimal receivedAmount, decimal remainingAmount)
    {
        if (remainingAmount == 0)
        {
            return "NOTHING_TO_PAY";
        }

        if (receivedAmount < remainingAmount)
        {
            return "NOT_ENOUGH_MONEY";
        }

        if (method != PaymentMethods.Cash && receivedAmount != remainingAmount)
        {
            return "AMOUNT_MUST_MATCH";
        }

        return null;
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

    private async Task LogAsync(string action, Payment payment, Booking booking)
    {
        AuditLog log = new AuditLog();
        log.UserName = "VNPAY";
        log.Category = "Payment";
        log.Action = action;
        log.Result = payment.Status == PaymentStatus.Failed ? "Failed" : "Succeeded";
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.NewValues = JsonSerializer.Serialize(new
        {
            BookingCode = booking.Code,
            PaymentCode = payment.Code,
            payment.Method,
            payment.Purpose,
            payment.Amount,
            payment.ReceivedAmount,
            payment.Status,
            payment.TransactionNo,
            payment.ResponseCode
        });
        await auditService.LogAsync(log);
    }
}
