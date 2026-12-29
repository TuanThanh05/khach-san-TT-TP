using System.Dynamic;
using System.Security.Cryptography.X509Certificates;
using System.Xml;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Data;

public class HotelDbContext(DbContextOptions<HotelDbContext> options) : DbContext(options)
{
    public DbSet<RoomTier> RoomTier => Set<RoomTier>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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

    }

}