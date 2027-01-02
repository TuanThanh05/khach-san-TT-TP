using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hotel.Api.Services;

public class CloudinaryResult
{
    public string? Error { get; set; }
    public string Url { get; set; } = "";
    public string PublicId { get; set; } = "";
}

public class CloudinaryService(HttpClient httpClient, IConfiguration config, ILogger<CloudinaryService> logger)
{
    private const string BaseUrl = "https://api.cloudinary.com/v1_1/";
    private const string Folder = "khach-san/room-tiers/";

    public bool IsConfigured()
    {
        return string.IsNullOrEmpty(config["Cloudinary:CloudName"]) == false
            && string.IsNullOrEmpty(config["Cloudinary:ApiKey"]) == false
            && string.IsNullOrEmpty(config["Cloudinary:ApiSecret"]) == false;
    }

    public async Task<CloudinaryResult> UploadAsync(byte[] content, string contentType)
    {
        CloudinaryResult result = new CloudinaryResult();
        result.PublicId = Folder + Guid.NewGuid().ToString("N");

        Dictionary<string, string> values = new Dictionary<string, string>();
        values["public_id"] = result.PublicId;
        values["transformation"] = "c_limit,w_1920,h_1920";
        AddSignature(values);
        values["file"] = "data:" + contentType + ";base64," + Convert.ToBase64String(content);

        try
        {
            using HttpResponseMessage response = await SendAsync("upload", values);
            string body = await response.Content.ReadAsStringAsync();
            if (response.IsSuccessStatusCode == false)
            {
                logger.LogWarning("Cloudinary upload failed: {Status} {Body}", (int)response.StatusCode, body);
                bool isBadImage = response.StatusCode == HttpStatusCode.BadRequest;
                result.Error = isBadImage ? "INVALID_IMAGE" : "IMAGE_UPLOAD_FAILED";
                return result;
            }

            using JsonDocument document = JsonDocument.Parse(body);
            result.Url = document.RootElement.GetProperty("secure_url").GetString()!;
        }
        catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException)
        {
            logger.LogWarning(exception, "Cannot connect to Cloudinary");
            result.Error = "IMAGE_UPLOAD_FAILED";
        }

        return result;
    }

    public async Task DeleteAsync(string publicId)
    {
        if (IsConfigured() == false || string.IsNullOrEmpty(publicId))
        {
            return;
        }

        Dictionary<string, string> values = new Dictionary<string, string>();
        values["public_id"] = publicId;
        values["invalidate"] = "true";
        AddSignature(values);

        try
        {
            using HttpResponseMessage response = await SendAsync("destroy", values);
            if (response.IsSuccessStatusCode == false)
            {
                logger.LogWarning("Cannot delete image {PublicId}: {Status}", publicId, (int)response.StatusCode);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException)
        {
            logger.LogWarning(exception, "Cannot delete image {PublicId}", publicId);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string action, Dictionary<string, string> values)
    {
        string url = BaseUrl + config["Cloudinary:CloudName"] + "/image/" + action;
        using FormUrlEncodedContent form = new FormUrlEncodedContent(values);
        return await httpClient.PostAsync(url, form);
    }

    private void AddSignature(Dictionary<string, string> values)
    {
        values["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        IEnumerable<string> parts = values.Keys.Order(StringComparer.Ordinal).Select(name => name + "=" + values[name]);
        string data = string.Join("&", parts) + config["Cloudinary:ApiSecret"];
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(data));

        values["signature"] = Convert.ToHexString(hash).ToLowerInvariant();
        values["api_key"] = config["Cloudinary:ApiKey"]!;
    }
}
