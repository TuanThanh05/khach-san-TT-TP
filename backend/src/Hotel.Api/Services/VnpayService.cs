using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class VnpayService(IConfiguration config)
{
    public bool IsConfigured()
    {
        return string.IsNullOrEmpty(config["Vnpay:Url"]) == false
            && string.IsNullOrEmpty(config["Vnpay:TmnCode"]) == false
            && string.IsNullOrEmpty(config["Vnpay:HashSecret"]) == false;
    }

    public string CreatePaymentUrl(Payment payment, string bookingCode, DateTime expireAt, string ipAddress)
    {
        Dictionary<string, string> values = new Dictionary<string, string>();
        values["vnp_Version"] = "2.1.0";
        values["vnp_Command"] = "pay";
        values["vnp_TmnCode"] = config["Vnpay:TmnCode"]!;
        values["vnp_Amount"] = (payment.Amount * 100).ToString("0", CultureInfo.InvariantCulture);
        values["vnp_CurrCode"] = "VND";
        values["vnp_TxnRef"] = payment.Code;
        values["vnp_OrderInfo"] = "Thanh toan don " + bookingCode;
        values["vnp_OrderType"] = "other";
        values["vnp_Locale"] = "vn";
        values["vnp_ReturnUrl"] = config["FrontendUrl"] + "/payment-result";
        values["vnp_IpAddr"] = ipAddress;
        values["vnp_CreateDate"] = ToVietnamTime(payment.CreatedAt);
        values["vnp_ExpireDate"] = ToVietnamTime(expireAt);

        string data = CreateDataToSign(values);
        return config["Vnpay:Url"] + "?" + data + "&vnp_SecureHash=" + Sign(data);
    }

    public bool IsValidSignature(Dictionary<string, string> values)
    {
        string receivedHash = values.GetValueOrDefault("vnp_SecureHash") ?? "";
        string correctHash = Sign(CreateDataToSign(values));

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(receivedHash.ToLowerInvariant()),
            Encoding.UTF8.GetBytes(correctHash));
    }

    private static string CreateDataToSign(Dictionary<string, string> values)
    {
        List<string> parts = new List<string>();
        foreach (string name in values.Keys.Order(StringComparer.Ordinal))
        {
            string? value = values[name];
            bool isSignature = name == "vnp_SecureHash" || name == "vnp_SecureHashType";
            if (isSignature || name.StartsWith("vnp_") == false || string.IsNullOrEmpty(value))
            {
                continue;
            }

            parts.Add(Encode(name) + "=" + Encode(value));
        }

        return string.Join("&", parts);
    }

    private static string Encode(string value)
    {
        return WebUtility.UrlEncode(value)
            .Replace("!", "%21")
            .Replace("(", "%28")
            .Replace(")", "%29");
    }

    private string Sign(string data)
    {
        byte[] key = Encoding.UTF8.GetBytes(config["Vnpay:HashSecret"]!);
        byte[] hash = HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ToVietnamTime(DateTime utcTime)
    {
        return utcTime.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    }
}
