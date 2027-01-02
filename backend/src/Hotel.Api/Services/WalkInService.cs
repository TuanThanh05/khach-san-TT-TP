using Hotel.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Hotel.Api.Services;

public class NewWalkIn
{
    public long RoomTierId { get; set; }
    public int Nights { get; set; }
    public int Quantity { get; set; }
    public decimal ExpectedTotal { get; set; }
    public string ContactName { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string? ContactEmail { get; set; }
    public string Method { get; set; } = "";
    public decimal ReceivedAmount { get; set; }
    public string? TransactionNo { get; set; }
}

public class WalkInService(UserManager<AppUser> userManager, BookingService bookingService)
{
    public async Task<BookingResult> CreateAsync(NewWalkIn request, CurrentUser staff)
    {
        string? moneyError = PaymentService.CheckReceivedAmount(request.Method, request.ReceivedAmount, request.ExpectedTotal);
        if (moneyError != null)
        {
            return BookingResult.Fail(moneyError);
        }

        NewBooking booking = new NewBooking();
        booking.Source = BookingSources.WalkIn;
        booking.RoomTierId = request.RoomTierId;
        booking.StartDate = StayRuleService.GetToday();
        booking.Nights = request.Nights;
        booking.Quantity = request.Quantity;
        booking.ExpectedTotal = request.ExpectedTotal;
        booking.PaymentType = PaymentTypes.AtHotel;
        booking.ContactName = request.ContactName;
        booking.ContactPhone = request.ContactPhone;
        booking.ContactEmail = request.ContactEmail;
        booking.CreatedByName = staff.Name;

        if (request.ContactEmail != null)
        {
            AppUser? customer = await userManager.FindByEmailAsync(request.ContactEmail);
            if (customer != null && await userManager.IsInRoleAsync(customer, "Customer"))
            {
                if (customer.LockReason != null)
                {
                    return BookingResult.Fail("CUSTOMER_LOCKED");
                }

                booking.UserId = customer.Id;
            }
        }

        BookingGuest guest = new BookingGuest();
        guest.FullName = request.ContactName;
        guest.Phone = request.ContactPhone;
        booking.Guests.Add(guest);

        Payment payment = new Payment();
        payment.Code = CodeGenerator.Create("P", 15);
        payment.Method = request.Method;
        payment.Amount = request.ExpectedTotal;
        payment.ReceivedAmount = request.ReceivedAmount;
        payment.TransactionNo = request.TransactionNo;
        payment.Status = PaymentStatus.Succeeded;
        payment.CollectedByUserId = staff.Id;
        payment.CollectedByName = staff.Name;
        payment.CreatedAt = DateTime.UtcNow;
        payment.PaidAt = payment.CreatedAt;
        booking.Payment = payment;

        return await bookingService.CreateAsync(booking);
    }
}
