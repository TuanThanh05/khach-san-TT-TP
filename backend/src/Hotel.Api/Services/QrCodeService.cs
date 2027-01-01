using Hotel.Api.Data;
using QRCoder;

namespace Hotel.Api.Services;

public class QrCodeService(IConfiguration config)
{
    public byte[]? CreateCheckInImage(Booking booking)
    {
        if (booking.CheckInCode == null)
        {
            return null;
        }

        string link = config["FrontendUrl"] + "/check-in#code=" + booking.CheckInCode;

        QRCodeGenerator generator = new QRCodeGenerator();
        QRCodeData data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
        PngByteQRCode image = new PngByteQRCode(data);
        return image.GetGraphic(8);
    }
}
