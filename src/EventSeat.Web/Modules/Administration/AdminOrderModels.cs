using System.Globalization;

namespace EventSeat.Web.Modules.Administration;

public sealed class AdminOrderFilter
{
    public Guid? EventId { get; set; }
    public Guid? ShowtimeId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    public Dictionary<string, string> RouteValues()
    {
        var values = new Dictionary<string, string>();
        if (EventId is { } eventId) values["eventId"] = eventId.ToString("D");
        if (ShowtimeId is { } showtimeId) values["showtimeId"] = showtimeId.ToString("D");
        if (From is { } from) values["from"] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (To is { } to) values["to"] = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return values;
    }
}

public readonly record struct AdminOrderDateRange(DateTime? FromUtc, DateTime? BeforeUtc);

public sealed record AdminOrderEventOption(Guid Id, string Title);
public sealed record AdminOrderShowtimeOption(Guid Id, string EventTitle, DateTime StartsAt, string VenueName);
public sealed record AdminOrderFilters(AdminOrderFilter Query, IReadOnlyList<AdminOrderEventOption> Events,
    IReadOnlyList<AdminOrderShowtimeOption> Showtimes, string? Error);

public sealed record AdminOrderRow(Guid Id, string EventTitle, DateTime StartsAt, DateTime ConfirmedAt,
    int TicketCount, decimal Total);
public sealed record AdminOrderListPage(AdminOrderFilters Filters, IReadOnlyList<AdminOrderRow> Orders,
    int Page, bool HasNext);

public sealed record AdminOrderTotals(long OrderCount, long TicketCount, decimal Revenue);
public sealed record AdminDashboardPage(AdminOrderFilters Filters, AdminOrderTotals? Totals,
    DashboardAnalytics? Analytics = null);
public sealed record DailySales(DateOnly Day, decimal Revenue);
public sealed record EventMetrics(string Title, int Capacity, int Held, int Sold, int Scanned, decimal Revenue)
{
    public int Available => Capacity - Held - Sold;
    public int Unscanned => Sold - Scanned;
    public decimal Occupancy => Percent(Sold, Capacity);
    public decimal Attendance => Percent(Scanned, Sold);
    private static decimal Percent(int value, int total) => total == 0 ? 0 : Math.Round(100m * value / total, 1);
}
public sealed record DashboardAnalytics(long Scanned, EventMetrics Overall, List<EventMetrics> Events, List<DailySales> Days);
