using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class AddImageRequest
{
    [Required]
    public IFormFile? File { get; set; }
}

[ApiController]
[Route("api/room-tiers/{id}/images")]
[Authorize(Roles = "Manager")]
public class RoomTierImageController(RoomTierImageService imageService) : ControllerBase
{
    private const int MaxRequestSize = 4 * 1024 * 1024 + 100 * 1024;

    [HttpPost]
    [RequestSizeLimit(MaxRequestSize)]
    public async Task<IActionResult> Add(long id, [FromForm] AddImageRequest request)
    {
        RoomTierImageResult result = await imageService.AddAsync(id, request.File!);
        switch (result.Error)
        {
            case null:
                RoomTierImage image = result.Image!;
                return StatusCode(201, new { id = image.Id, url = image.Url, sortOrder = image.SortOrder });
            case "ROOM_TIER_NOT_FOUND":
                return NotFound(new { code = result.Error });
            case "TOO_MANY_IMAGES":
                return Conflict(new { code = result.Error });
            case "IMAGE_STORAGE_NOT_CONFIGURED":
                return StatusCode(503, new { code = result.Error });
            case "IMAGE_UPLOAD_FAILED":
                return StatusCode(502, new { code = result.Error });
            default:
                return BadRequest(new { code = result.Error });
        }
    }
}
