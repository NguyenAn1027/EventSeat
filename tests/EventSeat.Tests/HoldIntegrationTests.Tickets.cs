using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Net.Codecrete.QrCodeGenerator;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests
{
    [Fact]
    public async Task TicketHistoryAndDetailsEnforceOwnershipAndSurviveArchive()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var other = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var guest = NewClient();

        Assert.Contains("Bạn chưa có vé nào.", await owner.Client.GetStringAsync("/my-tickets"));
        var (order, hold) = await BuyTickets(owner, show, show.Seats[0], show.Seats[1]);
        var (otherOrder, _) = await BuyTickets(other, show, show.Seats[2]);
        var orderPath = $"/orders/{order.OrderId:D}";
        var otherOrderPath = $"/orders/{otherOrder.OrderId:D}";
        var tickets = TicketLinks(await owner.Client.GetStringAsync(orderPath));
        var otherTicket = Assert.Single(TicketLinks(await other.Client.GetStringAsync(otherOrderPath)));
        Assert.Equal(2, tickets.Length);
        Assert.Equal(2, tickets.Distinct().Count());

        using var ownerHistory = await owner.Client.GetAsync("/my-tickets");
        Assert.Equal(HttpStatusCode.OK, ownerHistory.StatusCode);
        Assert.True(ownerHistory.Headers.CacheControl?.NoStore);
        var history = await ownerHistory.Content.ReadAsStringAsync();
        Assert.Equal(tickets, TicketLinks(history));
        Assert.Contains(orderPath, history);
        Assert.DoesNotContain(otherOrderPath, history);
        Assert.Equal(otherTicket, Assert.Single(TicketLinks(await other.Client.GetStringAsync("/my-tickets"))));

        using var deniedAdminHistory = await admin.Client.GetAsync("/my-tickets");
        using var guestHistory = await guest.GetAsync("/my-tickets");
        using var invalidPage = await owner.Client.GetAsync("/my-tickets?page=0");
        using var emptyPage = await owner.Client.GetAsync("/my-tickets?page=2");
        Assert.Equal(HttpStatusCode.Forbidden, deniedAdminHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, guestHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.OK, emptyPage.StatusCode);
        Assert.Contains("/my-tickets?page=1", await emptyPage.Content.ReadAsStringAsync());

        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ShowtimeSeats" SET "Price" = "Price" + 1000000 WHERE "Id" = {show.Seats[0]}
            """);
        using var ownDetail = await owner.Client.GetAsync(tickets[0]);
        using var deniedDetail = await other.Client.GetAsync(tickets[0]);
        using var adminDetail = await admin.Client.GetAsync(tickets[0]);
        using var guestDetail = await guest.GetAsync(tickets[0]);
        using var missingDetail = await owner.Client.GetAsync($"/tickets/{Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.OK, ownDetail.StatusCode);
        Assert.True(ownDetail.Headers.CacheControl?.NoStore);
        var details = await ownDetail.Content.ReadAsStringAsync();
        Assert.Contains("Đã phát hành", details);
        Assert.Contains("(UTC+7)", details);
        Assert.Contains(hold.Items[0].Price.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")), details);
        Assert.Equal(HttpStatusCode.NotFound, deniedDetail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, adminDetail.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, guestDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDetail.StatusCode);

        await CloseGates(show);
        using var archived = await Archive(admin, show);
        Assert.Equal(HttpStatusCode.Redirect, archived.StatusCode);
        Assert.Equal(tickets, TicketLinks(await owner.Client.GetStringAsync("/my-tickets")));
        Assert.Contains("Đã phát hành", await owner.Client.GetStringAsync(tickets[0]));
    }

    [Fact]
    public async Task TicketQrRecoversFromInvalidConfigurationAndRendersTheSamePayloadAfterRestart()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        var (order, _) = await BuyTickets(owner, show, show.Seats[0]);
        var path = Assert.Single(TicketLinks(await owner.Client.GetStringAsync($"/orders/{order.OrderId:D}")));
        var ticketId = Guid.Parse(path["/tickets/".Length..]);
        await using var db = fixture.CreateContext();
        var email = await db.Users.Where(u => u.Id == owner.UserId).Select(u => u.Email).SingleAsync();
        var key = RandomNumberGenerator.GetBytes(32);
        var encodedKey = Convert.ToBase64String(key);
        string png;

        await using (var app = TicketApp("not-a-base64-key"))
        {
            using var user = await SignIn(show, existingEmail: email, app: app);
            var withoutQr = await user.Client.GetStringAsync(path);
            Assert.Contains("id=\"ticket-qr-error\"", withoutQr);
            Assert.Contains("Tải lại mã QR", withoutQr);
            Assert.DoesNotContain("data:image/png", withoutQr);
            Assert.Contains("Đã phát hành", withoutQr);

            app.Services.GetRequiredService<IConfiguration>()["TicketQr:SigningKey"] = encodedKey;
            var withQr = await user.Client.GetStringAsync(path);
            png = ReadTicketQr(withQr);
            Assert.DoesNotContain("id=\"ticket-qr-error\"", withQr);
            Assert.False(withQr.Contains("eventseat:ticket:v1:", StringComparison.Ordinal), "Raw QR payload leaked into ticket HTML.");
            Assert.False(withQr.Contains(encodedKey, StringComparison.Ordinal), "QR signing key leaked into ticket HTML.");
            Assert.True(png == ReadTicketQr(await user.Client.GetStringAsync(path)), "Ticket QR changed on refresh.");
        }

        var body = $"eventseat:ticket:v1:qa-v1:{ticketId:D}";
        var signature = WebEncoders.Base64UrlEncode(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(body)));
        var expectedQr = QrCode.EncodeText($"{body}:{signature}", QrCode.Ecc.Medium);
        Assert.True(Convert.ToBase64String(expectedQr.ToPngBitmap(4, 5)) == png, "Ticket QR did not match the expected signature.");

        await using var restarted = TicketApp(encodedKey);
        using var afterRestart = await SignIn(show, existingEmail: email, app: restarted);
        Assert.True(png == ReadTicketQr(await afterRestart.Client.GetStringAsync(path)), "Ticket QR changed after restart.");
        Assert.Equal(1, await db.Tickets.CountAsync(t => t.OrderId == order.OrderId));
        Assert.Equal(OrderStatus.Confirmed, (await db.Orders.FindAsync(order.OrderId))!.Status);
    }

    [Fact]
    public async Task CheckInRequiresCorrectShowAndTimeAndAdmitsOnceAcrossGates()
    {
        var show = await CreateShowtime();
        var other = await CreateShowtime();
        await using var app = TicketApp(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        using var owner = await SignIn(show, app: app);
        using var admin = await SignIn(show, AccountRoles.Admin, app: app);
        var (order, _) = await BuyTickets(owner, show, show.Seats[0]);
        var path = Assert.Single(TicketLinks(await owner.Client.GetStringAsync($"/orders/{order.OrderId:D}")));
        var code = await owner.Client.GetStringAsync(path + "/qr-payload");
        await using var db = fixture.CreateContext();
        var sameEvent = Guid.NewGuid();
        var now = DateTime.UtcNow;
        db.Showtimes.Add(new EventSeat.Web.Modules.Catalog.Showtime
        {
            Id = sameEvent, EventId = show.EventId, VenueId = EventSeat.Web.Data.DemoSeeder.VenueId,
            StartsAt = now.AddDays(2), SalesCloseAt = now.AddDays(1)
        });
        await db.SaveChangesAsync();
        async Task<string> Scan(Guid id, bool demo = false)
        {
            using var response = await admin.Client.PostAsync("/admin/checkin", new FormUrlEncodedContent(
                new Dictionary<string, string> { ["showtimeId"] = id.ToString(), ["code"] = code,
                    ["demo"] = demo.ToString(), ["__RequestVerificationToken"] = admin.Token }));
            if (demo) { Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); return ""; }
            response.EnsureSuccessStatusCode();
            return Regex.Match(await response.Content.ReadAsStringAsync(), "data-status=\\\"([a-z_]+)\\\"").Groups[1].Value;
        }
        await Scan(show.Id, true);
        Assert.Equal("wrong_event", await Scan(other.Id));
        Assert.Equal("wrong_showtime", await Scan(sameEvent));
        Assert.Equal("too_early", await Scan(show.Id));
        var target = db.Showtimes.Where(s => s.Id == show.Id);
        await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.SalesCloseAt, now.AddHours(-6))
            .SetProperty(x => x.StartsAt, now.AddHours(-5)));
        Assert.Equal("closed", await Scan(show.Id));
        Assert.Null((await db.Tickets.AsNoTracking().SingleAsync(t => t.OrderId == order.OrderId)).CheckedInAt);
        await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.StartsAt, now));
        using var pause = await Sales(admin, show, "pause");
        Assert.Equal(HttpStatusCode.Redirect, pause.StatusCode);
        var results = await Task.WhenAll(Scan(show.Id), Scan(show.Id));
        Assert.Equal(new[] { "already_used", "ok" }, results.Order());
        using var blocked = await Archive(admin, show);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var otherPage = await admin.Client.GetStringAsync($"/admin/checkin?showtimeId={sameEvent}");
        Assert.DoesNotContain("class=\\\"gate-entry\\\"", otherPage);
    }

    private WebApplicationFactory<Program> TicketApp(string key) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TicketQr:KeyId"] = "qa-v1",
                ["TicketQr:SigningKey"] = key
            })));

    private static async Task<(OrderReceipt Order, HoldView Hold)> BuyTickets(Session user, Sample show, params Guid[] seats)
    {
        var hold = await Reserve(user, show, seats);
        using var confirm = await Confirm(user, hold.HoldId, Guid.NewGuid());
        return (await ReadReceipt(confirm, HttpStatusCode.Created), hold);
    }

    private static string[] TicketLinks(string html) => Regex.Matches(html, "href=\"(/tickets/[0-9a-f-]{36})\"")
        .Select(match => match.Groups[1].Value).ToArray();

    private static string ReadTicketQr(string html)
    {
        var match = Regex.Match(WebUtility.HtmlDecode(html), "src=\"data:image/png;base64,([A-Za-z0-9+/=]+)\"");
        Assert.True(match.Success, "Expected a rendered PNG QR.");
        var png = match.Groups[1].Value;
        Assert.True(Convert.FromBase64String(png).AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        return png;
    }
}
