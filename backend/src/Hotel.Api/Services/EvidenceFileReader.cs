using System.Text;
using Hotel.Api.Data;

namespace Hotel.Api.Services;

public class EvidenceResult
{
    public string? Error { get; set; }
    public List<RefundFile> Files { get; set; } = new List<RefundFile>();
}

public static class EvidenceFileReader
{
    public const int MaxFiles = 3;
    private const long MaxTotalSize = 4 * 1024 * 1024;

    public static async Task<EvidenceResult> ReadAsync(List<IFormFile>? uploads)
    {
        EvidenceResult result = new EvidenceResult();
        if (uploads == null)
        {
            return result;
        }

        if (uploads.Count > MaxFiles)
        {
            result.Error = "TOO_MANY_FILES";
            return result;
        }

        if (uploads.Sum(x => x.Length) > MaxTotalSize)
        {
            result.Error = "FILES_TOO_LARGE";
            return result;
        }

        foreach (IFormFile upload in uploads)
        {
            using MemoryStream stream = new MemoryStream();
            await upload.CopyToAsync(stream);
            byte[] content = stream.ToArray();

            string? extension = FindExtension(content);
            if (extension == null)
            {
                result.Error = "INVALID_FILE_TYPE";
                return result;
            }

            RefundFile file = new RefundFile();
            file.FileName = "bang-chung-" + (result.Files.Count + 1) + extension;
            file.ContentType = GetContentType(extension);
            file.Size = content.Length;
            file.Content = content;
            file.CreatedAt = DateTime.UtcNow;
            result.Files.Add(file);
        }

        return result;
    }

    private static string? FindExtension(byte[] content)
    {
        if (StartsWith(content, 0, [0xFF, 0xD8, 0xFF]))
        {
            return ".jpg";
        }

        if (StartsWith(content, 0, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ".png";
        }

        if (StartsWith(content, 0, Encoding.ASCII.GetBytes("RIFF")) && StartsWith(content, 8, Encoding.ASCII.GetBytes("WEBP")))
        {
            return ".webp";
        }

        if (StartsWith(content, 0, Encoding.ASCII.GetBytes("%PDF-")))
        {
            return ".pdf";
        }

        return null;
    }

    private static bool StartsWith(byte[] content, int position, byte[] expected)
    {
        if (content.Length < position + expected.Length)
        {
            return false;
        }

        for (int i = 0; i < expected.Length; i++)
        {
            if (content[position + i] != expected[i])
            {
                return false;
            }
        }

        return true;
    }

    private static string GetContentType(string extension)
    {
        switch (extension)
        {
            case ".jpg":
                return "image/jpeg";
            case ".png":
                return "image/png";
            case ".webp":
                return "image/webp";
            default:
                return "application/pdf";
        }
    }
}
