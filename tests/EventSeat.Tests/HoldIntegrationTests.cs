using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventSeat.Tests;

public sealed partial class HoldIntegrationTests : IClassFixture<DatabaseFixture>
{
    private static readonly string Password = $"Fixture!1{Guid.NewGuid():N}";
    private const string Register = "/Identity/Account/Register";
    private const string Login = "/Identity/Account/Login";
    private readonly DatabaseFixture fixture;

    public HoldIntegrationTests(DatabaseFixture fixture) => this.fixture = fixture;

    [Theory]
    [InlineData(2)]
    [InlineData(50)]
    public async Task OneUserWinsWhenSessionsCompeteForTheSameSeat(int count)
    {
        var sample = await CreateShowtime();
        var users = new Session[count];
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, count), new ParallelOptions { MaxDegreeOfParallelism = 8 },
                async (index, _) => users[index] = await SignIn(sample));
            var keys = users.Select(_ => Guid.NewGuid()).ToArray();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var attempts = users.Select(async (user, index) =>
            {
                await gate.Task;
                using var response = await Post(user, sample, keys[index], sample.Seats[0]);
                if (response.StatusCode != HttpStatusCode.Created)
                {
                    await Problem(response, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
                    return (Hold: (HoldView?)null, Key: keys[index], user.UserId);
                }
                return (Hold: (HoldView?)await ReadHold(response), Key: keys[index], user.UserId);
            }).ToArray();
            gate.SetResult();
            var winner = Assert.Single(await Task.WhenAll(attempts), attempt => attempt.Hold is not null);
            var hold = winner.Hold!;
            Assert.Equal(TimeSpan.FromMinutes(10), hold.ExpiresAt - hold.ServerNow);
            await using var db = fixture.CreateContext();
            var stored = Assert.Single(await db.SeatHolds.Where(h => h.ShowtimeId == sample.Id).Include(h => h.Items).ToListAsync());
            Assert.Equal(winner.UserId, stored.UserId);
            Assert.Equal(sample.Seats[0], Assert.Single(stored.Items).ShowtimeSeatId);
            Assert.Equal(hold.HoldId, (await db.ShowtimeSeats.FindAsync(sample.Seats[0]))!.ActiveHoldId);
            var key = Assert.Single(await db.IdempotencyRecords.Where(k => keys.Contains(k.Key)).ToListAsync());
            Assert.Equal(winner.Key, key.Key);
            Assert.Equal(hold.HoldId, key.ResultId);
        }
        finally
        {
            foreach (var user in users) user?.Dispose();
        }
    }

    [Fact]
    public async Task OneUserReclaimsAnExpiredHoldWhenTwoSessionsCompete()
    {
        var show = await CreateShowtime();
        using var previousOwner = await SignIn(show);
        using var first = await SignIn(show);
        using var second = await SignIn(show);
        var previous = await Reserve(previousOwner, show, show.Seats[0]);
        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "SeatHolds" SET "ExpiresAt" = clock_timestamp() WHERE "Id" = {previous.HoldId}
            """);

        var firstKey = Guid.NewGuid();
        var secondKey = Guid.NewGuid();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = new[] { (User: first, Key: firstKey), (User: second, Key: secondKey) }
            .Select(async attempt =>
            {
                await gate.Task;
                using var response = await Post(attempt.User, show, attempt.Key, show.Seats[0]);
                if (response.StatusCode == HttpStatusCode.Created)
                    return (Hold: (HoldView?)await ReadHold(response), attempt.User.UserId, attempt.Key);

                await Problem(response, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
                return (Hold: (HoldView?)null, attempt.User.UserId, attempt.Key);
            }).ToArray();
        gate.SetResult();

        var winner = Assert.Single(await Task.WhenAll(attempts), attempt => attempt.Hold is not null);
        var replacement = winner.Hold!;
        var holds = await db.SeatHolds.Where(h => h.ShowtimeId == show.Id).Include(h => h.Items).ToListAsync();
        Assert.Equal(2, holds.Count);
        var oldHold = Assert.Single(holds, h => h.Id == previous.HoldId);
        var newHold = Assert.Single(holds, h => h.Id == replacement.HoldId);
        Assert.Equal(previousOwner.UserId, oldHold.UserId);
        Assert.True(oldHold.ExpiresAt <= replacement.ServerNow);
        Assert.Equal(winner.UserId, newHold.UserId);
        Assert.Equal(show.Seats[0], Assert.Single(oldHold.Items).ShowtimeSeatId);
        Assert.Equal(show.Seats[0], Assert.Single(newHold.Items).ShowtimeSeatId);
        Assert.Equal(newHold.Id, (await db.ShowtimeSeats.FindAsync(show.Seats[0]))!.ActiveHoldId);
        var claim = Assert.Single(await db.IdempotencyRecords
            .Where(x => x.Operation == "CreateHold" && (x.Key == firstKey || x.Key == secondKey)).ToListAsync());
        Assert.Equal(winner.Key, claim.Key);
        Assert.Equal(winner.UserId, claim.UserId);
        Assert.Equal(newHold.Id, claim.ResultId);
        Assert.Empty(await Current(previousOwner, show));
    }

    [Fact]
    public async Task ConflictingOrCrossShowtimeSeatRollsBackTheWholeGroup()
    {
        var sample = await CreateShowtime();
        var other = await CreateShowtime();
        using var a = await SignIn(sample);
        using var b = await SignIn(sample);
        var requests = await Task.WhenAll(Post(a, sample, Guid.NewGuid(), sample.Seats[0], sample.Seats[1]),
            Post(b, sample, Guid.NewGuid(), sample.Seats[1], sample.Seats[0]));
        using var first = requests[0];
        using var second = requests[1];
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Created);
        await Problem(Assert.Single(requests, response => response.StatusCode != HttpStatusCode.Created),
            HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
        var key = Guid.NewGuid();
        using var blocked = await Post(b, sample, key, sample.Seats[2], sample.Seats[0]);
        var conflict = await Problem(blocked, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
        Assert.Equal(sample.Seats[0], conflict.GetProperty("seatIds")[0].GetGuid());
        using var crossShowtime = await Post(b, sample, key, sample.Seats[2], other.Seats[0]);
        await Problem(crossShowtime, HttpStatusCode.Conflict, "SEAT_UNAVAILABLE");
        await using var db = fixture.CreateContext();
        Assert.Null((await db.ShowtimeSeats.FindAsync(sample.Seats[2]))!.ActiveHoldId);
        Assert.False(await db.IdempotencyRecords.AnyAsync(x => x.Key == key));
        Assert.Equal(2, await db.HoldItems.CountAsync(x => x.ShowtimeId == sample.Id));
        using var retry = await Post(b, sample, key, sample.Seats[2]);
        await ReadHold(retry);
    }

    [Fact]
    public async Task CanonicalReplayPreservesTheResultAndCurrentIsScopedToTheOwner()
    {
        var sample = await CreateShowtime(4);
        using var a = await SignIn(sample);
        using var b = await SignIn(sample);
        var key = Guid.NewGuid();
        var responses = await Task.WhenAll(Post(a, sample, key, sample.Seats[0], sample.Seats[1]),
            Post(a, sample, key, sample.Seats[1], sample.Seats[0]));
        using var first = responses[0];
        using var replay = responses[1];
        var hold = await ReadHold(first);
        var repeated = await ReadHold(replay);
        Assert.Equal(hold.HoldId, repeated.HoldId);
        Assert.Equal(hold.ExpiresAt, repeated.ExpiresAt);
        Assert.Equal(hold.Items, repeated.Items);
        Assert.Equal(hold.Items.Sum(item => item.Price), repeated.Total);
        using var mismatch = await Post(a, sample, key, sample.Seats[2]);
        await Problem(mismatch, HttpStatusCode.Conflict, "IDEMPOTENCY_PAYLOAD_MISMATCH");
        Assert.Empty(await Current(b, sample));

        using var separate = await Post(b, sample, key, sample.Seats[2]);
        var other = await ReadHold(separate);
        using var secondForA = await Post(a, sample, Guid.NewGuid(), sample.Seats[3]);
        var additional = await ReadHold(secondForA);
        Assert.Equal(new[] { hold.HoldId, additional.HoldId }, (await Current(a, sample)).Select(x => x.HoldId));
        Assert.Equal(other.HoldId, Assert.Single(await Current(b, sample)).HoldId);
        using var guest = NewClient();
        using var map = await guest.GetAsync($"/api/showtimes/{sample.Id}/seats");
        Assert.Equal(HttpStatusCode.OK, map.StatusCode);
        var json = await map.Content.ReadAsStringAsync();
        Assert.DoesNotContain("holdId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("userId", json, StringComparison.OrdinalIgnoreCase);
        Assert.All((await map.Content.ReadFromJsonAsync<SeatMap>())!.Seats, seat => Assert.Equal("Held", seat.Status));

        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "SeatHolds" SET "ExpiresAt" = clock_timestamp() WHERE "Id" = {hold.HoldId}
            """);
        using var expiredReplay = await Post(a, sample, key, sample.Seats[0], sample.Seats[1]);
        var expired = await ReadHold(expiredReplay);
        Assert.Equal(hold.HoldId, expired.HoldId);
        Assert.True(expired.ServerNow >= expired.ExpiresAt);
        Assert.Equal(additional.HoldId, Assert.Single(await Current(a, sample)).HoldId);
        Assert.Equal(3, await db.SeatHolds.CountAsync(h => h.ShowtimeId == sample.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChecksDatabaseClockAfterWaitingForInventory(bool salesClosing)
    {
        var sample = await CreateShowtime(closesIn: TimeSpan.FromMinutes(2));
        using var a = await SignIn(sample);
        using var b = await SignIn(sample);
        using var before = await Post(a, sample, Guid.NewGuid(), sample.Seats[0]);
        var previous = await ReadHold(before);
        Assert.Equal(sample.Closes, previous.ExpiresAt);
        var target = salesClosing ? sample.Seats[1] : sample.Seats[0];

        await using var connection = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        await Lock(blocker, "ShowtimeSeats", target, "FOR UPDATE");
        var deadline = salesClosing
            ? await SetDeadline(connection, """
                UPDATE "Showtimes" SET "SalesCloseAt" = clock_timestamp() + interval '1300 ms'
                WHERE "Id" = @id RETURNING "SalesCloseAt"
                """, sample.Id)
            : await SetDeadline(connection, """
                UPDATE "SeatHolds" SET "ExpiresAt" = clock_timestamp() + interval '1300 ms'
                WHERE "Id" = @id RETURNING "ExpiresAt"
                """, previous.HoldId);
        var key = Guid.NewGuid();
        var attempt = Post(b, sample, key, target);
        await WaitForLock(connection, "ShowtimeSeats", "FOR UPDATE");
        await using (var clock = new NpgsqlCommand("SELECT clock_timestamp()", connection))
            Assert.True(Assert.IsType<DateTime>(await clock.ExecuteScalarAsync()) < deadline);
        await using (var wait = new NpgsqlCommand("SELECT pg_sleep_until(@deadline)", connection))
        {
            wait.Parameters.AddWithValue("deadline", deadline.AddMilliseconds(20));
            await wait.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        using var result = await attempt;
        await using var db = fixture.CreateContext();
        if (salesClosing)
        {
            await Problem(result, HttpStatusCode.Conflict, "SALES_CLOSED");
            Assert.Null((await db.ShowtimeSeats.FindAsync(target))!.ActiveHoldId);
            Assert.False(await db.IdempotencyRecords.AnyAsync(x => x.Key == key));
            Assert.Empty(await Current(a, sample));
        }
        else
        {
            var replacement = await ReadHold(result);
            Assert.True(replacement.ServerNow >= deadline);
            Assert.Equal(replacement.HoldId, (await db.ShowtimeSeats.FindAsync(target))!.ActiveHoldId);
            Assert.NotNull(await db.SeatHolds.FindAsync(previous.HoldId));
            Assert.Empty(await Current(a, sample));
        }
    }

    [Fact]
    public async Task LockTimeoutRollsBackTheClaimAndAllowsRetry()
    {
        var sample = await CreateShowtime();
        using var a = await SignIn(sample);
        var key = Guid.NewGuid();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        await Lock(blocker, "ShowtimeSeats", sample.Seats[0], "FOR UPDATE");
        using var unavailable = await Post(a, sample, key, sample.Seats[0]);
        await Problem(unavailable, HttpStatusCode.ServiceUnavailable, "DATABASE_UNAVAILABLE");
        await tx.CommitAsync();

        await using var db = fixture.CreateContext();
        Assert.False(await db.IdempotencyRecords.AnyAsync(x => x.Key == key));
        Assert.Empty(await Current(a, sample));
        using var retry = await Post(a, sample, key, sample.Seats[0]);
        await ReadHold(retry);
    }

    [Fact]
    public async Task CompositeForeignKeysRejectCrossShowtimeReferences()
    {
        var sample = await CreateShowtime();
        var other = await CreateShowtime();
        using var a = await SignIn(sample);
        using var result = await Post(a, sample, Guid.NewGuid(), sample.Seats[0]);
        var hold = await ReadHold(result);
        await using var db = fixture.CreateContext();
        var pointerError = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "ShowtimeSeats" SET "ActiveHoldId" = {hold.HoldId} WHERE "Id" = {other.Seats[0]}
                """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, pointerError.SqlState);
        var itemError = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "HoldItems" ("HoldId", "ShowtimeId", "ShowtimeSeatId", "PriceSnapshot")
                VALUES ({hold.HoldId}, {sample.Id}, {other.Seats[0]}, 100000)
                """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, itemError.SqlState);
    }

    [Fact]
    public async Task RequiresUserRoleAndCsrfAndValidatesTheWholeRequest()
    {
        var sample = await CreateShowtime();
        using var guest = NewClient();
        using var a = await SignIn(sample);
        using var b = await SignIn(sample);
        using var admin = await SignIn(sample, AccountRoles.Admin);
        using var anonymous = await guest.GetAsync($"/api/holds/current?showtimeId={sample.Id}");
        await Problem(anonymous, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        var key = Guid.NewGuid();
        using var anonymousRequest = new HttpRequestMessage(HttpMethod.Post, "/api/holds")
        {
            Content = JsonContent.Create(new HoldRequest(sample.Id, [sample.Seats[0]]))
        };
        anonymousRequest.Headers.Add("Idempotency-Key", key.ToString("D"));
        using var anonymousPost = await guest.SendAsync(anonymousRequest);
        await Problem(anonymousPost, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        using var denied = await Post(admin, sample, key, sample.Seats[0]);
        await Problem(denied, HttpStatusCode.Forbidden, "USER_ROLE_REQUIRED");

        using var missingCsrf = await Post(a with { Token = "" }, sample, key, sample.Seats[0]);
        await Problem(missingCsrf, HttpStatusCode.BadRequest, "CSRF_INVALID");
        using var wrongCsrf = await Post(a with { Token = b.Token }, sample, key, sample.Seats[0]);
        await Problem(wrongCsrf, HttpStatusCode.BadRequest, "CSRF_INVALID");
        using var duplicate = await Post(a, sample, key, sample.Seats[0], sample.Seats[0]);
        await Problem(duplicate, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        using var invalidKey = await Post(a, sample, Guid.Empty, sample.Seats[0]);
        await Problem(invalidKey, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        using var malformed = await a.Client.GetAsync("/api/holds/current?showtimeId=invalid");
        await Problem(malformed, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Empty(await Current(a, sample));
        await using var db = fixture.CreateContext();
        Assert.False(await db.SeatHolds.AnyAsync(h => h.ShowtimeId == sample.Id));
        Assert.False(await db.HoldItems.AnyAsync(i => i.ShowtimeId == sample.Id));
        Assert.False(await db.ShowtimeSeats.AnyAsync(s => s.ShowtimeId == sample.Id && s.ActiveHoldId != null));
        Assert.False(await db.IdempotencyRecords.AnyAsync(r => r.Key == key));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ArchiveAndHoldRespectTheEventLock(bool archiveFirst)
    {
        var sample = await CreateShowtime();
        using var a = await SignIn(sample);
        using var admin = await SignIn(sample, AccountRoles.Admin);
        await using var connection = await Connect();
        await using var blocker = await Connect();
        await using var tx = await blocker.BeginTransactionAsync();
        Task<HttpResponseMessage> archiving;
        Task<HttpResponseMessage> holding;
        if (archiveFirst)
        {
            await Lock(blocker, "Showtimes", sample.Id, "FOR SHARE");
            archiving = Archive(admin, sample);
            await WaitForLock(connection, "Showtimes", "FOR UPDATE");
            holding = Post(a, sample, Guid.NewGuid(), sample.Seats[0]);
            await WaitForLock(connection, "Events", "FOR SHARE");
        }
        else
        {
            await Lock(blocker, "ShowtimeSeats", sample.Seats[0], "FOR UPDATE");
            holding = Post(a, sample, Guid.NewGuid(), sample.Seats[0]);
            await WaitForLock(connection, "ShowtimeSeats", "FOR UPDATE");
            archiving = Archive(admin, sample);
            await WaitForLock(connection, "Events", "FOR UPDATE");
        }
        await tx.CommitAsync();
        using var archive = await archiving;
        Assert.Equal(archiveFirst ? HttpStatusCode.Redirect : HttpStatusCode.Conflict, archive.StatusCode);
        using var hold = await holding;
        if (archiveFirst) await Problem(hold, HttpStatusCode.NotFound, "SHOWTIME_NOT_FOUND");
        else
        {
            await ReadHold(hold);
            Assert.Single(await Current(a, sample));
            return;
        }
        Assert.Empty(await Current(a, sample));
        using var after = await Post(a, sample, Guid.NewGuid(), sample.Seats[1]);
        await Problem(after, HttpStatusCode.NotFound, "SHOWTIME_NOT_FOUND");
    }

    [Fact]
    public async Task HoldRateLimitIsScopedToTheAccount()
    {
        var show = await CreateShowtime();
        using var user = await SignIn(show);
        var key = Guid.NewGuid();
        for (var i = 0; i < 30; i++)
        {
            using var replay = await Post(user, show, key, show.Seats[0]);
            Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        }
        using var blocked = await Post(user, show, Guid.NewGuid(), show.Seats[1]);
        await Problem(blocked, HttpStatusCode.TooManyRequests, "HOLD_RATE_LIMIT");
        Assert.NotNull(blocked.Headers.RetryAfter);
        Assert.Single(await Current(user, show));
        using var other = await SignIn(show);
        using var allowed = await Post(other, show, Guid.NewGuid(), show.Seats[1]);
        await ReadHold(allowed);
    }

    [Fact]
    public async Task ConcurrentDisjointHoldsShareOneQuotaPerAccountAndShowtime()
    {
        var show = await CreateShowtime(6);
        using var buyer = await SignIn(show);
        var results = await Task.WhenAll(Post(buyer, show, Guid.NewGuid(), show.Seats[..3]),
            Post(buyer, show, Guid.NewGuid(), show.Seats[3..]));
        using var rejected = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        await Problem(rejected, HttpStatusCode.Conflict, "HOLD_LIMIT_EXCEEDED");
        using var accepted = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var held = await ReadHold(accepted);
        var spare = show.Seats.Except(held.Items.Select(i => i.SeatId)).ToArray();
        using var topUp = await Post(buyer, show, Guid.NewGuid(), spare[0]);
        await ReadHold(topUp);
        using var fifth = await Post(buyer, show, Guid.NewGuid(), spare[1]);
        await Problem(fifth, HttpStatusCode.Conflict, "HOLD_LIMIT_EXCEEDED");
        Assert.Equal(4, (await Current(buyer, show)).Sum(h => h.Items.Count));
        var other = await CreateShowtime();
        using var separate = await Post(buyer, other, Guid.NewGuid(), other.Seats[0]);
        await ReadHold(separate);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public async Task PurchasesAndLiveHoldsShareEventLimit(int limit)
    {
        var show = await CreateShowtime(10);
        using var buyer = await SignIn(show);
        using var other = await SignIn(show);
        await using var db = fixture.CreateContext();
        var item = await db.Events.SingleAsync(e => e.Id == show.EventId);
        Assert.Equal(4, item.SeatLimit);
        item.SeatLimit = limit;
        await db.SaveChangesAsync();
        var hold = await Reserve(buyer, show, show.Seats[0]);
        Assert.Equal(TimeSpan.FromMinutes(10), hold.ExpiresAt - hold.ServerNow);
        using var confirmed = await Confirm(buyer, hold.HoldId, Guid.NewGuid());
        await ReadReceipt(confirmed, HttpStatusCode.Created);
        var url = $"/api/showtimes/{show.Id}/seats";
        var map = await buyer.Client.GetFromJsonAsync<SeatMap>(url);
        Assert.Equal(limit, map!.SeatLimit);
        Assert.Equal(1, map.Purchased);
        Assert.Equal(0, (await other.Client.GetFromJsonAsync<SeatMap>(url))!.Purchased);
        await Reserve(buyer, show, show.Seats[1..limit]);
        using var over = await Post(buyer, show, Guid.NewGuid(), show.Seats[limit]);
        await Problem(over, HttpStatusCode.Conflict, "HOLD_LIMIT_EXCEEDED");
        await Reserve(other, show, show.Seats[limit]);
    }

    private async Task<Sample> CreateShowtime(int count = 3, TimeSpan? closesIn = null)
    {
        await using var db = fixture.CreateContext();
        var now = await db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync();
        var seats = await db.Seats.Where(s => s.VenueId == DemoSeeder.VenueId)
            .OrderBy(s => s.Row).ThenBy(s => s.Column).Take(count).ToListAsync();
        var show = new Showtime
        {
            Id = Guid.NewGuid(), VenueId = DemoSeeder.VenueId,
            SalesCloseAt = now.Add(closesIn ?? TimeSpan.FromHours(1)), StartsAt = now.AddDays(1),
            Seats = seats.Select(s => new ShowtimeSeat
            {
                Id = Guid.NewGuid(), SeatId = s.Id, VenueId = s.VenueId, Label = s.Label,
                Row = s.Row, Column = s.Column, Price = 100000 + 25000 * s.Column
            }).ToList()
        };
        var item = new Event
        {
            Id = Guid.NewGuid(), Slug = $"hold-{show.Id:N}", Title = "Kiểm thử giữ ghế",
            Category = "Kiểm thử", Description = "Dữ liệu kiểm thử.", Status = PublicationStatus.Published,
            Showtimes = [show]
        };
        db.Events.Add(item);
        await db.SaveChangesAsync();
        return new Sample(item.Id, show.Id, show.Seats.Select(s => s.Id).ToArray(), show.SalesCloseAt);
    }

    private HttpClient NewClient(WebApplicationFactory<Program>? app = null) =>
        (app ?? fixture.Factory).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<Session> SignIn(Sample show, string role = AccountRoles.User, string? existingEmail = null,
        WebApplicationFactory<Program>? app = null)
    {
        var client = NewClient(app);
        var email = existingEmail ?? $"{Guid.NewGuid():N}@example.invalid";
        if (role == AccountRoles.Admin && existingEmail is null)
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var admin = new IdentityUser { Email = email, UserName = email };
            Assert.True((await users.CreateAsync(admin, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, AccountRoles.Admin)).Succeeded);
        }
        var route = role == AccountRoles.User && existingEmail is null ? Register : Login;
        var authToken = Phase1IntegrationTests.Token(await client.GetStringAsync(route));
        using var response = await client.PostAsync(route, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password, ["__RequestVerificationToken"] = authToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var token = Phase1IntegrationTests.Token(await client.GetStringAsync($"/Events/Details/{show.EventId}"));
        await using var db = fixture.CreateContext();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        return new Session(client, token, userId);
    }

    private static async Task<HttpResponseMessage> Post(Session session, Sample show, Guid key, params Guid[] seats)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/holds")
        {
            Content = JsonContent.Create(new HoldRequest(show.Id, seats))
        };
        if (session.Token.Length > 0) request.Headers.Add("RequestVerificationToken", session.Token);
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        return await session.Client.SendAsync(request);
    }

    private async Task CloseGates(Sample show)
    {
        await using var db = fixture.CreateContext();
        var past = DateTime.UtcNow.AddHours(-6);
        await db.Showtimes.Where(s => s.EventId == show.EventId).ExecuteUpdateAsync(q =>
            q.SetProperty(s => s.SalesCloseAt, past).SetProperty(s => s.StartsAt, past.AddHours(1)));
    }

    private static Task<HttpResponseMessage> Archive(Session admin, Sample show) =>
        admin.Client.PostAsync($"/admin/events/{show.EventId}/archive", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = admin.Token }));

    private static async Task<HoldView[]> Current(Session user, Sample show) =>
        Assert.IsType<HoldView[]>(await user.Client.GetFromJsonAsync<HoldView[]>($"/api/holds/current?showtimeId={show.Id}"));

    private static async Task<HoldView> ReadHold(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return Assert.IsType<HoldView>(await response.Content.ReadFromJsonAsync<HoldView>());
    }

    private static async Task<JsonElement> Problem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(body);
        Assert.True(json.RootElement.TryGetProperty("code", out var errorCode), body);
        Assert.Equal(code, errorCode.GetString());
        Assert.True(json.RootElement.TryGetProperty("traceId", out var trace) && !string.IsNullOrEmpty(trace.GetString()), body);
        return json.RootElement.Clone();
    }

    private async Task<NpgsqlConnection> Connect()
    {
        var connection = new NpgsqlConnection(fixture.Connection);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task Lock(NpgsqlConnection connection, string table, Guid id, string clause)
    {
        await using var command = new NpgsqlCommand($"""SELECT "Id" FROM "{table}" WHERE "Id" = @id {clause}""", connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteScalarAsync();
    }

    private static async Task<DateTime> SetDeadline(NpgsqlConnection connection, string sql, Guid id)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Assert.IsType<DateTime>(await command.ExecuteScalarAsync());
    }

    private static async Task WaitForLock(NpgsqlConnection connection, string table, string clause,
        string verb = "FROM", int waiters = 1)
    {
        await using var command = new NpgsqlCommand("""
            SELECT count(*) >= @waiters FROM pg_stat_activity
            WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE @query
            """, connection);
        command.Parameters.AddWithValue("query", $"%{verb} \"{table}\"%{clause}%");
        command.Parameters.AddWithValue("waiters", waiters);
        var wait = Stopwatch.StartNew();
        while (wait.Elapsed < TimeSpan.FromSeconds(4))
        {
            if (await command.ExecuteScalarAsync() is true) return;
            await Task.Delay(15);
        }
        throw new TimeoutException($"No request waiting for {table} {clause}.");
    }

    private sealed record Sample(Guid EventId, Guid Id, Guid[] Seats, DateTime Closes);
    private sealed record Session(HttpClient Client, string Token, string UserId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }
}
