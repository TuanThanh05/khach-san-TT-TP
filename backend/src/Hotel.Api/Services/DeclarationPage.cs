using System.Globalization;
using System.Net;
using System.Text;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class DeclarationPage(DocumentProtector documentProtector)
{
    private const string Blank = "........................";

    public string Create(Setting setting, Booking booking, List<RoomStay> stays, List<StayGuest> guests)
    {
        List<RoomStay> currentStays = stays.Where(x => x.LeftAt == null).ToList();
        if (currentStays.Count == 0)
        {
            currentStays = stays;
        }

        string rooms = string.Join(", ", currentStays.Select(x => x.Room!.RoomNumber).Distinct().Order());
        DateTime startTime = stays.Min(x => x.CheckedInAt).AddHours(7);
        StayGuest representative = guests.First(x => x.IsRepresentative);
        DateTime now = DateTime.UtcNow.AddHours(7);

        return $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
            <meta charset="utf-8">
            <title>Phiếu khai báo lưu trú {{booking.Code}}</title>
            <style>
                @page { size: A4 landscape; margin: 15mm; }
                body { font-family: "Times New Roman", serif; font-size: 13pt; color: #000; }
                h1 { font-size: 17pt; text-align: center; margin: 14px 0 2px; }
                .center { text-align: center; }
                table { width: 100%; border-collapse: collapse; margin: 10px 0; }
                th, td { border: 1px solid #000; padding: 6px; text-align: left; vertical-align: top; }
                tr { break-inside: avoid; }
                .signs { display: flex; justify-content: space-around; text-align: center; margin-top: 18px; break-inside: avoid; }
                .signs p { margin: 0 0 70px; }
                .note { font-size: 11pt; font-style: italic; }
            </style>
            </head>
            <body>
            <div><b>{{Show(setting.HotelName)}}</b></div>
            <div>Địa chỉ lưu trú: {{Show(setting.Address)}}</div>
            <div>Điện thoại: {{Show(setting.Phone)}}</div>
            <h1>PHIẾU KHAI BÁO LƯU TRÚ</h1>
            <div class="center">Mã đơn: {{booking.Code}}</div>
            <p>
                Phòng: <b>{{Show(rooms)}}</b><br>
                Thời gian lưu trú: từ {{startTime.ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture)}}
                đến {{booking.CheckOutHour}}:00 ngày {{FormatDate(booking.EndDate)}}<br>
                Lý do lưu trú: {{Show(booking.StayReason)}}<br>
                Số người lưu trú: {{guests.Count}}
            </p>
            <table>
                <tr>
                    <th>STT</th><th>Họ và tên</th><th>Ngày sinh</th><th>Loại giấy tờ</th>
                    <th>Số giấy tờ</th><th>Nơi thường trú</th><th>Điện thoại</th>
                </tr>
                {{CreateRows(guests)}}
            </table>
            <p>Người khai: <b>{{Show(representative.FullName)}}</b>, khai thay cho tất cả những người có tên ở trên.</p>
            <div class="signs">
                <div><p><b>Người khai</b><br>(Ký, ghi rõ họ tên)</p>{{Show(representative.FullName)}}</div>
                <div><p><b>Lễ tân</b><br>(Ký, ghi rõ họ tên)</p>{{Blank}}</div>
            </div>
            <p class="note">
                In lúc {{now.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)}}.
                Phiếu dùng nội bộ để thu thập thông tin. Khách sạn vẫn phải thông báo lưu trú với cơ quan đăng ký cư trú.
            </p>
            </body>
            </html>
            """;
    }

    private string CreateRows(List<StayGuest> guests)
    {
        StringBuilder rows = new StringBuilder();
        int number = 1;

        foreach (StayGuest guest in guests.OrderByDescending(x => x.IsRepresentative).ThenBy(x => x.Id))
        {
            string? document = null;
            if (guest.DocumentEncrypted != null)
            {
                document = documentProtector.Decrypt(guest.DocumentEncrypted);
            }

            rows.Append("<tr>");
            rows.Append($"<td>{number}</td>");
            rows.Append($"<td>{Show(guest.FullName)}</td>");
            rows.Append($"<td>{FormatDate(guest.BirthDate)}</td>");
            rows.Append($"<td>{Show(GetDocumentName(guest.DocumentType))}</td>");
            rows.Append($"<td>{Show(document)}</td>");
            rows.Append($"<td>{Show(guest.Address)}</td>");
            rows.Append($"<td>{Show(guest.Phone)}</td>");
            rows.Append("</tr>");
            number++;
        }

        return rows.ToString();
    }

    private static string? GetDocumentName(string? type)
    {
        switch (type)
        {
            case CheckInService.CitizenId:
                return "Căn cước";
            case CheckInService.Passport:
                return "Hộ chiếu";
            default:
                return null;
        }
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string Show(string? text)
    {
        return string.IsNullOrEmpty(text) ? Blank : WebUtility.HtmlEncode(text);
    }
}
