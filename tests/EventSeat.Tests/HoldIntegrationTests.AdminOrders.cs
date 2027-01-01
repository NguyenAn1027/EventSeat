using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests
{
    [Fact]
    public async Task AdminReportsMatchPostgreSqlAtVietnamDateBoundariesAndAfterArchive()
    {
        var show = await CreateShowtime();
        var nextShow = await CreateShowtime(2);
        var otherEvent = await CreateShowtime(1);
        await using var db = fixture.CreateContext();
        await db.Showtimes.Where(s => s.Id == nextShow.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.EventId, show.EventId));
        await db.ShowtimeSeats.Where(s => s.ShowtimeId == show.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Price, s => s.Column < 3 ? 175000m : 250000m));

        using var buyer = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        var (pair, _) = await BuyTickets(buyer, show, show.Seats[0], show.Seats[1]);
        var (single, _) = await BuyTickets(buyer, show, show.Seats[2]);
        var (beforeDay, _) = await BuyTickets(buyer, nextShow, nextShow.Seats[0]);
        var (afterDay, _) = await BuyTickets(buyer, nextShow, nextShow.Seats[1]);
        var (outsideEvent, _) = await BuyTickets(buyer, otherEvent, otherEvent.Seats[0]);

        // Local midnight on November 14 and November 15, respectively.
        var start = new DateTime(2026, 11, 13, 17, 0, 0, DateTimeKind.Utc);
        var end = start.AddDays(1);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Orders" SET "ConfirmedAt" = CASE "Id"
                WHEN {pair.OrderId} THEN {start}
                WHEN {single.OrderId} THEN {end.AddSeconds(-1)}
                WHEN {beforeDay.OrderId} THEN {start.AddSeconds(-1)}
                WHEN {afterDay.OrderId} THEN {end}
                WHEN {outsideEvent.OrderId} THEN {start}
                END
            WHERE "Id" IN ({pair.OrderId}, {single.OrderId}, {beforeDay.OrderId}, {afterDay.OrderId}, {outsideEvent.OrderId})
            """);
        await CloseGates(show);
        using var archive = await Archive(admin, show);
        Assert.Equal(HttpStatusCode.Redirect, archive.StatusCode);

        await using var connection = await Connect();
        await using var sql = new NpgsqlCommand("""
            WITH selected_orders AS (
                SELECT o."Id", o."Total"
                FROM "Orders" o
                JOIN "SeatHolds" h ON h."Id" = o."HoldId"
                JOIN "Showtimes" s ON s."Id" = h."ShowtimeId"
                WHERE o."Status" = 'Confirmed' AND s."EventId" = @event
                  AND o."ConfirmedAt" >= @start AND o."ConfirmedAt" < @end
            )
            SELECT (SELECT count(*) FROM selected_orders),
                   (SELECT count(*) FROM "Tickets" t JOIN selected_orders o ON o."Id" = t."OrderId"),
                   (SELECT COALESCE(sum("Total"), 0) FROM selected_orders)
            """, connection);
        sql.Parameters.AddWithValue("event", show.EventId);
        sql.Parameters.AddWithValue("start", start);
        sql.Parameters.AddWithValue("end", end);
        await using var result = await sql.ExecuteReaderAsync();
        Assert.True(await result.ReadAsync());
        var expected = (Orders: result.GetInt64(0), Tickets: result.GetInt64(1), Revenue: result.GetDecimal(2));
        Assert.Equal((2L, 3L, 600000m), expected);

        var filter = $"eventId={show.EventId:D}&from=2026-11-14&to=2026-11-14";
        var list = await admin.Client.GetStringAsync($"/admin/orders?{filter}");
        Assert.Equal([single.OrderId, pair.OrderId], AdminOrderLinks(list));
        Assert.Contains("14/11/2026", list);
        Assert.Contains("350.000", list);
        var dashboard = await admin.Client.GetStringAsync($"/admin/dashboard?{filter}");
        AssertReportTotals(dashboard, expected.Orders, expected.Tickets, expected.Revenue);
        Assert.Contains("14/11/26", dashboard);
        Assert.Contains("5 chưa quét", dashboard);
        AssertReportLink(dashboard, "/admin/orders", "Xem đơn hàng", filter);
        Assert.Contains("Đơn đã xác nhận", await admin.Client.GetStringAsync($"/orders/{pair.OrderId:D}"));

        var eventOrders = await admin.Client.GetStringAsync($"/admin/orders?eventId={show.EventId:D}");
        Assert.Equal([afterDay.OrderId, single.OrderId, pair.OrderId, beforeDay.OrderId], AdminOrderLinks(eventOrders));
        var showtimeOrders = await admin.Client.GetStringAsync($"/admin/orders?showtimeId={nextShow.Id:D}");
        Assert.Equal([afterDay.OrderId, beforeDay.OrderId], AdminOrderLinks(showtimeOrders));
        AssertReportTotals(await admin.Client.GetStringAsync($"/admin/dashboard?showtimeId={nextShow.Id:D}"),
            2, 2, beforeDay.Total + afterDay.Total);

        var emptyFilter = $"eventId={otherEvent.EventId:D}&showtimeId={show.Id:D}";
        var emptyList = await admin.Client.GetStringAsync($"/admin/orders?{emptyFilter}");
        Assert.Empty(AdminOrderLinks(emptyList));
        Assert.Contains("Không có đơn đã xác nhận", emptyList);
        AssertReportTotals(await admin.Client.GetStringAsync($"/admin/dashboard?{emptyFilter}"), 0, 0, 0);
    }

    [Theory]
    [InlineData("/admin/orders")]
    [InlineData("/admin/dashboard")]
    public async Task AdminReportsRequireAdminAndRejectInvalidFilters(string path)
    {
        var show = await CreateShowtime();
        using var guest = NewClient();
        using var buyer = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var redirect = await guest.GetAsync($"{path}?eventId={show.EventId:D}");
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Contains("/Identity/Account/Login?ReturnUrl=", redirect.Headers.Location!.OriginalString);
        using var denied = await buyer.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var allowed = await admin.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.True(allowed.Headers.CacheControl?.NoStore);

        using var invalidId = await admin.Client.GetAsync($"{path}?showtimeId=invalid");
        using var invalidDate = await admin.Client.GetAsync($"{path}?from=2026-02-30");
        using var reversedDates = await admin.Client.GetAsync($"{path}?from=2026-11-15&to=2026-11-14");
        using var lastDate = await admin.Client.GetAsync($"{path}?from=9999-12-31&to=9999-12-31");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reversedDates.StatusCode);
        Assert.Contains("Từ ngày phải trước hoặc bằng đến ngày.", WebUtility.HtmlDecode(await reversedDates.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.OK, lastDate.StatusCode);
    }

    [Fact]
    public async Task AdminOrderPaginationUsesStableOrderingAndKeepsFilters()
    {
        var show = await CreateShowtime(21);
        using var admin = await SignIn(show, AccountRoles.Admin);
        var orders = new List<OrderReceipt>();
        foreach (var group in show.Seats.Chunk(Event.DefaultSeatLimit))
        {
            using var buyer = await SignIn(show);
            foreach (var seat in group)
            {
                var (order, _) = await BuyTickets(buyer, show, seat);
                orders.Add(order);
            }
        }

        await using var db = fixture.CreateContext();
        var tiedTime = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc);
        await db.Orders.Where(o => o.Hold.ShowtimeId == show.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.ConfirmedAt, tiedTime));
        var latest = orders.OrderBy(o => o.OrderId.ToString("D"), StringComparer.Ordinal).First().OrderId;
        await db.Orders.Where(o => o.Id == latest)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.ConfirmedAt, tiedTime.AddMinutes(1)));
        var expected = new[] { latest }.Concat(orders.Where(o => o.OrderId != latest)
            .OrderByDescending(o => o.OrderId.ToString("D"), StringComparer.Ordinal)
            .Select(o => o.OrderId)).ToArray();
        var filters = $"eventId={show.EventId:D}&showtimeId={show.Id:D}&from=2026-11-14&to=2026-11-14";
        var firstPage = await admin.Client.GetStringAsync($"/admin/orders?{filters}");
        var nextLink = AssertReportLink(firstPage, "/admin/orders", "Trang tiếp", $"{filters}&page=2");
        Assert.Equal(expected[..20], AdminOrderLinks(firstPage));
        var secondPage = await admin.Client.GetStringAsync(nextLink);
        Assert.Equal(expected[20..], AdminOrderLinks(secondPage));
        AssertReportLink(secondPage, "/admin/orders", "Trang trước", $"{filters}&page=1");
        Assert.DoesNotContain("Trang tiếp", secondPage);
        AssertReportTotals(await admin.Client.GetStringAsync($"/admin/dashboard?{filters}"), 21, 21, orders.Sum(o => o.Total));
        using var invalidPage = await admin.Client.GetAsync("/admin/orders?page=10001");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
    }

    private static Guid[] AdminOrderLinks(string html) => Regex.Matches(html, "href=\"/orders/([0-9a-f-]{36})\"")
        .Select(match => Guid.Parse(match.Groups[1].Value)).ToArray();

    private static string AssertReportLink(string html, string path, string label, string query)
    {
        var pattern = $"""href="({Regex.Escape(path)}\?[^"]+)"[^>]*>{Regex.Escape(label)}</a>""";
        var link = Assert.Single(Regex.Matches(WebUtility.HtmlDecode(html), pattern)).Groups[1].Value;
        Assert.Equal(query.Split('&').Order(StringComparer.Ordinal),
            link[(path.Length + 1)..].Split('&').Order(StringComparer.Ordinal));
        return link;
    }

    private static void AssertReportTotals(string html, long orders, long tickets, decimal revenue)
    {
        var decoded = WebUtility.HtmlDecode(html);
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        AssertMetric("report-order-count", orders.ToString("N0", culture));
        AssertMetric("report-ticket-count", tickets.ToString("N0", culture));
        AssertMetric("report-revenue", $"{revenue.ToString("N0", culture)} ₫");

        void AssertMetric(string id, string value) =>
            Assert.Matches($"""id="{id}"[^>]*>{Regex.Escape(value)}</dd>""", decoded);
    }
}
