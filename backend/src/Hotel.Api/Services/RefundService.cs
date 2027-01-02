using System.Data;
using System.Globalization;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class RefundNight
{
    public DateOnly Date { get; set; }
    public decimal Price { get; set; }
    public int AvailableRooms { get; set; }
}

public class RefundInfo
{
    public long BookingId { get; set; }
    public string Code { get; set; } = "";
    public string Status { get; set; } = "";
    public string ContactName { get; set; } = "";
    public decimal TotalPrice { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RequestedAmount { get; set; }
    public decimal MaxRefundAmount { get; set; }
    public bool CanRequest { get; set; }
    public List<RefundNight> Nights { get; set; } = new List<RefundNight>();
}

public class NewRefund
{
    public long BookingId { get; set; }
    public List<DateOnly> Nights { get; set; } = new List<DateOnly>();
    public int RoomCount { get; set; }
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = "";
    public List<RefundFile> Files { get; set; } = new List<RefundFile>();
}

public class RefundResult
{
    public string? Error { get; set; }
    public RefundRequest? Request { get; set; }

    public static RefundResult Fail(string error)
    {
        RefundResult result = new RefundResult();
        result.Error = error;
        return result;
    }
}

public class RefundService(HotelDbContext db, BookingEmailService bookingEmailService, AuditService auditService)
{
    private const int CustomerRequestDays = 7;

    public void AddAutomatic(Booking booking, string source, decimal amount, string reason, long? paymentId)
    {
        RefundRequest request = new RefundRequest();
        request.BookingId = booking.Id;
        request.PaymentId = paymentId;
        request.Source = source;
        request.Amount = amount;
        request.Reason = reason;
        request.CreatedByName = booking.ContactName;
        request.CreatedByRole = "System";
        request.CreatedAt = DateTime.UtcNow;
        db.RefundRequest.Add(request);
    }

    public async Task<RefundInfo?> GetInfoAsync(long bookingId, long? customerId)
    {
        Booking? booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Nights)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == bookingId);
        if (booking == null || (customerId != null && booking.UserId != customerId))
        {
            return null;
        }

        List<RefundRequest> requests = await db.RefundRequest
            .Where(x => x.BookingId == bookingId && x.Status != RefundStatus.Rejected && x.Source != RefundSources.Surplus)
            .ToListAsync();

        RefundInfo info = new RefundInfo();
        info.BookingId = booking.Id;
        info.Code = booking.Code;
        info.Status = BookingService.GetCurrentStatus(booking);
        info.ContactName = booking.ContactName;
        info.TotalPrice = booking.TotalPrice;
        info.PaidAmount = BookingCalculator.GetPaidAmount(booking);
        info.RequestedAmount = requests.Sum(x => x.Amount);
        info.MaxRefundAmount = Math.Max(info.PaidAmount - info.RequestedAmount, 0);
        info.CanRequest = info.MaxRefundAmount > 0 && IsRequestTime(booking, customerId != null);

        foreach (BookingNight night in booking.Nights.OrderBy(x => x.Date))
        {
            int usedRooms = requests.Where(x => ReadNights(x.Nights).Contains(night.Date)).Sum(x => x.RoomCount);

            RefundNight item = new RefundNight();
            item.Date = night.Date;
            item.Price = night.Price;
            item.AvailableRooms = Math.Max(booking.Items[0].Quantity - usedRooms, 0);
            info.Nights.Add(item);
        }

