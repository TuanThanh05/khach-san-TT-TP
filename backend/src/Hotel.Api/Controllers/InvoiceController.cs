using Hotel.Api.Data;
using Hotel.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Controllers;

[ApiController]
public class InvoiceController(HotelDbContext db, SettingService settingService) : ControllerBase
{
    [Authorize(Roles = "Customer,Receptionist,Manager")]
    [HttpGet("api/bookings/{id}/invoice")]
    public async Task<IActionResult> Print(long id)
    {
        CurrentUser user = CurrentUser.From(User);
        Booking? booking = await db.Booking
            .Include(x => x.Items)
            .Include(x => x.Nights)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (booking == null || (user.Role == "Customer" && booking.UserId != user.Id))
        {
            return NotFound(new { code = "BOOKING_NOT_FOUND" });
        }

        if (booking.Status == BookingStatus.Cancelled || BookingCalculator.IsRoomPaid(booking) == false)
        {
            return Conflict(new { code = "ROOM_NOT_PAID" });
        }

        List<StayCharge> charges = await db.StayCharge.Where(x => x.BookingId == id).ToListAsync();
        Setting setting = await settingService.GetAsync();

        Response.Headers.CacheControl = "no-store";
        return Content(InvoicePage.Create(setting, booking, charges), "text/html; charset=utf-8");
    }
}
