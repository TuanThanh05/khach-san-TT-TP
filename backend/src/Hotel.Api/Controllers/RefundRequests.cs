using System.ComponentModel.DataAnnotations;
using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

public class CreateRefundForm
{
    [Required, MinLength(1), MaxLength(60)]
    public List<DateOnly>? Nights { get; set; }

    [Range(1, 100)]
    public int RoomCount { get; set; } = 1;

    [Required, StringLength(1000)]
    public string Reason { get; set; } = "";

    public List<IFormFile>? Files { get; set; }
}

public class CreateReceptionRefundForm : CreateRefundForm
{
    [Range(1, 10_000_000_000)]
    public long? Amount { get; set; }
}

public class SubmitRefundForm
{
    [Range(1, 10_000_000_000)]
    public long? Amount { get; set; }

    [StringLength(1000)]
    public string? Note { get; set; }

    public List<IFormFile>? Files { get; set; }
}

public class RejectRefundRequest
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = "";
}

public class CompleteRefundRequest
{
    [Required, AllowedValues(PaymentMethods.Cash, PaymentMethods.Transfer, PaymentMethods.Vnpay)]
    public string Method { get; set; } = "";

    [StringLength(50)]
    public string? TransactionNo { get; set; }
}

public static class RefundAnswer
{
    public const int MaxRequestSize = 5 * 1024 * 1024;

    public static IActionResult From(RefundResult result)
    {
        if (result.Error == "REFUND_NOT_FOUND" || result.Error == "BOOKING_NOT_FOUND")
        {
            return new NotFoundObjectResult(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return new ConflictObjectResult(new { code = result.Error });
        }

        RefundRequest request = result.Request!;
        return new OkObjectResult(new { id = request.Id, status = request.Status, amount = request.Amount });
    }
}
