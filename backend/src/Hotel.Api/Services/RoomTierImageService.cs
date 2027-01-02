using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class RoomTierImageResult
{
    public string? Error { get; set; }
    public RoomTierImage? Image { get; set; }

    public static RoomTierImageResult Fail(string error)
    {
        RoomTierImageResult result = new RoomTierImageResult();
        result.Error = error;
        return result;
    }
}

public class RoomTierImageService(HotelDbContext db, CloudinaryService cloudinaryService, AuditService auditService)
{
    private const int MaxImages = 8;
    private const int MaxFileSize = 4 * 1024 * 1024;

    public async Task<RoomTierImageResult> AddAsync(long roomTierId, IFormFile file)
    {
        if (cloudinaryService.IsConfigured() == false)
        {
            return RoomTierImageResult.Fail("IMAGE_STORAGE_NOT_CONFIGURED");
        }

        if (file.Length > MaxFileSize)
        {
            return RoomTierImageResult.Fail("IMAGE_TOO_LARGE");
        }

        using MemoryStream stream = new MemoryStream();
        await file.CopyToAsync(stream);
        byte[] content = stream.ToArray();

        string? extension = EvidenceFileReader.FindExtension(content);
        if (extension == null || extension == ".pdf")
        {
            return RoomTierImageResult.Fail("INVALID_IMAGE");
        }

        string? error = await CheckRoomTierAsync(roomTierId);
        if (error != null)
        {
            return RoomTierImageResult.Fail(error);
        }

        CloudinaryResult upload = await cloudinaryService.UploadAsync(content, EvidenceFileReader.GetContentType(extension));
        if (upload.Error != null)
        {
            return RoomTierImageResult.Fail(upload.Error);
        }

        try
        {
            RoomTierImageResult result = await SaveAsync(roomTierId, upload);
            if (result.Error != null)
            {
                await cloudinaryService.DeleteAsync(upload.PublicId);
            }

            return result;
        }
        catch
        {
            await cloudinaryService.DeleteAsync(upload.PublicId);
            throw;
        }
    }

    private async Task<RoomTierImageResult> SaveAsync(long roomTierId, CloudinaryResult upload)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM RoomTier WHERE Id = {0} FOR UPDATE", roomTierId);

        string? error = await CheckRoomTierAsync(roomTierId);
        if (error != null)
        {
            return RoomTierImageResult.Fail(error);
        }

        List<int> positions = await db.RoomTierImage
            .Where(x => x.RoomTierId == roomTierId)
            .Select(x => x.SortOrder)
            .ToListAsync();

        RoomTierImage image = new RoomTierImage();
        image.RoomTierId = roomTierId;
        image.Url = upload.Url;
        image.PublicId = upload.PublicId;
        image.SortOrder = positions.Count == 0 ? 0 : positions.Max() + 1;
        db.RoomTierImage.Add(image);
        await db.SaveChangesAsync();

        AuditLog log = new AuditLog();
        log.Category = "Room";
        log.Action = "AddRoomTierImage";
        log.EntityName = "RoomTier";
        log.EntityId = roomTierId.ToString();
        log.NewValues = JsonSerializer.Serialize(new { image.Id, image.Url });
        await auditService.LogAsync(log);

        await transaction.CommitAsync();

        RoomTierImageResult result = new RoomTierImageResult();
        result.Image = image;
        return result;
    }

    private async Task<string?> CheckRoomTierAsync(long roomTierId)
    {
        bool tierExists = await db.RoomTier.AnyAsync(x => x.Id == roomTierId);
        if (tierExists == false)
        {
            return "ROOM_TIER_NOT_FOUND";
        }

        int imageCount = await db.RoomTierImage.CountAsync(x => x.RoomTierId == roomTierId);
        if (imageCount >= MaxImages)
        {
            return "TOO_MANY_IMAGES";
        }

        return null;
    }
}
