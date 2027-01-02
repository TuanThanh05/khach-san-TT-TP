using System.Xml;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Data;

public class HotelDbContext(DbContextOptions<HotelDbContext> options) : IdentityDbContext<AppUser, IdentityRole<long>, long>(options)
{
    public DbSet<RoomTier> RoomTier => Set<RoomTier>();
    public DbSet<RefreshToken> RefreshToken => Set<RefreshToken>();
    public DbSet<Setting> Setting => Set<Setting>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();
    public DbSet<RoomTierImage> RoomTierImage => Set<RoomTierImage>();
    public DbSet<Room> Room => Set<Room>();
    public DbSet<ManagerSetting> ManagerSetting => Set<ManagerSetting>();
    public DbSet<LateCheckoutFee> LateCheckoutFee => Set<LateCheckoutFee>();
    public DbSet<PriceSeason> PriceSeason => Set<PriceSeason>();
    public DbSet<CancellationFee> CancellationFee => Set<CancellationFee>();
    public DbSet<Tax> Tax => Set<Tax>();
    public DbSet<RoomConditionLog> RoomConditionLog => Set<RoomConditionLog>();
    public DbSet<Booking> Booking => Set<Booking>();
    public DbSet<BookingItem> BookingItem => Set<BookingItem>();
    public DbSet<BookingNight> BookingNight => Set<BookingNight>();
    public DbSet<BookingGuest> BookingGuest => Set<BookingGuest>();
    public DbSet<Payment> Payment => Set<Payment>();
    public DbSet<RefundRequest> RefundRequest => Set<RefundRequest>();
    public DbSet<RefundFile> RefundFile => Set<RefundFile>();
    public DbSet<RoomStay> RoomStay => Set<RoomStay>();
    public DbSet<StayGuest> StayGuest => Set<StayGuest>();
    public DbSet<StayCharge> StayCharge => Set<StayCharge>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(b => 
        {
            b.Property(x => x.FullName).HasMaxLength(150);
            b.Property(x => x.LockReason).HasMaxLength(500);
            b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
            b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP(6)");
        }
        );
        string[] roles = ["Customer", "Receptionist", "Housekeeper", "Manager", "Admin"];
        modelBuilder.Entity<IdentityRole<long>>().HasData(roles.Select((name, i) => new IdentityRole<long>
        {
            Id = i + 1, 
            Name = name, 
            NormalizedName = name.ToUpperInvariant(), 
            ConcurrencyStamp = name,
            
        }));

