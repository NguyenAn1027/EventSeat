using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests
{
    [Fact]
    public async Task ConfirmationUsesHoldSnapshotsAndChangesAvailabilityAndOrderAccess()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var other = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var guest = NewClient();
        var key = Guid.NewGuid();
        var hold = await Reserve(owner, show, show.Seats[0], show.Seats[1]);

        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ShowtimeSeats" SET "Price" = "Price" + 1000000 WHERE "Id" = {show.Seats[0]}
            """);

        using var created = await Confirm(owner, hold.HoldId, key);
        var receipt = await ReadReceipt(created, HttpStatusCode.Created);
        var path = $"/orders/{receipt.OrderId:D}";
        Assert.Equal(path, created.Headers.Location?.OriginalString);
        Assert.Equal(hold.Total, receipt.Total);
        Assert.Equal(DateTimeKind.Utc, receipt.ConfirmedAt.Kind);
        Assert.True(receipt.ConfirmedAt < hold.ExpiresAt);
        Assert.Equal(2, receipt.TicketCount);
        await AssertIssued(hold, owner.UserId, receipt);

        Assert.Empty(await Current(owner, show));
        var map = Assert.IsType<SeatMap>(await guest.GetFromJsonAsync<SeatMap>($"/api/showtimes/{show.Id}/seats"));
        foreach (var seat in hold.Items)
            Assert.Equal("Booked", Assert.Single(map.Seats, entry => entry.Id == seat.SeatId).Status);
        using var reclaim = await Post(other, show, Guid.NewGuid(), show.Seats[0], show.Seats[2]);
        await Problem(reclaim, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
        Assert.Null((await db.ShowtimeSeats.AsNoTracking().SingleAsync(s => s.Id == show.Seats[2])).ActiveHoldId);

        using var ownOrder = await owner.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, ownOrder.StatusCode);
        Assert.True(ownOrder.Headers.CacheControl?.NoStore);
        var html = await ownOrder.Content.ReadAsStringAsync();
        Assert.Contains("Đơn đã xác nhận", html);
        Assert.Contains("Tổng thanh toán giả lập", html);
        Assert.Contains("(UTC+7)", html);
        Assert.Contains(hold.Total.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")), html);
        using var adminOrder = await admin.Client.GetAsync(path);
        using var otherOrder = await other.Client.GetAsync(path);
        using var anonymousOrder = await guest.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, adminOrder.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherOrder.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, anonymousOrder.StatusCode);

        // Simulate the client losing the original receipt and sending the same request again.
        using var recovered = await Confirm(owner, hold.HoldId, key);
        Assert.Equal(receipt, await ReadReceipt(recovered, HttpStatusCode.OK));
        await AssertIssued(hold, owner.UserId, receipt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentConfirmationsReplayOneOrder(bool sameKey)
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        await using var db = fixture.CreateContext();
        var email = await db.Users.Where(u => u.Id == owner.UserId).Select(u => u.Email).SingleAsync();
        using var secondSession = await SignIn(show, existingEmail: email);
        Assert.Equal(owner.UserId, secondSession.UserId);
        var hold = await Reserve(owner, show, show.Seats[0], show.Seats[1]);
        var firstKey = Guid.NewGuid();
        var secondKey = sameKey ? firstKey : Guid.NewGuid();

        await using var observer = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        await Lock(blocker, "ShowtimeSeats", show.Seats[0], "FOR UPDATE");
        var first = Confirm(owner, hold.HoldId, firstKey);
        await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE");
        var second = Confirm(secondSession, hold.HoldId, secondKey);
        if (sameKey) await WaitForLock(observer, "IdempotencyRecords", "ON CONFLICT", verb: "INSERT INTO");
        else await WaitForLock(observer, "SeatHolds", "FOR UPDATE");
        await tx.CommitAsync();

        using var created = await first;
        using var replayed = await second;
        var receipt = await ReadReceipt(created, HttpStatusCode.Created);
        Assert.Equal(receipt, await ReadReceipt(replayed, HttpStatusCode.OK));
        await AssertIssued(hold, owner.UserId, receipt);
        var results = await db.IdempotencyRecords.Where(r => r.Operation == "ConfirmHold"
            && r.UserId == owner.UserId).ToListAsync();
        Assert.Equal(sameKey ? 1 : 2, results.Count);
        Assert.All(results, r => Assert.Equal(receipt.OrderId, r.ResultId));

        var another = await Reserve(owner, show, show.Seats[2]);
        using var mismatch = await Confirm(owner, another.HoldId, firstKey);
        await Problem(mismatch, HttpStatusCode.Conflict, "IDEMPOTENCY_PAYLOAD_MISMATCH");
        await AssertNotIssued(another.HoldId, firstKey, checkClaim: false);
    }

    [Fact]
    public async Task ConfirmThatDecidesBeforeExpiryBeatsReclaimEvenWhenCommitIsLater()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var other = await SignIn(show);
        var hold = await Reserve(owner, show, show.Seats[0]);

        await using var db = fixture.CreateContext();
        // Block the insert after tDecision, while confirmation still owns the inventory lock.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION wait_for_test_order() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock(34703);
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER test_order_wait BEFORE INSERT ON "Orders"
                FOR EACH ROW EXECUTE FUNCTION wait_for_test_order();
            """);
        try
        {
            await using var observer = await Connect();
            await using var blocker = await Connect();
            await using var tx = await blocker.BeginTransactionAsync();
            await using (var block = new NpgsqlCommand("SELECT pg_advisory_xact_lock(34703)", blocker))
                await block.ExecuteNonQueryAsync();
            var deadline = await SetConfirmDeadline(observer, hold.HoldId);
            var confirmation = Confirm(owner, hold.HoldId, Guid.NewGuid());
            await WaitForLock(observer, "Orders", "", verb: "INSERT INTO");
            var reclaimKey = Guid.NewGuid();
            var reclaim = Post(other, show, reclaimKey, show.Seats[0]);
            await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE");
            await WaitPast(observer, deadline);
            await tx.CommitAsync();

            using var created = await confirmation;
            using var rejected = await reclaim;
            var receipt = await ReadReceipt(created, HttpStatusCode.Created);
            Assert.True(receipt.ConfirmedAt < deadline);
            await Problem(rejected, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
            await AssertIssued(hold, owner.UserId, receipt);
            Assert.Empty(await Current(other, show));
            Assert.False(await db.IdempotencyRecords.AnyAsync(r => r.Key == reclaimKey));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER test_order_wait ON "Orders";
                DROP FUNCTION wait_for_test_order();
                """);
        }
    }

    [Fact]
    public async Task ReclaimQueuedFirstWinsAtExpiryAndKeepsItsPointer()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var other = await SignIn(show);
        var hold = await Reserve(owner, show, show.Seats[0]);
        var key = Guid.NewGuid();

        await using var observer = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        await Lock(blocker, "ShowtimeSeats", show.Seats[0], "FOR UPDATE");
        var deadline = await SetConfirmDeadline(observer, hold.HoldId);
        var reclaim = Post(other, show, Guid.NewGuid(), show.Seats[0]);
        await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE");
        var confirmation = Confirm(owner, hold.HoldId, key);
        await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE", waiters: 2);
        await WaitPast(observer, deadline);
        await tx.CommitAsync();

        using var reserved = await reclaim;
        using var rejected = await confirmation;
        var replacement = await ReadHold(reserved);
        Assert.True(replacement.ServerNow >= deadline);
        await Problem(rejected, HttpStatusCode.Conflict, "HOLD_EXPIRED");
        await AssertNotIssued(hold.HoldId, key);
        await using var db = fixture.CreateContext();
        Assert.Equal(replacement.HoldId, (await db.ShowtimeSeats.FindAsync(show.Seats[0]))!.ActiveHoldId);
        Assert.Equal(replacement.HoldId, Assert.Single(await Current(other, show)).HoldId);
    }

    [Fact]
    public async Task ConfirmationChecksSalesCutoffAfterWaitingForInventory()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        var hold = await Reserve(owner, show, show.Seats[0]);
        var key = Guid.NewGuid();
        await using var observer = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        await Lock(blocker, "ShowtimeSeats", show.Seats[0], "FOR UPDATE");
        var deadline = await SetDeadline(observer, """
            UPDATE "Showtimes" SET "SalesCloseAt" = clock_timestamp() + interval '1400 ms'
            WHERE "Id" = @id RETURNING "SalesCloseAt"
            """, show.Id);
        Assert.True(hold.ExpiresAt > deadline);
        var confirmation = Confirm(owner, hold.HoldId, key);
        await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE");
        await WaitPast(observer, deadline);
        await tx.CommitAsync();

        using var rejected = await confirmation;
        await Problem(rejected, HttpStatusCode.Conflict, "SALES_CLOSED");
        await AssertNotIssued(hold.HoldId, key);
        await using var db = fixture.CreateContext();
        Assert.Equal(hold.HoldId, (await db.ShowtimeSeats.FindAsync(show.Seats[0]))!.ActiveHoldId);
    }

    [Fact]
    public async Task ConfirmationAtExactExpiryIsRejectedAndRollsBackTheKey()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        var hold = await Reserve(owner, show, show.Seats[0]);
        var key = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseApplicationServiceProvider(fixture.Factory.Services)
            .UseNpgsql(fixture.Connection, p => p.SetPostgresVersion(17, 0))
            .AddInterceptors(new FixedDecisionTime(hold.ExpiresAt)).Options;
        var service = new ConfirmService(new TestContextFactory(options));
        var expired = await Assert.ThrowsAsync<HoldRuleException>(() =>
            service.ConfirmAsync(owner.UserId, hold.HoldId, key, default));
        Assert.Equal("HOLD_EXPIRED", expired.Code);
        await AssertNotIssued(hold.HoldId, key);

        using var retry = await Confirm(owner, hold.HoldId, key);
        await AssertIssued(hold, owner.UserId, await ReadReceipt(retry, HttpStatusCode.Created));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArchiveAndConfirmSerializeOnTheEventLock(bool archiveFirst)
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        var hold = await Reserve(owner, show, show.Seats[0]);
        var key = Guid.NewGuid();
        await using var observer = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        Task<HttpResponseMessage> archive;
        Task<HttpResponseMessage> confirm;
        if (archiveFirst)
        {
            await Lock(blocker, "Showtimes", show.Id, "FOR SHARE");
            archive = Archive(admin, show);
            await WaitForLock(observer, "Showtimes", "FOR UPDATE");
            confirm = Confirm(owner, hold.HoldId, key);
            await WaitForLock(observer, "Events", "FOR SHARE");
        }
        else
        {
            await Lock(blocker, "ShowtimeSeats", show.Seats[0], "FOR UPDATE");
            confirm = Confirm(owner, hold.HoldId, key);
            await WaitForLock(observer, "ShowtimeSeats", "FOR UPDATE");
            archive = Archive(admin, show);
            await WaitForLock(observer, "Events", "FOR UPDATE");
        }
        await tx.CommitAsync();

        using var archived = await archive;
        using var response = await confirm;
        Assert.Equal(HttpStatusCode.Redirect, archived.StatusCode);
        Assert.Empty(await Current(owner, show));
        if (archiveFirst)
        {
            await Problem(response, HttpStatusCode.Conflict, "HOLD_INVALID");
            await AssertNotIssued(hold.HoldId, key);
            return;
        }

        var receipt = await ReadReceipt(response, HttpStatusCode.Created);
        using var replay = await Confirm(owner, hold.HoldId, Guid.NewGuid());
        Assert.Equal(receipt, await ReadReceipt(replay, HttpStatusCode.OK));
        using var details = await owner.Client.GetAsync($"/orders/{receipt.OrderId:D}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        await AssertIssued(hold, owner.UserId, receipt);
    }

    [Theory]
    [InlineData("order")]
    [InlineData("ticket")]
    [InlineData("result")]
    public async Task WriteFailureRollsBackTheEntireConfirmation(string point)
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        var hold = await Reserve(owner, show, show.Seats[0], show.Seats[1]);
        var key = Guid.NewGuid();
        var (table, timing, guard) = point switch
        {
            "order" => ("Orders", "AFTER INSERT", ""),
            "ticket" => ("Tickets", "BEFORE INSERT", """
                IF NOT EXISTS (SELECT 1 FROM "Tickets" WHERE "OrderId" = NEW."OrderId") THEN
                    RETURN NEW;
                END IF;
                """),
            _ => ("IdempotencyRecords", "AFTER UPDATE", "")
        };
        await using var db = fixture.CreateContext();
        await using var connection = await Connect();
        // The table, timing and trigger body are fixed by the fixture above.
        await using var install = new NpgsqlCommand($$"""
            CREATE FUNCTION fail_test_confirmation() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                {{guard}}
                RAISE EXCEPTION 'Injected confirmation failure';
            END;
            $$;
            CREATE TRIGGER test_confirmation_failure {{timing}} ON "{{table}}"
                FOR EACH ROW EXECUTE FUNCTION fail_test_confirmation();
            """, connection);
        await install.ExecuteNonQueryAsync();
        try
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<ConfirmService>();
            var failure = await Record.ExceptionAsync(() => service.ConfirmAsync(owner.UserId, hold.HoldId, key, default));
            var postgres = Assert.IsType<PostgresException>(failure is DbUpdateException write ? write.InnerException : failure);
            Assert.Equal("Injected confirmation failure", postgres.MessageText);
            await AssertNotIssued(hold.HoldId, key);
            var seatIds = hold.Items.Select(i => i.SeatId).ToArray();
            var pointers = await db.ShowtimeSeats.Where(s => seatIds.Contains(s.Id)).Select(s => s.ActiveHoldId).ToListAsync();
            Assert.Equal(2, pointers.Count);
            Assert.All(pointers, pointer => Assert.Equal(hold.HoldId, pointer));
        }
        finally
        {
            await using var uninstall = new NpgsqlCommand($$"""
                DROP TRIGGER test_confirmation_failure ON "{{table}}";
                DROP FUNCTION fail_test_confirmation();
                """, connection);
            await uninstall.ExecuteNonQueryAsync();
        }
        using var retry = await Confirm(owner, hold.HoldId, key);
        await AssertIssued(hold, owner.UserId, await ReadReceipt(retry, HttpStatusCode.Created));
    }

    [Fact]
    public async Task ConfirmationRequiresOwnerUserRoleCsrfAndBodylessRequest()
    {
        var show = await CreateShowtime();
        using var owner = await SignIn(show);
        using var other = await SignIn(show);
        using var admin = await SignIn(show, AccountRoles.Admin);
        using var guest = NewClient();
        var hold = await Reserve(owner, show, show.Seats[0]);
        var key = Guid.NewGuid();
        using var anonymous = await guest.PostAsync($"/api/holds/{hold.HoldId:D}/confirm", null);
        await Problem(anonymous, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        using var adminDenied = await Confirm(admin, hold.HoldId, key);
        await Problem(adminDenied, HttpStatusCode.Forbidden, "USER_ROLE_REQUIRED");
        using var denied = await Confirm(other, hold.HoldId, key);
        await Problem(denied, HttpStatusCode.NotFound, "HOLD_NOT_FOUND");
        using var unknown = await Confirm(owner, Guid.NewGuid(), key);
        await Problem(unknown, HttpStatusCode.NotFound, "HOLD_NOT_FOUND");
        using var missingCsrf = await Confirm(owner with { Token = "" }, hold.HoldId, key);
        await Problem(missingCsrf, HttpStatusCode.BadRequest, "CSRF_INVALID");
        using var wrongCsrf = await Confirm(owner with { Token = other.Token }, hold.HoldId, key);
        await Problem(wrongCsrf, HttpStatusCode.BadRequest, "CSRF_INVALID");
        using var invalidKey = await Confirm(owner, hold.HoldId, Guid.Empty);
        await Problem(invalidKey, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        using var body = await Confirm(owner, hold.HoldId, key, JsonContent.Create(new { total = 1 }));
        await Problem(body, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        await using var db = fixture.CreateContext();
        await AssertNotIssued(hold.HoldId, key);
        Assert.Equal(hold.HoldId, (await db.ShowtimeSeats.AsNoTracking()
            .SingleAsync(s => s.Id == show.Seats[0])).ActiveHoldId);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ShowtimeSeats" SET "ActiveHoldId" = NULL WHERE "Id" = {show.Seats[0]}
            """);
        using var invalid = await Confirm(owner, hold.HoldId, key);
        await Problem(invalid, HttpStatusCode.Conflict, "HOLD_INVALID");
        await AssertNotIssued(hold.HoldId, key);
    }

    private static async Task<HoldView> Reserve(Session session, Sample show, params Guid[] seats)
    {
        using var response = await Post(session, show, Guid.NewGuid(), seats);
        return await ReadHold(response);
    }

    private static async Task<HttpResponseMessage> Confirm(Session session, Guid holdId, Guid key, HttpContent? body = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/holds/{holdId:D}/confirm") { Content = body };
        if (session.Token.Length > 0) request.Headers.Add("RequestVerificationToken", session.Token);
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        return await session.Client.SendAsync(request);
    }

    private static async Task<OrderReceipt> ReadReceipt(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.True(response.StatusCode == status, await response.Content.ReadAsStringAsync());
        return Assert.IsType<OrderReceipt>(await response.Content.ReadFromJsonAsync<OrderReceipt>());
    }

    private async Task AssertIssued(HoldView hold, string userId, OrderReceipt receipt)
    {
        await using var db = fixture.CreateContext();
        var order = Assert.Single(await db.Orders.Where(o => o.HoldId == hold.HoldId).Include(o => o.Tickets).ToListAsync());
        Assert.Equal(receipt.OrderId, order.Id);
        Assert.Equal(userId, order.UserId);
        Assert.Equal(hold.Total, order.Total);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(hold.Items.Select(i => i.SeatId).Order(), order.Tickets.Select(t => t.ShowtimeSeatId).Order());
        var ids = hold.Items.Select(i => i.SeatId).ToArray();
        Assert.False(await db.ShowtimeSeats.AnyAsync(s => ids.Contains(s.Id) && s.ActiveHoldId != null));
    }

    private async Task AssertNotIssued(Guid holdId, Guid key, bool checkClaim = true)
    {
        await using var db = fixture.CreateContext();
        Assert.False(await db.Orders.AnyAsync(o => o.HoldId == holdId));
        Assert.False(await db.Tickets.AnyAsync(t => t.HoldId == holdId));
        if (checkClaim) Assert.False(await db.IdempotencyRecords.AnyAsync(r => r.Key == key));
    }

    private static Task<DateTime> SetConfirmDeadline(NpgsqlConnection connection, Guid holdId) => SetDeadline(connection, """
        UPDATE "SeatHolds" SET "ExpiresAt" = clock_timestamp() + interval '1400 ms'
        WHERE "Id" = @id RETURNING "ExpiresAt"
        """, holdId);

    private static async Task WaitPast(NpgsqlConnection connection, DateTime deadline)
    {
        await using var command = new NpgsqlCommand("SELECT pg_sleep_until(@deadline)", connection);
        command.Parameters.AddWithValue("deadline", deadline.AddMilliseconds(20));
        await command.ExecuteNonQueryAsync();
    }

    private sealed class TestContextFactory(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
    }

    private sealed class FixedDecisionTime(DateTime decision) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            const string clock = "clock_timestamp() AS \"Value\"";
            if (command.CommandText.Contains(clock, StringComparison.Ordinal))
            {
                command.CommandText = command.CommandText.Replace(clock, "@decision AS \"Value\"", StringComparison.Ordinal);
                command.Parameters.Add(new NpgsqlParameter("decision", decision));
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
