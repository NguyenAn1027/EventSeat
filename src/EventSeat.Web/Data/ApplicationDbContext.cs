using EventSeat.Web.Modules.Catalog;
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

    public static string NormalizeUnicode(string value) => throw new NotSupportedException();
    public static DateTime StatementTimestamp() => throw new NotSupportedException();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDbFunction(() => NormalizeUnicode(default!)).HasName("normalize").IsBuiltIn();
        b.HasDbFunction(() => StatementTimestamp()).HasName("statement_timestamp").IsBuiltIn();
        b.Entity<Event>(e =>
        {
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
            e.Property(x => x.Price).HasPrecision(12, 0);
            e.ToTable(t => t.HasCheckConstraint("CK_Inventory_Values", "\"Price\" >= 0 AND \"Row\" > 0 AND \"Column\" > 0"));
        });
    }
}
