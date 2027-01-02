using System.ComponentModel.DataAnnotations;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/reception")]
[Authorize(Roles = "Receptionist")]
public class ReceptionRefundController(RefundService refundService, RefundQueryService queryService) : ControllerBase
{
    [HttpGet("refunds")]
    public async Task<IActionResult> GetAll(string? status, [Range(1, 100000)] int page = 1)
    {
        return Ok(await queryService.GetPageAsync(status, page));
    }

    [HttpGet("refunds/{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        object? detail = await queryService.GetDetailAsync(id);
        if (detail == null)
        {
            return NotFound(new { code = "REFUND_NOT_FOUND" });
        }

        return Ok(detail);
    }

    [HttpGet("bookings/{bookingId}/refund-info")]
    public async Task<IActionResult> GetInfo(long bookingId)
    {
        RefundInfo? info = await refundService.GetInfoAsync(bookingId, null);
        if (info == null)
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        return Ok(info);
    }

    [RequestSizeLimit(RefundAnswer.MaxRequestSize)]
    [HttpPost("bookings/{bookingId}/refunds")]
    public async Task<IActionResult> Create(long bookingId, [FromForm] CreateReceptionRefundForm form)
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
        newRefund.Amount = form.Amount;
        newRefund.Reason = form.Reason.Trim();
        newRefund.Files = evidence.Files;

        RefundResult result = await refundService.CreateAsync(newRefund, CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [HttpPost("refunds/{id}/accept")]
    public async Task<IActionResult> Accept(long id)
    {
        RefundResult result = await refundService.AcceptAsync(id, CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [RequestSizeLimit(RefundAnswer.MaxRequestSize)]
    [HttpPost("refunds/{id}/submit")]
    public async Task<IActionResult> Submit(long id, [FromForm] SubmitRefundForm form)
    {
        EvidenceResult evidence = await EvidenceFileReader.ReadAsync(form.Files);
        if (evidence.Error != null)
        {
            return BadRequest(new { code = evidence.Error });
        }

        RefundResult result = await refundService.SubmitAsync(
            id, form.Amount, form.Note?.Trim(), evidence.Files, CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [HttpPost("refunds/{id}/reject")]
    public async Task<IActionResult> Reject(long id, RejectRefundRequest request)
    {
        RefundResult result = await refundService.RejectAsync(id, request.Reason.Trim(), CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [HttpPost("refunds/{id}/complete")]
    public async Task<IActionResult> Complete(long id, CompleteRefundRequest request)
    {
        RefundResult result = await refundService.CompleteAsync(
            id, request.Method, request.TransactionNo?.Trim(), CurrentUser.From(User));
        return RefundAnswer.From(result);
    }
}
