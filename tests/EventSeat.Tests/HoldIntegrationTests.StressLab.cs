using System.Net;
using System.Text.Json;
using EventSeat.Web.Modules.Accounts;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests
{
    [Fact]
    public async Task LiveMonitorOnlyAcceptsAdmins()
    {
        var show = await CreateShowtime();
        using var buyer = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        const string endpoint = "/live/monitor/negotiate?negotiateVersion=1";
        using var denied = await buyer.Client.PostAsync(endpoint, null);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var allowed = await admin.Client.PostAsync(endpoint, null);
        allowed.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task StressLabUsesAnAvailableSeatOnceAndPreservesOtherHolds()
    {
        var show = await CreateShowtime();
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var buyer = await SignIn(show);
        const string url = "/admin/stress-lab";
        var page = await admin.Client.GetStringAsync(url);
        Assert.Contains(show.Id.ToString(), page);
        var token = Phase1IntegrationTests.Token(page);
        Task<HttpResponseMessage> Run(Guid id, string count = "10") =>
            admin.Client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["runId"] = Guid.NewGuid().ToString(), ["seatId"] = id.ToString(), ["requestCount"] = count, ["__RequestVerificationToken"] = token
            }));
        using var forbidden = await buyer.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var invalid = await Run(show.Seats[0], "101");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var hold = await Post(buyer, show, Guid.NewGuid(), show.Seats[1]);
        var mine = await ReadHold(hold);
        using var blocked = await Run(show.Seats[1]);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        for (var i = 0; i < 2; i++)
        {
            using var response = await Run(show.Seats[0]);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var report = json.RootElement.GetProperty("report");
            Assert.True(report.GetProperty("passed").GetBoolean(), report.ToString());
            var attempts = report.GetProperty("attempts").EnumerateArray().ToList();
            Assert.Equal(Enumerable.Range(1, 10), attempts.Select(a => a.GetProperty("number").GetInt32()));
            Assert.Single(attempts, a => a.GetProperty("status").GetString() == "won");
            Assert.Equal(9, attempts.Count(a => a.GetProperty("status").GetString() == "conflict"));
            Assert.All(attempts, a => Assert.True(a.GetProperty("ms").GetDouble() >= 0));
            Assert.Equal(9, report.GetProperty("conflicts").GetInt32());
            Assert.True(report.GetProperty("cleaned").GetBoolean());
        }
        await using var db = fixture.CreateContext();
        Assert.Null((await db.ShowtimeSeats.SingleAsync(x => x.Id == show.Seats[0])).ActiveHoldId);
        Assert.Equal(mine.HoldId, (await db.ShowtimeSeats.SingleAsync(x => x.Id == show.Seats[1])).ActiveHoldId);
        Assert.Equal(mine.HoldId, (await db.SeatHolds.SingleAsync(x => x.ShowtimeId == show.Id)).Id);
    }
}
