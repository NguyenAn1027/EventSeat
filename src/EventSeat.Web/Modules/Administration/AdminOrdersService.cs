using EventSeat.Web.Modules.Catalog;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Booking;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Administration;

public sealed class AdminOrdersService(ApplicationDbContext db)
{
    private const int PageSize = 20;
    public const int LastPage = 10000;

    public async Task<AdminOrderFilters> LoadFiltersAsync(AdminOrderFilter filter, string? error, CancellationToken ct)
    {
        var events = await db.Events.AsNoTracking()
            .OrderBy(e => e.Title).ThenBy(e => e.Id)
            .Select(e => new AdminOrderEventOption(e.Id, e.Title)).ToListAsync(ct);
        var showtimes = await db.Showtimes.AsNoTracking()
            .OrderBy(s => s.Event.Title).ThenBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => new AdminOrderShowtimeOption(s.Id, s.Event.Title, s.StartsAt, s.Venue.Name)).ToListAsync(ct);
        return new(filter, events, showtimes, error);
    }

    public async Task<AdminOrderListPage> ListAsync(AdminOrderFilters filters, AdminOrderDateRange dates,
        int page, CancellationToken ct)
    {
        var orders = await FilteredOrders(filters.Query, dates)
            .OrderByDescending(o => o.ConfirmedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(o => new AdminOrderRow(o.Id, o.Hold.Showtime.Event.Title, o.Hold.Showtime.StartsAt, o.ConfirmedAt,
                o.Tickets.Count, o.Total)).ToListAsync(ct);
        return new(filters, orders.Take(PageSize).ToList(), page, page < LastPage && orders.Count > PageSize);
    }

    public Task<List<AdminOrderRow>> ExportAsync(AdminOrderFilter filter, AdminOrderDateRange dates, CancellationToken ct) =>
        FilteredOrders(filter, dates)
            .OrderByDescending(o => o.ConfirmedAt).ThenByDescending(o => o.Id)
            .Take(5000)
            .Select(o => new AdminOrderRow(o.Id, o.Hold.Showtime.Event.Title, o.Hold.Showtime.StartsAt, o.ConfirmedAt,
                o.Tickets.Count, o.Total))
            .ToListAsync(ct);

    public async Task<AdminDashboardPage> DashboardAsync(AdminOrderFilters filters, AdminOrderDateRange dates, CancellationToken ct)
    {
        // Keep inventory and financial aggregates on the same snapshot during concurrent sales.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var filter = filters.Query;
        var sales = await FilteredOrders(filter, dates)
            .GroupBy(o => new { o.Hold.Showtime.EventId, Day = o.ConfirmedAt.AddHours(7).Date })
            .Select(g => new {
                g.Key.EventId, g.Key.Day, Orders = g.LongCount(), Revenue = g.Sum(o => o.Total),
                Sold = g.Sum(o => o.Tickets.LongCount()),
                Scanned = g.Sum(o => o.Tickets.LongCount(t => t.CheckedInAt != null))
            }).ToListAsync(ct);

        var shows = db.Showtimes.AsNoTracking().Where(s => s.Event.Status != PublicationStatus.Draft);
        if (filter.EventId is { } eventId) shows = shows.Where(s => s.EventId == eventId);
        if (filter.ShowtimeId is { } showId) shows = shows.Where(s => s.Id == showId);
        var inventory = await shows.Select(s => new {
            s.EventId, s.Event.Title, Capacity = s.Seats.Count,
            Held = s.Seats.Count(x => x.ActiveHold != null && x.ActiveHold.ExpiresAt > ApplicationDbContext.StatementTimestamp()),
            Sold = db.Tickets.Count(t => t.ShowtimeSeat.ShowtimeId == s.Id),
            Scanned = db.Tickets.Count(t => t.ShowtimeSeat.ShowtimeId == s.Id && t.CheckedInAt != null)
        }).ToListAsync(ct);
        await tx.CommitAsync(ct);

        var totals = new AdminOrderTotals(sales.Sum(x => x.Orders), sales.Sum(x => x.Sold), sales.Sum(x => x.Revenue));
        var revenue = sales.GroupBy(x => x.EventId).ToDictionary(g => g.Key, g => g.Sum(x => x.Revenue));
        var events = inventory.GroupBy(x => x.EventId).Select(g => new EventMetrics(g.First().Title,
            g.Sum(x => x.Capacity), g.Sum(x => x.Held), g.Sum(x => x.Sold), g.Sum(x => x.Scanned),
            revenue.GetValueOrDefault(g.Key))).OrderByDescending(x => x.Revenue).ThenBy(x => x.Title).ToList();
        var overall = new EventMetrics("Tổng", events.Sum(x => x.Capacity), events.Sum(x => x.Held),
            events.Sum(x => x.Sold), events.Sum(x => x.Scanned), totals.Revenue);
        var days = sales.GroupBy(x => x.Day).OrderBy(g => g.Key)
            .Select(g => new DailySales(DateOnly.FromDateTime(g.Key), g.Sum(x => x.Revenue))).ToList();
        return new(filters, totals, new(sales.Sum(x => x.Scanned), overall, events, days));
    }

    private IQueryable<Order> FilteredOrders(AdminOrderFilter filter, AdminOrderDateRange dates)
    {
        var orders = db.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.Confirmed);
        if (filter.EventId is { } eventId) orders = orders.Where(o => o.Hold.Showtime.EventId == eventId);
        if (filter.ShowtimeId is { } showtimeId) orders = orders.Where(o => o.Hold.ShowtimeId == showtimeId);
        if (dates.FromUtc is { } fromUtc) orders = orders.Where(o => o.ConfirmedAt >= fromUtc);
        if (dates.BeforeUtc is { } beforeUtc) orders = orders.Where(o => o.ConfirmedAt < beforeUtc);
        return orders;
    }
}
