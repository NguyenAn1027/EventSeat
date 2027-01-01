using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext(options)
{
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Showtime> Showtimes => Set<Showtime>();
    public DbSet<ShowtimeSeat> ShowtimeSeats => Set<ShowtimeSeat>();
    public DbSet<SeatHold> SeatHolds => Set<SeatHold>();
    public DbSet<HoldItem> HoldItems => Set<HoldItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    public static string NormalizeUnicode(string value) => throw new NotSupportedException();
    public static DateTime StatementTimestamp() => throw new NotSupportedException();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDbFunction(() => NormalizeUnicode(default!)).HasName("normalize").IsBuiltIn();
        b.HasDbFunction(() => StatementTimestamp()).HasName("statement_timestamp").IsBuiltIn();
        b.Entity<Event>(e =>
        {
            e.Property(x => x.SeatLimit).HasDefaultValue(Event.DefaultSeatLimit);
            e.ToTable("Events", t => t.HasCheckConstraint("CK_Events_SeatLimit", "\"SeatLimit\" IN (2, 4, 6, 8)"));
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.Status, x.Category });
        });
        b.Entity<Seat>(e =>
        {
            e.HasIndex(x => new { x.VenueId, x.Label }).IsUnique();
            e.HasIndex(x => new { x.VenueId, x.Row, x.Column }).IsUnique();
            e.HasOne(x => x.Venue).WithMany(x => x.Seats).HasForeignKey(x => x.VenueId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Seat_Position", "\"Row\" > 0 AND \"Column\" > 0"));
        });
        b.Entity<Showtime>(e =>
        {
            e.HasOne(x => x.Event).WithMany(x => x.Showtimes).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EventId, x.StartsAt });
            e.ToTable(t => t.HasCheckConstraint("CK_Showtime_Sales", "\"SalesCloseAt\" <= \"StartsAt\""));
        });
        b.Entity<ShowtimeSeat>(e =>
        {
            // The shared VenueId makes a seat from another venue impossible at DB level.
            e.HasOne(x => x.Showtime).WithMany(x => x.Seats)
                .HasForeignKey(x => new { x.ShowtimeId, x.VenueId })
                .HasPrincipalKey(x => new { x.Id, x.VenueId }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Seat).WithMany()
                .HasForeignKey(x => new { x.SeatId, x.VenueId })
                .HasPrincipalKey(x => new { x.Id, x.VenueId }).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShowtimeId, x.SeatId }).IsUnique();
            e.HasIndex(x => new { x.ShowtimeId, x.Label }).IsUnique();
            e.HasIndex(x => new { x.ShowtimeId, x.Row, x.Column }).IsUnique();
            e.HasOne(x => x.ActiveHold).WithMany()
                .HasForeignKey(x => new { x.ShowtimeId, x.ActiveHoldId })
                .HasPrincipalKey(x => new { x.ShowtimeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Price).HasPrecision(12, 0);
            e.ToTable(t => t.HasCheckConstraint("CK_Inventory_Values", "\"Price\" >= 0 AND \"Row\" > 0 AND \"Column\" > 0"));
        });
        b.Entity<SeatHold>(e =>
        {
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Showtime).WithMany().HasForeignKey(x => x.ShowtimeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.ShowtimeId, x.ExpiresAt });
            e.HasIndex(x => x.ExpiresAt);
            e.ToTable(t => t.HasCheckConstraint("CK_SeatHold_Expiry",
                "\"ExpiresAt\" > \"CreatedAt\" AND \"ExpiresAt\" <= \"CreatedAt\" + interval '10 minutes'"));
        });
        b.Entity<HoldItem>(e =>
        {
            e.HasKey(x => new { x.HoldId, x.ShowtimeSeatId });
            e.HasOne<SeatHold>().WithMany(x => x.Items)
                .HasForeignKey(x => new { x.ShowtimeId, x.HoldId })
                .HasPrincipalKey(x => new { x.ShowtimeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ShowtimeSeat).WithMany()
                .HasForeignKey(x => new { x.ShowtimeId, x.ShowtimeSeatId })
                .HasPrincipalKey(x => new { x.ShowtimeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PriceSnapshot).HasPrecision(12, 0);
            e.ToTable(t => t.HasCheckConstraint("CK_HoldItem_Price", "\"PriceSnapshot\" >= 0"));
        });
        b.Entity<Order>(e =>
        {
            e.HasOne(x => x.Hold).WithOne().HasForeignKey<Order>(x => x.HoldId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.ConfirmedAt });
            e.Property(x => x.Total).HasPrecision(13, 0);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Order_Total", "\"Total\" >= 0");
                t.HasCheckConstraint("CK_Order_Status", "\"Status\" = 'Confirmed'");
            });
        });
        b.Entity<Ticket>(e =>
        {
            e.HasOne(x => x.Order).WithMany(x => x.Tickets)
                .HasForeignKey(x => new { x.OrderId, x.HoldId })
                .HasPrincipalKey(x => new { x.Id, x.HoldId }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HoldItem).WithMany().HasForeignKey(x => new { x.HoldId, x.ShowtimeSeatId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ShowtimeSeat).WithOne().HasForeignKey<Ticket>(x => x.ShowtimeSeatId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<IdempotencyRecord>(e =>
        {
            e.HasKey(x => new { x.UserId, x.Operation, x.Key });
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Operation).HasMaxLength(32);
        });
    }
}
