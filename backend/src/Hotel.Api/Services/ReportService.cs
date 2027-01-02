using System.Globalization;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class ReportService(HotelDbContext db)
{
    private const int MorningHour = 6;

    public async Task<RevenueReport> GetRevenueAsync(ReportPeriod period, bool isByMonth)
    {
        List<TransactionItem> transactions = await GetTransactionsAsync(period);
        string labelFormat = isByMonth ? "yyyy-MM" : "yyyy-MM-dd";

        RevenueReport report = new RevenueReport();
        for (DateOnly date = period.From; date <= period.To; date = date.AddDays(1))
        {
            string label = date.ToString(labelFormat, CultureInfo.InvariantCulture);
            if (report.Periods.Any(x => x.Label == label) == false)
            {
                report.Periods.Add(new RevenueLine { Label = label });
            }
        }

        string[] methods = { PaymentMethods.Vnpay, PaymentMethods.Cash, PaymentMethods.Card, PaymentMethods.Transfer };
        foreach (string method in methods)
        {
            report.Methods.Add(new RevenueLine { Label = method });
        }

        foreach (TransactionItem transaction in transactions)
        {
            string label = ReportPeriod.ToVietnamTime(transaction.Time).ToString(labelFormat, CultureInfo.InvariantCulture);
            RevenueLine periodLine = report.Periods.First(x => x.Label == label);
            RevenueLine methodLine = report.Methods.First(x => x.Label == transaction.Method);

            if (transaction.Type == "Payment")
            {
                report.Collected += transaction.Amount;
                periodLine.Collected += transaction.Amount;
                methodLine.Collected += transaction.Amount;
            }
            else
            {
                report.Refunded += transaction.Amount;
                periodLine.Refunded += transaction.Amount;
                methodLine.Refunded += transaction.Amount;
            }
        }

        return report;
    }

    public async Task<OccupancyReport> GetOccupancyAsync(ReportPeriod period)
    {
        DateOnly today = StayRuleService.GetToday();
        DateOnly lastNight = period.To < today ? period.To : today;

        List<RoomTier> tiers = await db.RoomTier.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        List<Room> rooms = await db.Room.AsNoTracking().Where(x => x.IsActive).ToListAsync();
        List<RoomStay> stays = await db.RoomStay
            .AsNoTracking()
            .Where(x => x.CheckedInAt < period.ToUtc.AddDays(1) && (x.LeftAt == null || x.LeftAt > period.FromUtc))
            .ToListAsync();

        OccupancyReport report = new OccupancyReport();
        foreach (RoomTier tier in tiers)
        {
            List<long> roomIds = rooms.Where(x => x.RoomTierId == tier.Id).Select(x => x.Id).ToList();
            if (roomIds.Count == 0)
            {
                continue;
            }

            OccupancyLine line = new OccupancyLine();
            line.RoomTierName = tier.Name;
            line.RoomCount = roomIds.Count;

            for (DateOnly night = period.From; night <= lastNight; night = night.AddDays(1))
            {
                DateTime nextMorning = BookingCalculator.GetCheckInTime(night.AddDays(1), MorningHour);
                line.UsedNights += roomIds.Count(id => stays.Any(x => x.RoomId == id && IsInRoom(x, nextMorning)));
                line.TotalNights += roomIds.Count;
            }

            report.RoomTiers.Add(line);
            report.UsedNights += line.UsedNights;
            report.TotalNights += line.TotalNights;
        }

        return report;
    }

    public async Task<BookingReport> GetBookingsAsync(ReportPeriod period)
    {
        List<Booking> bookings = await db.Booking
            .AsNoTracking()
            .Where(x => x.CreatedAt >= period.FromUtc && x.CreatedAt < period.ToUtc)
            .ToListAsync();

        BookingReport report = new BookingReport();
        foreach (Booking booking in bookings)
        {
            string status = BookingService.GetCurrentStatus(booking);
            bool isReleased = status == BookingStatus.Cancelled && booking.CancelledAt == null;
            if (status == BookingStatus.PendingPayment || status == BookingStatus.Expired || isReleased)
            {
                report.Unpaid++;
                continue;
            }

            report.Total++;
            if (booking.Source == BookingSources.WalkIn)
            {
                report.FromReception++;
            }
            else
            {
                report.FromWeb++;
            }

            if (status == BookingStatus.Cancelled)
            {
                report.Cancelled++;
            }

            if (status == BookingStatus.NoShow)
            {
                report.NoShow++;
            }
        }

        return report;
    }

    public async Task<List<TransactionItem>> GetTransactionsAsync(ReportPeriod period)
    {
        List<Payment> payments = await db.Payment
            .AsNoTracking()
            .Include(x => x.Booking)
            .Where(x => x.PaidAt >= period.FromUtc && x.PaidAt < period.ToUtc)
            .Where(x =>
                x.Status == PaymentStatus.Succeeded ||
                x.Status == PaymentStatus.NeedsRefund ||
                x.Status == PaymentStatus.Refunded)
            .ToListAsync();

        List<RefundRequest> refunds = await db.RefundRequest
            .AsNoTracking()
            .Include(x => x.Booking)
            .Where(x => x.Status == RefundStatus.Refunded)
            .Where(x => x.RefundedAt >= period.FromUtc && x.RefundedAt < period.ToUtc)
            .ToListAsync();

        List<TransactionItem> items = new List<TransactionItem>();
        foreach (Payment payment in payments)
        {
            TransactionItem item = CreateItem("Payment", payment.Booking!, payment.PaidAt!.Value);
            item.Method = payment.Method;
            item.Amount = payment.Amount;
            item.TransactionNo = payment.TransactionNo;
            item.StaffName = payment.CollectedByName;
            items.Add(item);
        }

        foreach (RefundRequest refund in refunds)
        {
            TransactionItem item = CreateItem("Refund", refund.Booking!, refund.RefundedAt!.Value);
            item.Method = refund.RefundMethod!;
            item.Amount = refund.Amount;
            item.TransactionNo = refund.TransactionNo;
            item.StaffName = refund.RefundedByName;
            items.Add(item);
        }

        return items.OrderByDescending(x => x.Time).ToList();
    }

    public static decimal GetPercent(int part, int total)
    {
        if (total == 0)
        {
            return 0;
        }

        return Math.Round(part * 100m / total, 1, MidpointRounding.AwayFromZero);
    }

    private static bool IsInRoom(RoomStay stay, DateTime time)
    {
        return stay.CheckedInAt <= time && (stay.LeftAt == null || stay.LeftAt > time);
    }

    private static TransactionItem CreateItem(string type, Booking booking, DateTime time)
    {
        TransactionItem item = new TransactionItem();
        item.Type = type;
        item.Time = DateTime.SpecifyKind(time, DateTimeKind.Utc);
        item.BookingId = booking.Id;
        item.BookingCode = booking.Code;
        item.CustomerName = booking.ContactName;
        return item;
    }
}
