using System.Net.Sockets;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
public class PaymentController(PaymentService paymentService, ILogger<PaymentController> logger) : ControllerBase
{
    [Authorize(Roles = "Customer")]
    [HttpPost("api/bookings/{id}/pay")]
    public async Task<IActionResult> Pay(long id)
    {
        long userId = long.Parse(User.FindFirst("sub")!.Value);
        PaymentLinkResult result = await paymentService.CreateVnpayLinkAsync(id, userId, GetIpAddress());
        return LinkResponse(result);
    }

    [Authorize(Roles = "Customer")]
    [HttpGet("api/bookings/{id}/remaining")]
    public async Task<IActionResult> GetRemaining(long id)
    {
        long userId = long.Parse(User.FindFirst("sub")!.Value);
        RemainingResult result = await paymentService.GetRemainingAsync(id, userId);

        if (result.Error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error });
        }

        return Ok(new
        {
            bookingId = result.BookingId,
            code = result.Code,
            now = result.Now,
            totalPrice = result.TotalPrice,
            chargeAmount = result.ChargeAmount,
            paidAmount = result.PaidAmount,
            remainingAmount = result.RemainingAmount,
            canPayOnline = result.CanPayOnline,
            payMinutes = result.PayMinutes
        });
    }

    [Authorize(Roles = "Customer")]
    [HttpPost("api/bookings/{id}/pay-remaining")]
    public async Task<IActionResult> PayRemaining(long id)
    {
        long userId = long.Parse(User.FindFirst("sub")!.Value);
        PaymentLinkResult result = await paymentService.CreateRemainingLinkAsync(id, userId, GetIpAddress());
        return LinkResponse(result);
    }

    private IActionResult LinkResponse(PaymentLinkResult result)
    {
        if (result.Error == "BOOKING_NOT_FOUND")
        {
            return NotFound(new { code = result.Error });
        }

        if (result.Error != null)
        {
            return Conflict(new { code = result.Error });
        }

        return Ok(new { paymentUrl = result.Url });
    }

    [AllowAnonymous]
    [HttpGet("api/payments/vnpay/ipn")]
    public async Task<IActionResult> VnpayIpn()
    {
        try
        {
            Dictionary<string, string> values = Request.Query.ToDictionary(x => x.Key, x => x.Value.ToString());
            PaymentResult result = await paymentService.ProcessVnpayAsync(values);

            switch (result.Error)
            {
                case "INVALID_SIGNATURE":
                    return VnpayAnswer("97", "Invalid signature");
                case "PAYMENT_NOT_FOUND":
                    return VnpayAnswer("01", "Order not found");
                case "INVALID_AMOUNT":
                    return VnpayAnswer("04", "Invalid amount");
            }

            if (result.IsAlreadyProcessed)
            {
                return VnpayAnswer("02", "Order already confirmed");
            }

            return VnpayAnswer("00", "Confirm Success");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Cannot process VNPAY notification");
            return VnpayAnswer("99", "Unknown error");
        }
    }

    [AllowAnonymous]
    [HttpPost("api/payments/vnpay/return")]
    public async Task<IActionResult> VnpayReturn(Dictionary<string, string> values)
    {
        PaymentResult result = await paymentService.ProcessVnpayAsync(values);
        if (result.Error != null)
        {
            return BadRequest(new { code = result.Error });
        }

        return Ok(new { status = result.Status, bookingId = result.BookingId });
    }

    private IActionResult VnpayAnswer(string code, string message)
    {
        return new JsonResult(new Dictionary<string, string> { ["RspCode"] = code, ["Message"] = message });
    }

    private string GetIpAddress()
    {
        var address = HttpContext.Connection.RemoteIpAddress;
        if (address != null && address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return "127.0.0.1";
        }

        return address.ToString();
    }
}
