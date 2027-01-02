using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class BookingEmailService(EmailService emailService, QrCodeService qrCodeService, ILogger<BookingEmailService> logger)
{
    public async Task SendConfirmationAsync(Booking booking, decimal paidAmount)
    {
        BookingItem item = booking.Items[0];
        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Đơn đặt phòng của bạn đã được xác nhận.</p>
            <table cellpadding="6">
                <tr><td>Mã đơn</td><td><b>{booking.Code}</b></td></tr>
                <tr><td>Mã nhận phòng</td><td><b>{booking.CheckInCode}</b></td></tr>
                <tr><td>Hạng phòng</td><td>{WebUtility.HtmlEncode(item.RoomTierName)}, {item.Quantity} phòng</td></tr>
                <tr><td>Nhận phòng</td><td>{booking.CheckInHour}:00 ngày {FormatDate(booking.StartDate)}</td></tr>
                <tr><td>Trả phòng</td><td>{booking.CheckOutHour}:00 ngày {FormatDate(booking.EndDate)}</td></tr>
                <tr><td>Tổng tiền</td><td>{FormatMoney(booking.TotalPrice)}</td></tr>
                <tr><td>Đã trả</td><td>{FormatMoney(paidAmount)}</td></tr>
                <tr><td>Còn lại</td><td>{FormatMoney(booking.TotalPrice - paidAmount)}</td></tr>
            </table>
            <p><img src="cid:qr" alt="Mã QR nhận phòng" width="220"></p>
            <p>Mã nhận phòng dùng được đến {FormatTime(booking.HoldUntil!.Value)}. Quét mã QR để xem lại đơn, bạn cần đăng nhập.</p>
            {CreatePolicyText(booking)}
            <p>Khi nhận phòng, bạn vui lòng đưa mã nhận phòng và giấy tờ tùy thân cho lễ tân. Không chia sẻ mã nhận phòng cho người lạ.</p>
            """;

        await SendSafelyAsync(booking, "Xác nhận đặt phòng " + booking.Code, html, qrCodeService.CreateCheckInImage(booking));
    }

    public async Task SendRefundNeededAsync(Booking booking, decimal amount)
    {
        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Chúng tôi đã nhận {FormatMoney(amount)} cho đơn {booking.Code}, nhưng đơn này không còn nhận thanh toán được nữa.</p>
            <p>Khoản tiền này đã được ghi nhận là cần hoàn lại. Khách sạn sẽ liên hệ với bạn để hoàn tiền.</p>
            """;

        await SendSafelyAsync(booking, "Khoản thanh toán cần hoàn lại " + booking.Code, html);
    }

    public async Task SendRemainingPaidAsync(Booking booking, decimal amount)
    {
        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Chúng tôi đã nhận {FormatMoney(amount)} cho đơn {booking.Code}.</p>
            <p>Đơn của bạn đã được thanh toán đủ {FormatMoney(booking.TotalPrice + booking.ChargeAmount)}.</p>
            """;

        await SendSafelyAsync(booking, "Đã thanh toán đủ đơn " + booking.Code, html);
    }

    public async Task SendCancelledAsync(Booking booking)
    {
        string refundText = "Đơn này không có khoản tiền nào cần hoàn lại.";
        if (booking.RefundAmount > 0)
        {
            refundText = $"Số tiền được hoàn lại: {FormatMoney(booking.RefundAmount)}. Khách sạn sẽ xử lý và thông báo cho bạn.";
        }

        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Đơn {booking.Code} đã được hủy lúc {FormatTime(booking.CancelledAt!.Value)}.</p>
            <p>Phí hủy: {FormatMoney(booking.CancellationFee)}.</p>
            <p>{refundText}</p>
            <p>Mã nhận phòng của đơn này không còn hiệu lực.</p>
            """;

        await SendSafelyAsync(booking, "Đã hủy đơn " + booking.Code, html);
    }

    public async Task SendRefundRejectedAsync(Booking booking, string reason)
    {
        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Yêu cầu hoàn tiền của đơn {booking.Code} không được chấp nhận.</p>
            <p>Lý do: {WebUtility.HtmlEncode(reason)}</p>
            """;

        await SendSafelyAsync(booking, "Kết quả yêu cầu hoàn tiền " + booking.Code, html);
    }

    public async Task SendRefundedAsync(Booking booking, decimal amount)
    {
        string html = $"""
            <p>Xin chào {WebUtility.HtmlEncode(booking.ContactName)},</p>
            <p>Khách sạn đã hoàn {FormatMoney(amount)} cho đơn {booking.Code}.</p>
            """;

        await SendSafelyAsync(booking, "Đã hoàn tiền " + booking.Code, html);
    }

    private async Task SendSafelyAsync(Booking booking, string subject, string html, byte[]? qrImage = null)
    {
        if (string.IsNullOrEmpty(booking.ContactEmail))
        {
            return;
        }

        try
        {
            await emailService.SendAsync(booking.ContactEmail, subject, html, qrImage);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Cannot send email for booking {BookingId}", booking.Id);
        }
    }

    private static string CreatePolicyText(Booking booking)
    {
        DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);

        if (booking.PaymentType == PaymentTypes.AtHotel && BookingCalculator.IsRoomPaid(booking) == false)
        {
            string deadline = FormatTime(booking.HoldUntil!.Value);
            return $"<p>Bạn chọn trả tiền tại khách sạn. Phòng được giữ đến {deadline}. Sau giờ này phòng có thể được bán cho khách khác.</p>";
        }

        List<CancellationFee> fees = JsonSerializer.Deserialize<List<CancellationFee>>(booking.CancellationRules)!;
        StringBuilder text = new StringBuilder("<p>Chính sách hủy, tính trên tổng tiền của đơn và không quá số tiền đã trả:</p><ul>");
        foreach (CancellationFee fee in fees.OrderByDescending(x => x.MinHours))
        {
            string time = "Sau các mốc trên";
            if (fee.MinHours > 0)
            {
                time = "Hủy trước " + FormatTime(checkInTime.AddHours(-fee.MinHours));
            }
            else if (fees.Count == 1)
            {
                time = "Hủy bất kỳ lúc nào";
            }

            text.Append($"<li>{time}: phí {fee.Percent}%</li>");
        }

        text.Append("</ul>");
        return text.ToString();
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string FormatTime(DateTime utcTime)
    {
        return utcTime.AddHours(7).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string FormatMoney(decimal amount)
    {
        return amount.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".") + "đ";
    }
}
