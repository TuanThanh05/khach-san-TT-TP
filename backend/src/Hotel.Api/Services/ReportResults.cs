namespace Hotel.Api.Services;

public class RevenueLine
{
    public string Label { get; set; } = "";
    public decimal Collected { get; set; }
    public decimal Refunded { get; set; }
    public decimal Net => Collected - Refunded;
}

public class RevenueReport
{
    public decimal Collected { get; set; }
    public decimal Refunded { get; set; }
    public decimal Net => Collected - Refunded;
    public List<RevenueLine> Periods { get; set; } = new List<RevenueLine>();
    public List<RevenueLine> Methods { get; set; } = new List<RevenueLine>();
}

public class OccupancyLine
{
    public string RoomTierName { get; set; } = "";
    public int RoomCount { get; set; }
    public int UsedNights { get; set; }
    public int TotalNights { get; set; }
    public decimal Percent => ReportService.GetPercent(UsedNights, TotalNights);
}

public class OccupancyReport
{
    public int UsedNights { get; set; }
    public int TotalNights { get; set; }
    public decimal Percent => ReportService.GetPercent(UsedNights, TotalNights);
    public List<OccupancyLine> RoomTiers { get; set; } = new List<OccupancyLine>();
}

public class BookingReport
{
    public int Total { get; set; }
    public int FromWeb { get; set; }
    public int FromReception { get; set; }
    public int Cancelled { get; set; }
    public decimal CancelledPercent => ReportService.GetPercent(Cancelled, Total);
    public int NoShow { get; set; }
    public decimal NoShowPercent => ReportService.GetPercent(NoShow, Total);
    public int Unpaid { get; set; }
}

public class TransactionItem
{
    public string Type { get; set; } = "";
    public DateTime Time { get; set; }
    public long BookingId { get; set; }
    public string BookingCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Method { get; set; } = "";
    public decimal Amount { get; set; }
    public string? TransactionNo { get; set; }
    public string? StaffName { get; set; }
}
