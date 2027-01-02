namespace Hotel.Api.Services;

public class ReportPeriod
{
    private const int VietnamOffset = 7;

    public DateOnly From { get; }
    public DateOnly To { get; }
    public DateTime FromUtc { get; }
    public DateTime ToUtc { get; }

    public ReportPeriod(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
        FromUtc = from.ToDateTime(TimeOnly.MinValue).AddHours(-VietnamOffset);
        ToUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-VietnamOffset);
    }

    public static DateTime ToVietnamTime(DateTime utcTime)
    {
        return utcTime.AddHours(VietnamOffset);
    }
}
