using System.Net;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests
{
    private static Task<HttpResponseMessage> Sales(Session admin, Sample show, string action) =>
        admin.Client.PostAsync($"/admin/events/{show.EventId}/{action}", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = admin.Token }));

    [Fact]
    public async Task PausePreservesHoldAndResumeRequiresAdmin()
    {
        var show = await CreateShowtime();
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var buyer = await SignIn(show);
        using var denied = await Sales(buyer, show, "pause");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var first = await Post(buyer, show, Guid.NewGuid(), show.Seats[0]);
        var held = await ReadHold(first);
        using var paused = await Sales(admin, show, "pause");
        Assert.Equal(HttpStatusCode.Redirect, paused.StatusCode);
        Assert.Equal(held.HoldId, Assert.Single(await Current(buyer, show)).HoldId);
        using var rejected = await Post(buyer, show, Guid.NewGuid(), show.Seats[1]);
        await Problem(rejected, HttpStatusCode.Conflict, "SALES_PAUSED");
        using var confirmed = await Confirm(buyer, held.HoldId, Guid.NewGuid());
        await ReadReceipt(confirmed, HttpStatusCode.Created);
        using var unauthorized = await Sales(buyer, show, "resume");
        Assert.Equal(HttpStatusCode.Forbidden, unauthorized.StatusCode);
        using var resumed = await Sales(admin, show, "resume");
        Assert.Equal(HttpStatusCode.Redirect, resumed.StatusCode);
        using var next = await Post(buyer, show, Guid.NewGuid(), show.Seats[1]);
        await ReadHold(next);
    }

    [Fact]
    public async Task ExpiredHoldFreesCapacityAndNoLongerBlocksArchive()
    {
        var show = await CreateShowtime();
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var buyer = await SignIn(show);
        using var first = await Post(buyer, show, Guid.NewGuid(), show.Seats[0]);
        var held = await ReadHold(first);
        await using var db = fixture.CreateContext();
        var service = new AdminOrdersService(db);
        var filters = new AdminOrderFilters(new() { ShowtimeId = show.Id }, [], [], null);
        async Task<EventMetrics> Read() => (await service.DashboardAsync(filters, default, default)).Analytics!.Overall;
        Assert.Equal(1, (await Read()).Held);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "SeatHolds" SET "ExpiresAt" = clock_timestamp() WHERE "Id" = {held.HoldId}
            """);
        var metrics = await Read();
        Assert.Equal(0, metrics.Held);
        Assert.Equal(show.Seats.Length, metrics.Available);
        Assert.Equal(0m, metrics.Attendance);
        using var archive = await Archive(admin, show);
        Assert.Equal(HttpStatusCode.Redirect, archive.StatusCode);
    }

    [Fact]
    public void RatiosUseCapacityAndSoldAsSeparateDenominators()
    {
        var empty = new EventMetrics("", 0, 0, 0, 0, 0);
        Assert.Equal(0m, empty.Occupancy);
        Assert.Equal(0m, empty.Attendance);
        var full = new EventMetrics("", 10, 1, 6, 2, 100);
        Assert.Equal(60m, full.Occupancy);
        Assert.Equal(33.3m, full.Attendance);
        Assert.Equal(3, full.Available);
        Assert.Equal(4, full.Unscanned);
    }
}
