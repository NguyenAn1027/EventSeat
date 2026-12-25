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

    public async Task<AdminOrderTotals> TotalsAsync(AdminOrderFilter filter, AdminOrderDateRange dates, CancellationToken ct)
    {
        // One statement reads orders and their ticket counts from the same PostgreSQL snapshot.
        // The aggregate receives one row per order, so each total contributes once.
        return await FilteredOrders(filter, dates).GroupBy(_ => 1)
            .Select(g => new AdminOrderTotals(g.LongCount(), g.Sum(o => o.Tickets.LongCount()), g.Sum(o => o.Total)))
            .SingleOrDefaultAsync(ct) ?? new(0, 0, 0);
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
