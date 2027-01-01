using EventSeat.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Catalog;

public sealed record EventCard(Guid Id, string Title, string Category, DateTime? StartsAt, decimal? FromPrice, bool Paused);
public sealed record EventListPage(IReadOnlyList<EventCard> Items, string Query, string Category, int Page, bool HasNext);
public sealed record CatalogIndex(EventListPage Results, IReadOnlyList<string> Categories);
public sealed record SeatMapEntry(Guid Id, string Label, int Row, int Column, decimal Price, string Status);
public sealed record SeatMap(DateTime ServerNow, IReadOnlyList<SeatMapEntry> Seats, bool SalesPaused, int SeatLimit, int Purchased);

public sealed class CatalogService(ApplicationDbContext db)
{
    public const int PageSize = 12;
    public async Task<EventListPage> SearchAsync(string? q, string? category, int page, CancellationToken ct,
        decimal? minPrice = null, decimal? maxPrice = null, DateOnly? date = null, string? sort = null)
    {
        q = q?.Trim() ?? "";
        category = category?.Trim() ?? "";
        var now = DateTime.UtcNow;
        var query = db.Events.AsNoTracking().Where(e => (e.Status == PublicationStatus.Published || e.Status == PublicationStatus.SalesPaused));
        if (q.Length > 0)
        {
            // The database default can be the C locale, where lower() only handles ASCII.
            var keyword = q.Normalize().ToLowerInvariant();
            query = query.Where(e => EF.Functions.Collate(ApplicationDbContext.NormalizeUnicode(e.Title), "pg_c_utf8")
                .ToLower().Contains(keyword));
        }
        if (category.Length > 0) query = query.Where(e => e.Category == category);
        if (minPrice is { } min && min >= 0)
            query = query.Where(e => e.Showtimes.Any(s => s.SalesCloseAt > now && s.Seats.Any(seat => seat.Price >= min)));
        if (maxPrice is { } max && max >= 0)
            query = query.Where(e => e.Showtimes.Any(s => s.SalesCloseAt > now && s.Seats.Any(seat => seat.Price <= max)));
        if (date is { } d)
        {
            var fromUtc = VietnamTime.ToUtc(d.ToDateTime(TimeOnly.MinValue));
            var beforeUtc = VietnamTime.ToUtc(d.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(e => e.Showtimes.Any(s => s.SalesCloseAt > now && s.StartsAt >= fromUtc && s.StartsAt < beforeUtc));
        }

        var projected = query.Select(e => new
        {
            e.Id, e.Title, e.Category, Paused = e.Status == PublicationStatus.SalesPaused,
            StartsAt = e.Showtimes.Where(s => s.SalesCloseAt > now).Min(s => (DateTime?)s.StartsAt),
            FromPrice = e.Showtimes.Where(s => s.SalesCloseAt > now).SelectMany(s => s.Seats).Min(s => (decimal?)s.Price)
        });

        projected = sort switch
        {
            "soonest" => projected.OrderBy(e => e.StartsAt == null).ThenBy(e => e.StartsAt).ThenBy(e => e.Title),
            "price_asc" => projected.OrderBy(e => e.FromPrice == null).ThenBy(e => e.FromPrice).ThenBy(e => e.Title),
            "price_desc" => projected.OrderBy(e => e.FromPrice == null).ThenByDescending(e => e.FromPrice).ThenBy(e => e.Title),
            _ => projected.OrderBy(e => e.Title).ThenBy(e => e.Id)
        };

        var items = await projected
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(e => new EventCard(e.Id, e.Title, e.Category, e.StartsAt, e.FromPrice, e.Paused))
            .ToListAsync(ct);
        return new EventListPage(items.Take(PageSize).ToList(), q, category, page, page < 10000 && items.Count > PageSize);
    }

    public Task<List<string>> PublishedCategoriesAsync(CancellationToken ct) => db.Events.AsNoTracking()
        .Where(e => (e.Status == PublicationStatus.Published || e.Status == PublicationStatus.SalesPaused)).Select(e => e.Category).Distinct().OrderBy(c => c).ToListAsync(ct);

    public Task<Event?> DetailAsync(Guid id, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.Events.AsNoTracking()
            .Include(e => e.Showtimes.Where(s => s.SalesCloseAt > now)).ThenInclude(s => s.Venue)
            .Include(e => e.Showtimes.Where(s => s.SalesCloseAt > now)).ThenInclude(s => s.Seats)
            .SingleOrDefaultAsync(e => e.Id == id && (e.Status == PublicationStatus.Published || e.Status == PublicationStatus.SalesPaused), ct);
    }

    public Task<SeatMap?> ReadSeatMapAsync(Guid showtimeId, string? userId, CancellationToken ct) =>
        db.Showtimes.AsNoTracking()
            .Where(s => s.Id == showtimeId && (s.Event.Status == PublicationStatus.Published || s.Event.Status == PublicationStatus.SalesPaused)
                && s.SalesCloseAt > ApplicationDbContext.StatementTimestamp())
            .Select(s => new SeatMap(
                ApplicationDbContext.StatementTimestamp(),
                s.Seats.OrderBy(seat => seat.Row).ThenBy(seat => seat.Column)
                    .Select(seat => new SeatMapEntry(seat.Id, seat.Label, seat.Row, seat.Column, seat.Price,
                        db.Tickets.Any(ticket => ticket.ShowtimeSeatId == seat.Id) ? "Booked"
                        : seat.ActiveHold != null && seat.ActiveHold.ExpiresAt > ApplicationDbContext.StatementTimestamp()
                            ? "Held" : "Available"))
                    .ToList(), s.Event.Status == PublicationStatus.SalesPaused, s.Event.SeatLimit,
                userId == null ? 0 : db.Tickets.Count(t => t.ShowtimeSeat.ShowtimeId == s.Id && t.Order.UserId == userId)))
            .SingleOrDefaultAsync(ct);
}