        return info;
    }

    public async Task<RefundResult> CreateAsync(NewRefund newRefund, CurrentUser user)
    {
        bool isCustomer = user.Role == "Customer";
        long? customerId = isCustomer ? user.Id : null;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await LockBookingAsync(newRefund.BookingId);

        RefundInfo? info = await GetInfoAsync(newRefund.BookingId, customerId);
        if (info == null)
        {
            return RefundResult.Fail("BOOKING_NOT_FOUND");
        }

        if (info.CanRequest == false)
        {
            return RefundResult.Fail("REFUND_NOT_ALLOWED");
        }

        bool hasOpenRequest = await db.RefundRequest.AnyAsync(x =>
            x.BookingId == newRefund.BookingId &&
            (x.Source == RefundSources.Customer || x.Source == RefundSources.Reception) &&
            x.Status != RefundStatus.Rejected &&
            x.Status != RefundStatus.Refunded);
        if (hasOpenRequest)
        {
            return RefundResult.Fail("OPEN_REFUND_EXISTS");
        }

        decimal nightAmount = 0;
        foreach (DateOnly date in newRefund.Nights.Distinct())
        {
            RefundNight? night = info.Nights.FirstOrDefault(x => x.Date == date);
            if (night == null)
            {
                return RefundResult.Fail("INVALID_NIGHT");
            }

            if (newRefund.RoomCount > night.AvailableRooms)
            {
                return RefundResult.Fail("TOO_MANY_ROOMS");
            }

            nightAmount += night.Price * newRefund.RoomCount;
        }

        decimal maxAmount = Math.Min(nightAmount, info.MaxRefundAmount);
        decimal amount = newRefund.Amount ?? maxAmount;
        if (amount > maxAmount)
        {
            return RefundResult.Fail("AMOUNT_TOO_HIGH");
        }

        RefundRequest request = new RefundRequest();
        request.BookingId = newRefund.BookingId;
        request.Source = isCustomer ? RefundSources.Customer : RefundSources.Reception;
        request.Amount = amount;
        request.Nights = WriteNights(newRefund.Nights);
        request.RoomCount = newRefund.RoomCount;
        request.Reason = newRefund.Reason;
        request.CreatedByName = user.Name;
        request.CreatedByRole = user.Role;
        request.CreatedAt = DateTime.UtcNow;
        if (isCustomer == false)
        {
            SetSubmitted(request, user);
        }

        db.RefundRequest.Add(request);
        await db.SaveChangesAsync();
        await AddFilesAsync(request.Id, newRefund.Files);
        await LogAsync("CreateRefund", request, null);
        await transaction.CommitAsync();

        return Success(request);
    }

    public async Task<RefundResult> AcceptAsync(long id, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        RefundRequest? request = await LoadLockedAsync(id);
        string? error = CheckStatus(request, RefundStatus.Created);
        if (error != null)
        {
            return RefundResult.Fail(error);
        }

        request!.Status = RefundStatus.Accepted;
        request.AcceptedByName = user.Name;
        request.AcceptedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        await LogAsync("AcceptRefund", request, null);
        await transaction.CommitAsync();
        return Success(request);
    }

    public async Task<RefundResult> SubmitAsync(long id, decimal? amount, string? note, List<RefundFile> files, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        RefundRequest? request = await LoadLockedAsync(id);
        string? error = CheckStatus(request, RefundStatus.Accepted);
        if (error != null)
        {
            return RefundResult.Fail(error);
        }

        if (amount != null && amount != request!.Amount)
        {
            if (IsAutomatic(request))
            {
                return RefundResult.Fail("AMOUNT_IS_FIXED");
            }

            if (amount > request.Amount)
            {
                return RefundResult.Fail("AMOUNT_TOO_HIGH");
            }

            request.Amount = amount.Value;
        }

        int oldFileCount = await db.RefundFile.CountAsync(x => x.RefundRequestId == id);
        if (oldFileCount + files.Count > EvidenceFileReader.MaxFiles)
        {
            return RefundResult.Fail("TOO_MANY_FILES");
        }

        SetSubmitted(request!, user);
        request!.StaffNote = note;

        await db.SaveChangesAsync();
        await AddFilesAsync(request.Id, files);
        await LogAsync("SubmitRefund", request, note);
        await transaction.CommitAsync();
        return Success(request);
    }

    public async Task<RefundResult> ApproveAsync(long id, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        RefundRequest? request = await LoadLockedAsync(id);
        string? error = CheckStatus(request, RefundStatus.Submitted);
        if (error != null)
        {
            return RefundResult.Fail(error);
        }

        if (request!.SubmittedByUserId == user.Id)
        {
            return RefundResult.Fail("CANNOT_APPROVE_OWN_REQUEST");
        }

        request.Status = RefundStatus.Approved;
        SetDecided(request, user);

        await db.SaveChangesAsync();
        await LogAsync("ApproveRefund", request, null);
        await transaction.CommitAsync();
        return Success(request);
    }

    public async Task<RefundResult> RejectAsync(long id, string reason, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        RefundRequest? request = await LoadLockedAsync(id);
        if (request == null)
        {
            return RefundResult.Fail("REFUND_NOT_FOUND");
        }

        bool isReceptionTurn = request.Status == RefundStatus.Created || request.Status == RefundStatus.Accepted;
        bool isManagerTurn = request.Status == RefundStatus.Submitted;
        bool isAllowed = user.Role == "Manager" ? isManagerTurn : isReceptionTurn;
        if (isAllowed == false)
        {
            return RefundResult.Fail("INVALID_REFUND_STATUS");
        }

        if (IsAutomatic(request))
        {
            return RefundResult.Fail("CANNOT_REJECT_AUTOMATIC");
        }

        request.Status = RefundStatus.Rejected;
        request.RejectReason = reason;
        SetDecided(request, user);

        await db.SaveChangesAsync();
        await LogAsync("RejectRefund", request, reason);
        await transaction.CommitAsync();

        await bookingEmailService.SendRefundRejectedAsync(request.Booking!, reason);
        return Success(request);
    }

    public async Task<RefundResult> CompleteAsync(long id, string method, string? transactionNo, CurrentUser user)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        RefundRequest? request = await LoadLockedAsync(id);
        string? error = CheckStatus(request, RefundStatus.Approved);
        if (error != null)
        {
            return RefundResult.Fail(error);
        }

        if (method != PaymentMethods.Cash && string.IsNullOrEmpty(transactionNo))
        {
            return RefundResult.Fail("TRANSACTION_NO_REQUIRED");
        }

        request!.Status = RefundStatus.Refunded;
        request.RefundMethod = method;
        request.TransactionNo = transactionNo;
        request.RefundedByName = user.Name;
        request.RefundedAt = DateTime.UtcNow;

        if (request.PaymentId != null)
        {
            Payment payment = await db.Payment.FirstAsync(x => x.Id == request.PaymentId);
            payment.Status = PaymentStatus.Refunded;
        }

        await db.SaveChangesAsync();
        await LogAsync("CompleteRefund", request, null);
        await transaction.CommitAsync();

        await bookingEmailService.SendRefundedAsync(request.Booking!, request.Amount);
        return Success(request);
    }

    public static List<DateOnly> ReadNights(string nights)
    {
        return nights
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => DateOnly.ParseExact(x, "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToList();
    }

    private static string WriteNights(List<DateOnly> nights)
    {
        IEnumerable<string> texts = nights
            .Distinct()
            .Order()
            .Select(x => x.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return string.Join(",", texts);
    }

    private static bool IsRequestTime(Booking booking, bool isCustomer)
    {
        bool hasStayed = booking.Status == BookingStatus.CheckedIn
            || booking.Status == BookingStatus.AwaitingSettlement
            || booking.Status == BookingStatus.CheckedOut;
        if (hasStayed == false)
        {
            return false;
        }

        if (isCustomer)
        {
            return StayRuleService.GetToday() <= booking.EndDate.AddDays(CustomerRequestDays);
        }

        return true;
    }

    private static bool IsAutomatic(RefundRequest request)
    {
        return request.Source == RefundSources.Cancellation || request.Source == RefundSources.Surplus;
    }

    private static string? CheckStatus(RefundRequest? request, string expectedStatus)
    {
        if (request == null)
        {
            return "REFUND_NOT_FOUND";
        }

        if (request.Status != expectedStatus)
        {
            return "INVALID_REFUND_STATUS";
        }

        return null;
    }

    private static void SetSubmitted(RefundRequest request, CurrentUser user)
    {
        request.Status = RefundStatus.Submitted;
        request.SubmittedByUserId = user.Id;
        request.SubmittedByName = user.Name;
        request.SubmittedByRole = user.Role;
        request.SubmittedAt = DateTime.UtcNow;
    }

    private static void SetDecided(RefundRequest request, CurrentUser user)
    {
        request.DecidedByName = user.Name;
        request.DecidedByRole = user.Role;
        request.DecidedAt = DateTime.UtcNow;
    }

    private static RefundResult Success(RefundRequest request)
    {
        RefundResult result = new RefundResult();
        result.Request = request;
        return result;
    }

    private async Task LockBookingAsync(long bookingId)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", bookingId);
    }

    private async Task<RefundRequest?> LoadLockedAsync(long id)
    {
        RefundRequest? found = await db.RefundRequest.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (found == null)
        {
            return null;
        }

        await LockBookingAsync(found.BookingId);
        return await db.RefundRequest.Include(x => x.Booking).FirstOrDefaultAsync(x => x.Id == id);
    }

    private async Task AddFilesAsync(long requestId, List<RefundFile> files)
    {
        if (files.Count == 0)
        {
            return;
        }

        foreach (RefundFile file in files)
        {
            file.RefundRequestId = requestId;
            db.RefundFile.Add(file);
        }

        await db.SaveChangesAsync();
    }

    private async Task LogAsync(string action, RefundRequest request, string? reason)
    {
        AuditLog log = new AuditLog();
        log.Category = "Payment";
        log.Action = action;
        log.EntityName = "RefundRequest";
        log.EntityId = request.Id.ToString();
        log.Reason = reason;
        log.NewValues = JsonSerializer.Serialize(new
        {
            request.BookingId,
            request.Source,
            request.Status,
            request.Amount,
            request.Nights,
            request.RoomCount,
            request.RefundMethod,
            request.TransactionNo
        });
        await auditService.LogAsync(log);
    }
}
