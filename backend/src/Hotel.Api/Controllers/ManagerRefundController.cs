using System.ComponentModel.DataAnnotations;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/manager/refunds")]
[Authorize(Roles = "Manager")]
public class ManagerRefundController(RefundService refundService, RefundQueryService queryService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(string? status, [Range(1, 100000)] int page = 1)
    {
        return Ok(await queryService.GetPageAsync(status, page));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(long id)
    {
        object? detail = await queryService.GetDetailAsync(id);
        if (detail == null)
        {
            return NotFound(new { code = "REFUND_NOT_FOUND" });
        }

        return Ok(detail);
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(long id)
    {
        RefundResult result = await refundService.ApproveAsync(id, CurrentUser.From(User));
        return RefundAnswer.From(result);
    }

    [HttpPost("{id}/reject")]
    public async Task<IActionResult> Reject(long id, RejectRefundRequest request)
    {
        RefundResult result = await refundService.RejectAsync(id, request.Reason.Trim(), CurrentUser.From(User));
        return RefundAnswer.From(result);
    }
}
