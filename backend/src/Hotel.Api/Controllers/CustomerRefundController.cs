using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
public class CustomerRefundController(RefundService refundService, RefundQueryService queryService) : ControllerBase
{
    [Authorize(Roles = "Customer")]
    [HttpGet("api/bookings/{bookingId}/refund-info")]
    public async Task<IActionResult> GetInfo(long bookingId)
    {
        RefundInfo? info = await refundService.GetInfoAsync(bookingId, CurrentUser.From(User).Id);
        if (info == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(info);
    }

    [Authorize(Roles = "Customer")]
    [HttpGet("api/bookings/{bookingId}/refunds")]
    public async Task<IActionResult> GetAll(long bookingId)
    {
        return Ok(await queryService.GetForCustomerAsync(bookingId, CurrentUser.From(User).Id));
    }

    [Authorize(Roles = "Customer")]
    [RequestSizeLimit(RefundAnswer.MaxRequestSize)]
    [HttpPost("api/bookings/{bookingId}/refunds")]
    public async Task<IActionResult> Create(long bookingId, [FromForm] CreateRefundForm form)
    {
        EvidenceResult evidence = await EvidenceFileReader.ReadAsync(form.Files);
        if (evidence.Error != null)
        {
            return BadRequest(new { code = evidence.Error });
        }

        NewRefund newRefund = new NewRefund();
        newRefund.BookingId = bookingId;
        newRefund.Nights = form.Nights!;
        newRefund.RoomCount = form.RoomCount;
        newRefund.Reason = form.Reason.Trim();
        newRefund.Files = evidence.Files;

        RefundResult result = await refundService.CreateAsync(newRefund, CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [Authorize(Roles = "Customer,Receptionist,Manager")]
    [HttpGet("api/refund-files/{fileId}")]
    public async Task<IActionResult> Download(long fileId)
    {
        RefundFile? file = await queryService.GetFileAsync(fileId, CurrentUser.From(User));
        if (file == null)
        {
            return NotFound(new { code = "FILE_NOT_FOUND" });
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
