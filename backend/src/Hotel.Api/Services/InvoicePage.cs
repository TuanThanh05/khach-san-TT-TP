using System.Globalization;
using System.Net;
using System.Text;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public static class InvoicePage
{
    public static string Create(Setting setting, Booking booking, List<StayCharge> charges)
    {
        BookingItem item = booking.Items[0];
        DateTime now = DateTime.UtcNow.AddHours(7);
        decimal paidAmount = BookingCalculator.GetPaidAmount(booking);
        decimal remainingAmount = BookingCalculator.GetRemainingAmount(booking);
        List<StayCharge> activeCharges = charges.Where(x => x.VoidedAt == null).OrderBy(x => x.Id).ToList();

        return $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
            <meta charset="utf-8">
            <title>Hóa đơn {{booking.Code}}</title>
            <style>
                @page { size: A4; margin: 15mm; }
                body { font-family: "Times New Roman", serif; font-size: 12pt; color: #000; }
                h1 { font-size: 17pt; text-align: center; margin: 14px 0 2px; }
                h2 { font-size: 13pt; margin: 16px 0 4px; }
                .center { text-align: center; }
                table { width: 100%; border-collapse: collapse; }
                th, td { border: 1px solid #000; padding: 5px; text-align: left; }
                .money { text-align: right; white-space: nowrap; }
                tr { break-inside: avoid; }
                .total td { font-weight: bold; }
                .note { font-size: 11pt; font-style: italic; margin-top: 16px; }
            </style>
            </head>
            <body>
            <div><b>{{Show(setting.HotelName)}}</b></div>
            <div>{{Show(setting.Address)}}</div>
            <div>Điện thoại: {{Show(setting.Phone)}}. Mã số thuế: {{Show(setting.TaxCode)}}</div>
            <h1>HÓA ĐƠN</h1>
            <div class="center">Số: HD-{{booking.Code}}</div>
            <p>
                Khách hàng: <b>{{Show(booking.ContactName)}}</b><br>
                Hạng phòng: {{Show(item.RoomTierName)}}, {{item.Quantity}} phòng<br>
                Thời gian: {{FormatDate(booking.StartDate)}} đến {{FormatDate(booking.EndDate)}}
            </p>
            <h2>1. Tiền phòng (đã thanh toán)</h2>
            <table>
                <tr><th>Đêm</th><th class="money">Đơn giá</th><th class="money">Số phòng</th><th class="money">Thành tiền</th></tr>
                {{CreateNightRows(booking, item.Quantity)}}
                {{CreateTaxRow(booking)}}
                <tr class="total"><td colspan="3">Tổng tiền phòng</td><td class="money">{{FormatMoney(booking.TotalPrice)}}</td></tr>
            </table>
            {{CreateChargeTable(booking, activeCharges)}}
            <h2>Thanh toán</h2>
            <table>
                <tr class="total"><td>Tổng cộng</td><td class="money">{{FormatMoney(booking.TotalPrice + booking.ChargeAmount)}}</td></tr>
                <tr><td>Đã thanh toán</td><td class="money">{{FormatMoney(paidAmount)}}</td></tr>
                <tr class="total"><td>Còn lại</td><td class="money">{{FormatMoney(remainingAmount)}}</td></tr>
            </table>
            <p class="note">
                In lúc {{now.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)}}.
                Bản mô phỏng phục vụ đồ án, không có giá trị thay thế hóa đơn điện tử.
            </p>
            </body>
            </html>
            """;
    }

    private static string CreateNightRows(Booking booking, int quantity)
    {
        StringBuilder rows = new StringBuilder();
        foreach (BookingNight night in booking.Nights.OrderBy(x => x.Date))
        {
            rows.Append("<tr>");
            rows.Append($"<td>{FormatDate(night.Date)}</td>");
            rows.Append($"<td class=\"money\">{FormatMoney(night.Price)}</td>");
            rows.Append($"<td class=\"money\">{quantity}</td>");
            rows.Append($"<td class=\"money\">{FormatMoney(night.Price * quantity)}</td>");
            rows.Append("</tr>");
        }

        return rows.ToString();
    }

    private static string CreateTaxRow(Booking booking)
    {
        if (booking.TaxName == null)
        {
            return "";
        }

        string name = WebUtility.HtmlEncode(booking.TaxName);
        return $"<tr><td colspan=\"3\">Trong đó thuế {name} {booking.TaxPercent}%</td><td class=\"money\">{FormatMoney(booking.TaxAmount)}</td></tr>";
    }

    private static string CreateChargeTable(Booking booking, List<StayCharge> charges)
    {
        if (charges.Count == 0)
        {
            return "";
        }

        StringBuilder table = new StringBuilder("<h2>2. Phụ thu</h2><table>");
        table.Append("<tr><th>Nội dung</th><th>Phòng</th><th class=\"money\">Đơn giá</th><th class=\"money\">Số lượng</th><th class=\"money\">Thành tiền</th></tr>");
        foreach (StayCharge charge in charges)
        {
            table.Append("<tr>");
            table.Append($"<td>{WebUtility.HtmlEncode(charge.Name)}</td>");
            table.Append($"<td>{WebUtility.HtmlEncode(charge.RoomNumber ?? "")}</td>");
            table.Append($"<td class=\"money\">{FormatMoney(charge.UnitPrice)}</td>");
            table.Append($"<td class=\"money\">{charge.Quantity}</td>");
            table.Append($"<td class=\"money\">{FormatMoney(charge.Amount)}</td>");
            table.Append("</tr>");
        }

        table.Append($"<tr class=\"total\"><td colspan=\"4\">Tổng phụ thu</td><td class=\"money\">{FormatMoney(booking.ChargeAmount)}</td></tr></table>");
        return table.ToString();
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string FormatMoney(decimal amount)
    {
        return amount.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".") + "đ";
    }

    private static string Show(string? text)
    {
        return string.IsNullOrEmpty(text) ? "..............." : WebUtility.HtmlEncode(text);
    }
}
