using System.Text.Json;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public static class BookingResponse
{
    public static object CreateListItem(Booking booking)
    {
        BookingItem item = booking.Items[0];

        return new
        {
            id = booking.Id,
            code = booking.Code,
            status = BookingService.GetCurrentStatus(booking),
            roomTierName = item.RoomTierName,
            quantity = item.Quantity,
            startDate = booking.StartDate,
            endDate = booking.EndDate,
            totalPrice = booking.TotalPrice,
            remainingAmount = GetRemainingAmount(booking),
            createdAt = ToUtc(booking.CreatedAt)
        };
    }

    public static object CreateDetail(Booking booking, byte[]? qrImage)
    {
        BookingItem item = booking.Items[0];

        return new
        {
            id = booking.Id,
            code = booking.Code,
            status = BookingService.GetCurrentStatus(booking),
            createdAt = ToUtc(booking.CreatedAt),
            room = new
            {
                roomTierId = item.RoomTierId,
                roomTierName = item.RoomTierName,
                quantity = item.Quantity,
                startDate = booking.StartDate,
                endDate = booking.EndDate,
                checkInHour = booking.CheckInHour,
                checkOutHour = booking.CheckOutHour
            },
            customer = CreateCustomer(booking),
            invoice = CreateInvoice(booking, item.Quantity),
            payment = CreatePayment(booking),
            checkIn = CreateCheckIn(booking, qrImage),
            cancellationSteps = GetCancellationSteps(booking)
        };
    }

    private static object CreateCustomer(Booking booking)
    {
        return new
        {
            name = booking.ContactName,
            phone = booking.ContactPhone,
            email = booking.ContactEmail,
            isForOthers = booking.IsForOthers,
            guests = booking.Guests.Select(x => new { fullName = x.FullName, birthYear = x.BirthYear, phone = x.Phone })
        };
    }

    private static object CreateInvoice(Booking booking, int quantity)
    {
        return new
        {
            nights = booking.Nights.OrderBy(x => x.Date).Select(x => new { date = x.Date, price = x.Price, seasonName = x.SeasonName }),
            quantity,
            priceBeforeTax = booking.TotalPrice - booking.TaxAmount,
            taxName = booking.TaxName,
            taxPercent = booking.TaxPercent,
            taxAmount = booking.TaxAmount,
            totalPrice = booking.TotalPrice
        };
    }

    private static object CreatePayment(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        bool isWaiting = status == BookingStatus.PendingPayment;

        return new
        {
            type = booking.PaymentType,
            paidAmount = GetPaidAmount(booking),
            remainingAmount = GetRemainingAmount(booking),
            isFullyPaid = GetPaidAmount(booking) >= booking.TotalPrice,
            needsRefundAmount = booking.Payments.Where(x => x.Status == PaymentStatus.NeedsRefund).Sum(x => x.Amount),
            amountDueNow = isWaiting ? booking.AmountDueNow : 0,
            payBefore = isWaiting ? ToUtc(booking.HoldUntil!.Value) : (DateTime?)null,
            secondsLeft = isWaiting ? GetSecondsLeft(booking.HoldUntil!.Value) : 0
        };
    }

    private static object? CreateCheckIn(Booking booking, byte[]? qrImage)
    {
        if (booking.CheckInCode == null)
        {
            return null;
        }

        string codeStatus = GetCheckInCodeStatus(booking);
        bool isUsable = codeStatus == "NotYet" || codeStatus == "Valid";
        DateTime? expiresAt = null;
        int secondsLeft = 0;

        if (booking.HoldUntil != null)
        {
            expiresAt = ToUtc(booking.HoldUntil.Value);
            if (isUsable)
            {
                secondsLeft = GetSecondsLeft(booking.HoldUntil.Value);
            }
        }

        return new
        {
            code = booking.CheckInCode,
            status = codeStatus,
            validFrom = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour),
            expiresAt,
            secondsLeft,
            qrImage = qrImage == null ? null : "data:image/png;base64," + Convert.ToBase64String(qrImage)
        };
    }

    private static string GetCheckInCodeStatus(Booking booking)
    {
        switch (BookingService.GetCurrentStatus(booking))
        {
            case BookingStatus.Cancelled:
                return "Cancelled";
            case BookingStatus.NoShow:
                return "Expired";
            case BookingStatus.Confirmed:
                DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);
                return DateTime.UtcNow < checkInTime ? "NotYet" : "Valid";
            default:
                return "Used";
        }
    }

    private static decimal GetPaidAmount(Booking booking)
    {
        return booking.Payments.Where(x => x.Status == PaymentStatus.Succeeded).Sum(x => x.Amount);
    }

    private static decimal GetRemainingAmount(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        bool isClosed = status == BookingStatus.Cancelled || status == BookingStatus.Expired || status == BookingStatus.NoShow;
        if (isClosed)
        {
            return 0;
        }

        return Math.Max(booking.TotalPrice - GetPaidAmount(booking), 0);
    }

    private static List<CancellationStep> GetCancellationSteps(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        bool canCancel = status == BookingStatus.PendingPayment || status == BookingStatus.Confirmed;
        if (canCancel == false || booking.PaymentType == PaymentTypes.AtHotel)
        {
            return new List<CancellationStep>();
        }

        List<CancellationFee> fees = JsonSerializer.Deserialize<List<CancellationFee>>(booking.CancellationRules)!;
        DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);
        return BookingCalculator.GetCancellationSteps(fees, checkInTime, DateTime.UtcNow, booking.TotalPrice, booking.DepositPercent);
    }

    private static int GetSecondsLeft(DateTime deadline)
    {
        return Math.Max((int)(deadline - DateTime.UtcNow).TotalSeconds, 0);
    }

    private static DateTime ToUtc(DateTime value)
    {
        return DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