        modelBuilder.Entity<RoomTier>(b => 
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.HasIndex(x => x.Name).IsUnique();
            b.Property(x => x.BedType).HasMaxLength(100);
            b.Property(x => x.Area).HasPrecision(6, 1);
            b.Property(x => x.BasePrice).HasPrecision(18, 0);
            b.Property(x => x.WeekendPrice).HasPrecision(18, 0);
        }
        );

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.Property(x => x.SessionId).HasMaxLength(36);
            b.Property(x => x.TokenHash).HasMaxLength(64);
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        }
        );

        modelBuilder.Entity<Setting>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.HotelName).HasMaxLength(150);
            b.Property(x => x.Address).HasMaxLength(300);
            b.Property(x => x.Phone).HasMaxLength(20);
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.LogoUrl).HasMaxLength(500);
            b.Property(x => x.TaxCode).HasMaxLength(20);
            b.Property(x => x.EmailSenderName).HasMaxLength(100);
            b.HasData(new Setting
            {
                Id = 1,
                HotelName = "Khách sạn TT TP",
                IsBookingOpen = true,
                HoldMinutes = 15,
                MaxNights = 30,
                MaxRooms = 5,
                IsVnpayEnabled = true,
                EmailSenderName = "Khách sạn TT TP",
                CheckoutReminderHours = 2
            });
        });
        modelBuilder.Entity<AuditLog>(b =>
        {
            b.Property(x => x.UserName).HasMaxLength(256);
            b.Property(x => x.UserEmail).HasMaxLength(256);
            b.Property(x => x.Role).HasMaxLength(50);
            b.Property(x => x.Category).HasMaxLength(20);
            b.Property(x => x.Action).HasMaxLength(100);
            b.Property(x => x.Result).HasMaxLength(20);
            b.Property(x => x.EntityName).HasMaxLength(50);
            b.Property(x => x.EntityId).HasMaxLength(50);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.IpAddress).HasMaxLength(45);
            b.Property(x => x.UserAgent).HasMaxLength(300);
            b.Property(x => x.RequestId).HasMaxLength(64);
            b.HasIndex(x => new { x.IsBusiness, x.CreatedAt });
            b.HasIndex(x => x.UserId);
        });
        modelBuilder.Entity<RoomTierImage>(b =>
        {
            b.Property(x => x.Url).HasMaxLength(500);
            b.Property(x => x.PublicId).HasMaxLength(200);
            b.HasOne<RoomTier>().WithMany(x => x.Images).HasForeignKey(x => x.RoomTierId);
        });

        modelBuilder.Entity<Room>(b =>
        {
            b.Property(x => x.RoomNumber).HasMaxLength(10);
            b.Property(x => x.CleaningStatus).HasMaxLength(20);
            b.HasIndex(x => x.RoomNumber).IsUnique();
            b.HasOne(x => x.RoomTier).WithMany().HasForeignKey(x => x.RoomTierId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.Condition).HasMaxLength(20).HasDefaultValue("Normal");
            b.Property(x => x.CleaningByName).HasMaxLength(256);
        });
        modelBuilder.Entity<ManagerSetting>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasData(new ManagerSetting
            {
                Id = 1,
                TotalRooms = 250,
                AutoStartMaintenance = true,
                AutoEndMaintenance = false,
                DepositPercent = 30,
                CheckInHour = 14,
                CheckOutHour = 12,
                MaxAdvanceDays = 90
            });
        });

        modelBuilder.Entity<PriceSeason>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.HasIndex(x => x.Name).IsUnique();
            b.Property(x => x.Unit).HasMaxLength(10);
            b.Property(x => x.Value).HasPrecision(18, 0);
            b.Property(x => x.StartDate).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.Property(x => x.EndDate).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.HasMany(x => x.Tiers).WithOne().HasForeignKey(x => x.PriceSeasonId);
        });
        modelBuilder.Entity<PriceSeasonTier>(b =>
        {
            b.HasKey(x => new { x.PriceSeasonId, x.RoomTierId });
            b.HasOne<RoomTier>().WithMany().HasForeignKey(x => x.RoomTierId);
        });

        modelBuilder.Entity<LateCheckoutFee>().HasData(
            new LateCheckoutFee { Id = 1, FromHour = 12, ToHour = 15, Percent = 30 },
            new LateCheckoutFee { Id = 2, FromHour = 15, ToHour = 18, Percent = 50 },
            new LateCheckoutFee { Id = 3, FromHour = 18, ToHour = 24, Percent = 100 }
        );

        modelBuilder.Entity<CancellationFee>().HasData(
            new CancellationFee { Id = 1, MinHours = 48, Percent = 0 },
            new CancellationFee { Id = 2, MinHours = 24, Percent = 50 },
            new CancellationFee { Id = 3, MinHours = 0, Percent = 100 });

        modelBuilder.Entity<Tax>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.HasIndex(x => x.Name).IsUnique();
            b.HasData(new Tax { Id = 1, Name = "VAT", Percent = 10, IsActive = true });
        });
        modelBuilder.Entity<RoomConditionLog>(b =>
        {
            b.Property(x => x.Action).HasMaxLength(30);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.OldCondition).HasMaxLength(20);
            b.Property(x => x.NewCondition).HasMaxLength(20);
            b.Property(x => x.UserName).HasMaxLength(256);
            b.HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId);
        });

        modelBuilder.Entity<Booking>(b =>
        {
            b.Property(x => x.Status).HasMaxLength(30);
            b.Property(x => x.StartDate).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.Property(x => x.EndDate).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Items).WithOne(x => x.Booking).HasForeignKey(x => x.BookingId);
            b.Property(x => x.Code).HasMaxLength(20);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.ContactName).HasMaxLength(150);
            b.Property(x => x.ContactPhone).HasMaxLength(20);
            b.Property(x => x.ContactEmail).HasMaxLength(256);
            b.Property(x => x.PaymentType).HasMaxLength(20);
            b.Property(x => x.TaxName).HasMaxLength(100);
            b.Property(x => x.TotalPrice).HasPrecision(18, 0);
            b.Property(x => x.TaxAmount).HasPrecision(18, 0);
            b.Property(x => x.AmountDueNow).HasPrecision(18, 0);
            b.Property(x => x.CancellationRules).HasMaxLength(2000);
            b.Property(x => x.LateCheckoutRules).HasMaxLength(2000);
            b.HasMany(x => x.Nights).WithOne().HasForeignKey(x => x.BookingId);
            b.HasMany(x => x.Guests).WithOne().HasForeignKey(x => x.BookingId);
            b.Property(x => x.CheckInCode).HasMaxLength(20);
            b.HasMany(x => x.Payments).WithOne(x => x.Booking).HasForeignKey(x => x.BookingId);
            b.Property(x => x.CancellationFee).HasPrecision(18, 0);
            b.Property(x => x.RefundAmount).HasPrecision(18, 0);
            b.Property(x => x.StayReason).HasMaxLength(200);
            b.Property(x => x.ChargeAmount).HasPrecision(18, 0);
            b.Property(x => x.Source).HasMaxLength(20).HasDefaultValue("Web");
            b.Property(x => x.CreatedByName).HasMaxLength(256);
        });

        modelBuilder.Entity<BookingItem>(b =>
        {
            b.HasOne<RoomTier>().WithMany().HasForeignKey(x => x.RoomTierId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.RoomTierName).HasMaxLength(100);
        });
        modelBuilder.Entity<BookingNight>(b =>
        {
            b.Property(x => x.Date).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.Property(x => x.Price).HasPrecision(18, 0);
            b.Property(x => x.SeasonName).HasMaxLength(100);
        });

        modelBuilder.Entity<BookingGuest>(b =>
        {
            b.Property(x => x.FullName).HasMaxLength(150);
            b.Property(x => x.Phone).HasMaxLength(20);
        });

        modelBuilder.Entity<Payment>(b =>
        {
            b.Property(x => x.Code).HasMaxLength(20);
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Method).HasMaxLength(20);
            b.Property(x => x.Status).HasMaxLength(20);
            b.Property(x => x.Amount).HasPrecision(18, 0);
            b.Property(x => x.TransactionNo).HasMaxLength(50);
            b.Property(x => x.BankCode).HasMaxLength(20);
            b.Property(x => x.ResponseCode).HasMaxLength(10);
            b.Property(x => x.Purpose).HasMaxLength(20).HasDefaultValue("Booking");
            b.Property(x => x.ReceivedAmount).HasPrecision(18, 0);
            b.Property(x => x.CollectedByName).HasMaxLength(256);
        });

        modelBuilder.Entity<RefundRequest>(b =>
        {
            b.Property(x => x.Source).HasMaxLength(20);
            b.Property(x => x.Status).HasMaxLength(20);
            b.Property(x => x.Amount).HasPrecision(18, 0);
            b.Property(x => x.Nights).HasMaxLength(1000);
            b.Property(x => x.Reason).HasMaxLength(1000);
            b.Property(x => x.CreatedByName).HasMaxLength(256);
            b.Property(x => x.CreatedByRole).HasMaxLength(20);
            b.Property(x => x.AcceptedByName).HasMaxLength(256);
            b.Property(x => x.SubmittedByName).HasMaxLength(256);
            b.Property(x => x.SubmittedByRole).HasMaxLength(20);
            b.Property(x => x.StaffNote).HasMaxLength(1000);
            b.Property(x => x.DecidedByName).HasMaxLength(256);
            b.Property(x => x.DecidedByRole).HasMaxLength(20);
            b.Property(x => x.RejectReason).HasMaxLength(500);
            b.Property(x => x.RefundedByName).HasMaxLength(256);
            b.Property(x => x.RefundMethod).HasMaxLength(20);
            b.Property(x => x.TransactionNo).HasMaxLength(50);
            b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId);
            b.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefundFile>(b =>
        {
            b.Property(x => x.FileName).HasMaxLength(100);
            b.Property(x => x.ContentType).HasMaxLength(50);
            b.Property(x => x.Content).HasColumnType("mediumblob");
            b.HasOne(x => x.RefundRequest).WithMany().HasForeignKey(x => x.RefundRequestId);
        });
        modelBuilder.Entity<RoomStay>(b =>
        {
            b.Property(x => x.CheckedInByName).HasMaxLength(256);
            b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId);
            b.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.LeaveReason).HasMaxLength(500);
        });

        modelBuilder.Entity<StayGuest>(b =>
        {
            b.Property(x => x.FullName).HasMaxLength(150);
            b.Property(x => x.BirthDate).HasColumnType("date")
                .HasConversion(v => v.ToDateTime(TimeOnly.MinValue), v => DateOnly.FromDateTime(v));
            b.Property(x => x.DocumentType).HasMaxLength(20);
            b.Property(x => x.DocumentEncrypted).HasMaxLength(200);
            b.Property(x => x.DocumentLastDigits).HasMaxLength(4);
            b.Property(x => x.Address).HasMaxLength(300);
            b.Property(x => x.Phone).HasMaxLength(20);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        });

        modelBuilder.Entity<StayCharge>(b =>
        {
            b.Property(x => x.RoomNumber).HasMaxLength(10);
            b.Property(x => x.Type).HasMaxLength(20);
            b.Property(x => x.Name).HasMaxLength(200);
            b.Property(x => x.UnitPrice).HasPrecision(18, 0);
            b.Property(x => x.Amount).HasPrecision(18, 0);
            b.Property(x => x.CreatedByName).HasMaxLength(256);
            b.Property(x => x.VoidedByName).HasMaxLength(256);
            b.Property(x => x.VoidReason).HasMaxLength(500);
            b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        });
    }

}