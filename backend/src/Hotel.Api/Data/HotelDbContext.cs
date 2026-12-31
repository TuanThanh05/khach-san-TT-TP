using System.Xml;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Data;

public class HotelDbContext(DbContextOptions<HotelDbContext> options) : IdentityDbContext<AppUser, IdentityRole<long>, long>(options)
{
    public DbSet<RoomTier> RoomTier => Set<RoomTier>();
    public DbSet<RefreshToken> RefreshToken => Set<RefreshToken>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(b => 
        {
            b.Property(x => x.FullName).HasMaxLength(150);
            b.Property(x => x.LockReason).HasMaxLength(500);
            b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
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

    }

}