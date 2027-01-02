using System.Data;
using System.Text.Json;
using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class NewBooking
{
    public long? UserId { get; set; }
    public string Source { get; set; } = BookingSources.Web;
    public string? CreatedByName { get; set; }
    public Payment? Payment { get; set; }
    public long RoomTierId { get; set; }
    public DateOnly StartDate { get; set; }
    public int Nights { get; set; }
    public int Quantity { get; set; }
    public decimal ExpectedTotal { get; set; }
    public string PaymentType { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string? ContactEmail { get; set; }
    public bool IsForOthers { get; set; }
    public List<BookingGuest> Guests { get; set; } = new List<BookingGuest>();
}

public class BookingResult
{
    public string? Error { get; set; }
    public decimal? NewTotal { get; set; }
    public long? ExistingBookingId { get; set; }
    public Booking? Booking { get; set; }

    public static BookingResult Fail(string error)
    {
        BookingResult result = new BookingResult();
        result.Error = error;
        return result;
    }
}

public class BookingService(
    HotelDbContext db,
    SettingService settingService,
    StayRuleService stayRuleService,
    PriceService priceService,
    AvailabilityService availabilityService,
    BookingEmailService bookingEmailService,
    AuditService auditService)
{
    private const int AtHotelHoldHours = 4;
    private const int AtHotelMinimumHours = 2;
    private const int WalkInCancellationPercent = 50;

    public async Task<BookingResult> CreateAsync(NewBooking request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        bool isWalkIn = request.Source == BookingSources.WalkIn;
        if (request.UserId != null)
        {
            await LockUserAsync(request.UserId.Value);
        }

        await LockRoomTierAsync(request.RoomTierId);

        string? stayError = await stayRuleService.CheckAsync(request.StartDate, request.Nights, request.Quantity);
        if (stayError != null)
        {
            return BookingResult.Fail(stayError);
        }

        RoomTier? tier = await db.RoomTier.FirstOrDefaultAsync(x => x.Id == request.RoomTierId && x.IsActive);
        if (tier == null)
        {
            return BookingResult.Fail("ROOM_TIER_NOT_FOUND");
        }

        if (request.Guests.Count > tier.Capacity * request.Quantity)
        {
            return BookingResult.Fail("TOO_MANY_GUESTS");
        }

        Setting setting = await settingService.GetAsync();
        ManagerSetting managerSetting = await settingService.GetManagerAsync();
        string? paymentError = CheckPaymentType(request.PaymentType, setting, managerSetting);
        if (paymentError != null)
        {
            return BookingResult.Fail(paymentError);
        }

        Booking? unpaidBooking = null;
        if (isWalkIn == false)
        {
            unpaidBooking = await FindUnpaidBookingAsync(request.UserId!.Value, request.PaymentType);
        }

        if (unpaidBooking != null)
        {
            BookingResult result = BookingResult.Fail("UNPAID_BOOKING_EXISTS");
            result.ExistingBookingId = unpaidBooking.Id;
            return result;
        }

        DateOnly endDate = request.StartDate.AddDays(request.Nights);
        RoomAvailability availability = await availabilityService.LoadAsync(request.StartDate, endDate);
        int availableRooms = availability.CountFreeRooms(tier.Id, request.StartDate, request.Nights);
        if (availableRooms < request.Quantity)
        {
            return BookingResult.Fail("NOT_ENOUGH_ROOMS");
        }

        List<NightPrice> nightPrices = await priceService.GetNightPricesAsync(tier, request.StartDate, endDate);
        decimal totalPrice = BookingCalculator.GetTotal(nightPrices, request.Quantity);
        if (totalPrice != request.ExpectedTotal)
        {
            BookingResult result = BookingResult.Fail("PRICE_CHANGED");
            result.NewTotal = totalPrice;
            return result;
        }

        Booking booking = new Booking();
        booking.Code = CodeGenerator.Create("TT", 8);
        booking.UserId = request.UserId;
        booking.Source = request.Source;
        booking.CreatedByName = request.CreatedByName;
        booking.ContactName = request.ContactName;
        booking.ContactPhone = request.ContactPhone;
        booking.ContactEmail = request.ContactEmail;
        booking.IsForOthers = request.IsForOthers;
        booking.Guests = request.Guests;
        booking.StartDate = request.StartDate;
        booking.EndDate = endDate;
        booking.CheckInHour = managerSetting.CheckInHour;
        booking.CheckOutHour = managerSetting.CheckOutHour;
        booking.TotalPrice = totalPrice;
        booking.CreatedAt = DateTime.UtcNow;

        AddRooms(booking, tier, request.Quantity, nightPrices);
        await CopyPoliciesAsync(booking, managerSetting);
        SetPayment(booking, request.PaymentType, setting.HoldMinutes);
        if (isWalkIn)
        {
            SetWalkIn(booking, request.Payment!);
        }

        db.Booking.Add(booking);
        await db.SaveChangesAsync();
        await LogAsync("CreateBooking", booking);
        await transaction.CommitAsync();

        if (booking.PaymentType == PaymentTypes.AtHotel)
        {
            await bookingEmailService.SendConfirmationAsync(booking, BookingCalculator.GetPaidAmount(booking));
        }

        BookingResult success = new BookingResult();
        success.Booking = booking;
        return success;
    }

    public async Task<string?> ReleaseAsync(long bookingId, long userId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM Booking WHERE Id = {0} FOR UPDATE", bookingId);

        Booking? booking = await db.Booking.FirstOrDefaultAsync(x => x.Id == bookingId && x.UserId == userId);
        if (booking == null)
        {
            return "BOOKING_NOT_FOUND";
        }

        if (GetCurrentStatus(booking) != BookingStatus.PendingPayment)
        {
            return "BOOKING_NOT_PENDING";
        }

        booking.Status = BookingStatus.Cancelled;
        booking.HoldUntil = null;
        await db.SaveChangesAsync();
        await LogAsync("ReleaseBooking", booking);
        await transaction.CommitAsync();

        return null;
    }

    public static string GetCurrentStatus(Booking booking)
    {
        bool isOverdue = booking.HoldUntil != null && booking.HoldUntil <= DateTime.UtcNow;

        if (isOverdue && booking.Status == BookingStatus.PendingPayment)
        {
            return BookingStatus.Expired;
        }

        if (isOverdue && booking.Status == BookingStatus.Confirmed)
        {
            return BookingStatus.NoShow;
        }

        return booking.Status;
    }

    private async Task LockUserAsync(long userId)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM AspNetUsers WHERE Id = {0} FOR UPDATE", userId);
    }

    private async Task LockRoomTierAsync(long roomTierId)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT Id FROM RoomTier WHERE Id = {0} FOR UPDATE", roomTierId);
    }

    private static string? CheckPaymentType(string paymentType, Setting setting, ManagerSetting managerSetting)
    {
        if (paymentType != PaymentTypes.AtHotel && setting.IsVnpayEnabled == false)
        {
            return "ONLINE_PAYMENT_DISABLED";
        }

        if (paymentType == PaymentTypes.OnlineDeposit && BookingCalculator.CanPayDeposit(managerSetting.DepositPercent) == false)
        {
            return "DEPOSIT_NOT_ALLOWED";
        }

        return null;
    }

    private async Task<Booking?> FindUnpaidBookingAsync(long userId, string paymentType)
    {
        DateTime now = DateTime.UtcNow;
        if (paymentType == PaymentTypes.AtHotel)
        {
            return await db.Booking.FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.PaymentType == PaymentTypes.AtHotel &&
                x.Status == BookingStatus.Confirmed &&
                x.HoldUntil > now &&
                x.Payments.Any(p => p.Status == PaymentStatus.Succeeded) == false);
        }

        return await db.Booking.FirstOrDefaultAsync(x =>
            x.UserId == userId && x.Status == BookingStatus.PendingPayment && x.HoldUntil > now);
    }

    private static void AddRooms(Booking booking, RoomTier tier, int quantity, List<NightPrice> nightPrices)
    {
        BookingItem item = new BookingItem();
        item.RoomTierId = tier.Id;
        item.RoomTierName = tier.Name;
        item.Quantity = quantity;
        booking.Items.Add(item);

        foreach (NightPrice nightPrice in nightPrices)
        {
            BookingNight night = new BookingNight();
            night.Date = nightPrice.Date;
            night.Price = nightPrice.Price;
            night.SeasonName = nightPrice.SeasonName;
            booking.Nights.Add(night);
        }
    }

    private async Task CopyPoliciesAsync(Booking booking, ManagerSetting managerSetting)
    {
        booking.DepositPercent = managerSetting.DepositPercent;

        Tax? tax = await db.Tax.FirstOrDefaultAsync(x => x.IsActive);
        if (tax != null)
        {
            booking.TaxName = tax.Name;
            booking.TaxPercent = tax.Percent;
            booking.TaxAmount = BookingCalculator.GetTaxAmount(booking.TotalPrice, tax.Percent);
        }

        List<CancellationFee> cancellationFees = await db.CancellationFee.ToListAsync();
        booking.CancellationRules = JsonSerializer.Serialize(cancellationFees);

        List<LateCheckoutFee> lateFees = await db.LateCheckoutFee.ToListAsync();
        booking.LateCheckoutRules = JsonSerializer.Serialize(lateFees);
    }

    private static void SetPayment(Booking booking, string paymentType, int holdMinutes)
    {
        booking.PaymentType = paymentType;
        DateTime now = DateTime.UtcNow;

        if (paymentType == PaymentTypes.AtHotel)
        {
            DateTime checkInTime = BookingCalculator.GetCheckInTime(booking.StartDate, booking.CheckInHour);
            DateTime deadline = checkInTime.AddHours(AtHotelHoldHours);
            DateTime minimumDeadline = now.AddHours(AtHotelMinimumHours);

            booking.Status = BookingStatus.Confirmed;
            booking.AmountDueNow = 0;
            booking.CheckInCode = CodeGenerator.Create("", 10);
            booking.HoldUntil = deadline > minimumDeadline ? deadline : minimumDeadline;
            return;
        }

        booking.Status = BookingStatus.PendingPayment;
        booking.HoldUntil = now.AddMinutes(holdMinutes);
        booking.AmountDueNow = booking.TotalPrice;
        if (paymentType == PaymentTypes.OnlineDeposit)
        {
            booking.AmountDueNow = BookingCalculator.GetDeposit(booking.TotalPrice, booking.DepositPercent);
        }
    }

    private static void SetWalkIn(Booking booking, Payment payment)
    {
        CancellationFee fee = new CancellationFee();
        fee.MinHours = 0;
        fee.Percent = WalkInCancellationPercent;

        booking.CancellationRules = JsonSerializer.Serialize(new List<CancellationFee> { fee });
        booking.DepositPercent = 0;
        booking.HoldUntil = BookingCalculator.GetPaidCheckInDeadline(booking.StartDate);
        booking.Payments.Add(payment);
    }

    private async Task LogAsync(string action, Booking booking)
    {
        AuditLog log = new AuditLog();
        log.Category = "Booking";
        log.Action = action;
        log.EntityName = "Booking";
        log.EntityId = booking.Id.ToString();
        log.NewValues = JsonSerializer.Serialize(new
        {
            booking.Code,
            booking.StartDate,
            booking.EndDate,
            booking.Status,
            booking.PaymentType,
            booking.Source,
            booking.TotalPrice
        });
        await auditService.LogAsync(log);
    }
}
