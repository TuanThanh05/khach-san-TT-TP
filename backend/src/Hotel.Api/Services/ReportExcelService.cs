using System.Globalization;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class ReportExcelService(ReportService reportService)
{
    public async Task<byte[]> CreateAsync(ReportPeriod period, bool isByMonth)
    {
        RevenueReport revenue = await reportService.GetRevenueAsync(period, isByMonth);
        OccupancyReport occupancy = await reportService.GetOccupancyAsync(period);
        BookingReport bookings = await reportService.GetBookingsAsync(period);
        List<TransactionItem> transactions = await reportService.GetTransactionsAsync(period);

        ExcelFile file = new ExcelFile();
        file.AddSheet("Tổng quan", CreateSummary(period, revenue, occupancy, bookings));
        file.AddSheet("Doanh thu", CreateRevenue(isByMonth ? "Tháng" : "Ngày", revenue.Periods, false));
        file.AddSheet("Cách trả", CreateRevenue("Cách trả", revenue.Methods, true));
        file.AddSheet("Công suất phòng", CreateOccupancy(occupancy));
        file.AddSheet("Giao dịch", CreateTransactions(transactions));
        return file.Create();
    }

    private static List<object?[]> CreateSummary(
        ReportPeriod period, RevenueReport revenue, OccupancyReport occupancy, BookingReport bookings)
    {
        List<object?[]> rows = new List<object?[]>();
        rows.Add(new object?[] { "Mục", "Giá trị" });
        rows.Add(new object?[] { "Từ ngày", FormatDate(period.From) });
        rows.Add(new object?[] { "Đến ngày", FormatDate(period.To) });
        rows.Add(new object?[] { "Đã thu", revenue.Collected });
        rows.Add(new object?[] { "Đã hoàn", revenue.Refunded });
        rows.Add(new object?[] { "Còn lại", revenue.Net });
        rows.Add(new object?[] { "Công suất phòng (%)", occupancy.Percent });
        rows.Add(new object?[] { "Tổng số đơn", bookings.Total });
        rows.Add(new object?[] { "Đơn từ web", bookings.FromWeb });
        rows.Add(new object?[] { "Đơn tại quầy", bookings.FromReception });
        rows.Add(new object?[] { "Đơn đã hủy", bookings.Cancelled });
        rows.Add(new object?[] { "Tỷ lệ hủy (%)", bookings.CancelledPercent });
        rows.Add(new object?[] { "Đơn không tới", bookings.NoShow });
        rows.Add(new object?[] { "Tỷ lệ không tới (%)", bookings.NoShowPercent });
        rows.Add(new object?[] { "Đơn chưa thanh toán xong", bookings.Unpaid });
        return rows;
    }

    private static List<object?[]> CreateRevenue(string firstColumn, List<RevenueLine> lines, bool isMethod)
    {
        List<object?[]> rows = new List<object?[]>();
        rows.Add(new object?[] { firstColumn, "Đã thu", "Đã hoàn", "Còn lại" });
        foreach (RevenueLine line in lines)
        {
            string label = isMethod ? GetMethodName(line.Label) : line.Label;
            rows.Add(new object?[] { label, line.Collected, line.Refunded, line.Net });
        }

        return rows;
    }

    private static List<object?[]> CreateOccupancy(OccupancyReport report)
    {
        List<object?[]> rows = new List<object?[]>();
        rows.Add(new object?[] { "Hạng phòng", "Số phòng", "Đêm có khách", "Tổng số đêm", "Công suất (%)" });
        foreach (OccupancyLine line in report.RoomTiers)
        {
            rows.Add(new object?[] { line.RoomTierName, line.RoomCount, line.UsedNights, line.TotalNights, line.Percent });
        }

        return rows;
    }

    private static List<object?[]> CreateTransactions(List<TransactionItem> transactions)
    {
        List<object?[]> rows = new List<object?[]>();
        rows.Add(new object?[] { "Thời gian", "Loại", "Mã đơn", "Khách", "Cách trả", "Số tiền", "Mã giao dịch", "Nhân viên" });
        foreach (TransactionItem item in transactions)
        {
            string time = ReportPeriod.ToVietnamTime(item.Time).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            string type = item.Type == "Payment" ? "Thu" : "Hoàn";
            rows.Add(new object?[]
            {
                time, type, item.BookingCode, item.CustomerName, GetMethodName(item.Method),
                item.Amount, item.TransactionNo, item.StaffName
            });
        }

        return rows;
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string GetMethodName(string method)
    {
        return method switch
        {
            PaymentMethods.Cash => "Tiền mặt",
            PaymentMethods.Card => "Thẻ",
            PaymentMethods.Transfer => "Chuyển khoản",
            _ => "VNPAY"
        };
    }
}
