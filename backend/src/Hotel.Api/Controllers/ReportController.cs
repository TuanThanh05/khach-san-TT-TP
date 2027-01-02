using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class ReportFilter : IValidatableObject
{
    private const int MaxDays = 366;

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    [AllowedValues("day", "month")]
    public string GroupBy { get; set; } = "day";

    public bool IsByMonth()
    {
        return GroupBy == "month";
    }

    public ReportPeriod GetPeriod()
    {
        DateOnly to = To ?? StayRuleService.GetToday();
        DateOnly from = From ?? new DateOnly(to.Year, to.Month, 1);
        return new ReportPeriod(from, to);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        DateOnly to = To ?? StayRuleService.GetToday();
        DateOnly from = From ?? new DateOnly(to.Year, to.Month, 1);
        int days = to.DayNumber - from.DayNumber + 1;
        if (days < 1 || days > MaxDays || to.Year > 2100 || from.Year < 2000)
        {
            yield return new ValidationResult("INVALID_PERIOD", new[] { nameof(From), nameof(To) });
        }
    }
}

public class TransactionFilter : ReportFilter
{
    [AllowedValues(null, "", "Payment", "Refund")]
    public string? Type { get; set; }

    [AllowedValues(null, "", PaymentMethods.Vnpay, PaymentMethods.Cash, PaymentMethods.Card, PaymentMethods.Transfer)]
    public string? Method { get; set; }

    [StringLength(50)]
    public string? Search { get; set; }

    [Range(1, 100000)]
    public int Page { get; set; } = 1;
}

[ApiController]
[Route("api/manager/reports")]
[Authorize(Roles = "Manager")]
public class ReportController(ReportService reportService, ReportExcelService excelService) : ControllerBase
{
    private const int PageSize = 20;
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("revenue")]
    public async Task<IActionResult> GetRevenue([FromQuery] ReportFilter filter)
    {
        return Ok(await reportService.GetRevenueAsync(filter.GetPeriod(), filter.IsByMonth()));
    }

    [HttpGet("occupancy")]
    public async Task<IActionResult> GetOccupancy([FromQuery] ReportFilter filter)
    {
        return Ok(await reportService.GetOccupancyAsync(filter.GetPeriod()));
    }

    [HttpGet("bookings")]
    public async Task<IActionResult> GetBookings([FromQuery] ReportFilter filter)
    {
        return Ok(await reportService.GetBookingsAsync(filter.GetPeriod()));
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> GetTransactions([FromQuery] TransactionFilter filter)
    {
        List<TransactionItem> transactions = await reportService.GetTransactionsAsync(filter.GetPeriod());

        if (string.IsNullOrEmpty(filter.Type) == false)
        {
            transactions = transactions.Where(x => x.Type == filter.Type).ToList();
        }

        if (string.IsNullOrEmpty(filter.Method) == false)
        {
            transactions = transactions.Where(x => x.Method == filter.Method).ToList();
        }

        if (string.IsNullOrWhiteSpace(filter.Search) == false)
        {
            string search = filter.Search.Trim();
            transactions = transactions.Where(x =>
                x.BookingCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (x.TransactionNo != null && x.TransactionNo.Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        return Ok(new
        {
            total = transactions.Count,
            page = filter.Page,
            pageSize = PageSize,
            items = transactions.Skip((filter.Page - 1) * PageSize).Take(PageSize)
        });
    }

    [HttpGet("excel")]
    public async Task<IActionResult> DownloadExcel([FromQuery] ReportFilter filter)
    {
        ReportPeriod period = filter.GetPeriod();
        byte[] content = await excelService.CreateAsync(period, filter.IsByMonth());
        string fileName = $"bao-cao-{period.From:yyyyMMdd}-{period.To:yyyyMMdd}.xlsx";

        Response.Headers.CacheControl = "no-store";
        return File(content, ExcelType, fileName);
    }
}
