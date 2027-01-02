using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class CancellationStep
{
    public DateTime? From { get; set; }
    public DateTime? Until { get; set; }
    public int Percent { get; set; }
    public decimal Fee { get; set; }
    public decimal? RefundIfDeposit { get; set; }
    public decimal RefundIfFull { get; set; }
}

public static class BookingCalculator
{
    public static decimal GetTotal(List<NightPrice> nights, int quantity)
    {
        return nights.Sum(x => x.Price) * quantity;
    }

    public static decimal GetTaxAmount(decimal total, int taxPercent)
    {
        return Round(total * taxPercent / (100 + taxPercent));
    }

    public static decimal GetDeposit(decimal total, int depositPercent)
    {
        return Round(total * depositPercent / 100);
    }

    public static bool CanPayDeposit(int depositPercent)
    {
        return depositPercent > 0 && depositPercent < 100;
    }

    public static decimal GetCancellationFee(decimal total, decimal paidAmount, int feePercent)
    {
        decimal fee = Round(total * feePercent / 100);
        return Math.Min(fee, paidAmount);
    }

    public static decimal GetPaidAmount(Booking booking)
    {
        return booking.Payments.Where(x => x.Status == PaymentStatus.Succeeded).Sum(x => x.Amount);
    }

    public static decimal GetRemainingAmount(Booking booking)
    {
        string status = BookingService.GetCurrentStatus(booking);
        bool isClosed = status == BookingStatus.Cancelled || status == BookingStatus.Expired || status == BookingStatus.NoShow;
        if (isClosed)
        {
            return 0;
        }

        return Math.Max(booking.TotalPrice + booking.ChargeAmount - GetPaidAmount(booking), 0);
    }

    public static bool IsRoomPaid(Booking booking)
    {
        return GetPaidAmount(booking) >= booking.TotalPrice;
    }

    public static void CloseIfSettled(Booking booking)
    {
        if (booking.Status == BookingStatus.AwaitingSettlement && GetRemainingAmount(booking) == 0)
        {
            booking.Status = BookingStatus.CheckedOut;
        }
    }

    public static DateTime GetCheckInTime(DateOnly startDate, int checkInHour)
    {
        DateTime vietnamTime = startDate.ToDateTime(new TimeOnly(checkInHour, 0));
        return DateTime.SpecifyKind(vietnamTime.AddHours(-7), DateTimeKind.Utc);
    }

    public static DateTime GetPaidCheckInDeadline(DateOnly startDate)
    {
        return GetCheckInTime(startDate.AddDays(1), 12);
    }

    public static int GetCancellationPercent(List<CancellationFee> fees, DateTime checkInTime, DateTime now)
    {
        List<CancellationFee> sortedFees = fees.OrderByDescending(x => x.MinHours).ToList();
        foreach (CancellationFee fee in sortedFees)
        {
            if (now <= checkInTime.AddHours(-fee.MinHours))
            {
                return fee.Percent;
            }
        }

        return sortedFees[sortedFees.Count - 1].Percent;
    }

    public static List<CancellationStep> GetCancellationSteps(
        List<CancellationFee> fees, DateTime checkInTime, DateTime now, decimal total, int depositPercent)
    {
        List<CancellationStep> steps = new List<CancellationStep>();
        DateTime? from = null;

        foreach (CancellationFee fee in fees.OrderByDescending(x => x.MinHours))
        {
            DateTime? until = null;
            if (fee.MinHours > 0)
            {
                until = checkInTime.AddHours(-fee.MinHours);
            }

            if (until != null && until < now)
            {
                continue;
            }

            CancellationStep step = new CancellationStep();
            step.From = from;
            step.Until = until;
            step.Percent = fee.Percent;
            step.Fee = Round(total * fee.Percent / 100);
            step.RefundIfFull = total - GetCancellationFee(total, total, fee.Percent);

            if (CanPayDeposit(depositPercent))
            {
                decimal deposit = GetDeposit(total, depositPercent);
                step.RefundIfDeposit = deposit - GetCancellationFee(total, deposit, fee.Percent);
            }

            steps.Add(step);
            from = until;
        }

        return steps;
    }

    private static decimal Round(decimal value)
    {
        return Math.Round(value, 0, MidpointRounding.AwayFromZero);
    }
}
