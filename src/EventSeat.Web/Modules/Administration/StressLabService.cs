using System.Collections.Concurrent;
using System.Data;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using System.Diagnostics;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Booking;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Modules.Administration;

public sealed record AttemptUpdate(int Number, string Status, double Ms);

public sealed record StressReport(int Total, int Workers, int Peak, int Won, int Conflicts, int Errors,
    int Active, bool Cleaned, double SetupMs, double WallMs, double MinMs, double AvgMs, double P95Ms,
    double MaxMs, string? ErrorCode, AttemptUpdate[] Attempts)
{
    public bool Passed => Won == 1 && Conflicts == Total - 1 && Errors == 0 && Active == 1 && Cleaned;
}

public sealed class StressLabService(
    IDbContextFactory<ApplicationDbContext> contexts, IHubContext<MonitorHub> hub, ILogger<StressLabService> logger)
{
    // Keep simultaneous admin submissions from multiplying the database connection budget.
    private static readonly SemaphoreSlim SingleRun = new(1, 1);

    public async Task<StressReport?> RunAsync(Guid runId, string userId, Guid showId, Guid seatId, int count, CancellationToken ct)
    {
        if (!await SingleRun.WaitAsync(0, ct)) return null;
        try
        {
            // Never wait on a browser inside a timed database transaction.
            var updates = Channel.CreateUnbounded<AttemptUpdate>();
            var delivery = PublishAsync(updates.Reader, userId, runId, ct);
            try { return await CompeteAsync(userId, showId, seatId, count, updates.Writer, ct); }
            finally
            {
                updates.Writer.Complete();
                await delivery;
            }
        }
        finally { SingleRun.Release(); }
    }

    private async Task PublishAsync(ChannelReader<AttemptUpdate> reader, string userId, Guid runId, CancellationToken ct)
    {
        if (runId == Guid.Empty) return;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await foreach (var update in reader.ReadAllAsync(ct))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(2));
                await hub.Clients.User(userId).SendAsync("Progress", runId, update, timeout.Token);
                timeout.CancelAfter(Timeout.Infinite);
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Live updates interrupted. Final report includes all attempts");
        }
    }

    private async Task<StressReport> CompeteAsync(string userId, Guid showId, Guid seatId, int count,
        ChannelWriter<AttemptUpdate> updates, CancellationToken ct)
    {
        var setup = Stopwatch.StartNew();
        await using var audit = await contexts.CreateDbContextAsync(ct);
        var builder = new NpgsqlConnectionStringBuilder(audit.Database.GetConnectionString());
        var capacity = await audit.Database.SqlQueryRaw<int>("""
            SELECT current_setting('max_connections')::int - current_setting('superuser_reserved_connections')::int
                - (SELECT count(*)::int FROM pg_stat_activity
                   WHERE backend_type = 'client backend' AND (state IS DISTINCT FROM 'idle'
                          OR datname IS DISTINCT FROM current_database() OR usename IS DISTINCT FROM current_user))
                AS "Value"
            """).SingleAsync(ct);
        var workers = Math.Min(count, Math.Min(capacity - 6, builder.MaxPoolSize - 4));
        if (workers < 2) throw new InvalidOperationException("Insufficient PostgreSQL capacity.");

        var connections = new ConcurrentBag<ApplicationDbContext>();
        var created = new ConcurrentBag<Guid>();
        var times = new double[count];
        var attempts = new AttemptUpdate[count];
        int won = 0, conflicts = 0, active = 0, peak = 0, running = 0;
        string? error = null;
        var wall = new Stopwatch();

        async Task Attempt(ApplicationDbContext db, int index)
        {
            var status = "error";
            updates.TryWrite(new(index + 1, "running", 0));
            var watch = Stopwatch.StartNew();
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                var concurrent = Interlocked.Increment(ref running);
                try
                {
                    lock (times) peak = Math.Max(peak, concurrent);
                    await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '20s'", ct);
                    var hold = await HoldService.ReserveAsync(db, userId, showId, [seatId], ct);
                    // Remember the ID before commit, including the ambiguous commit/cancellation case.
                    created.Add(hold.HoldId);
                    await tx.CommitAsync(ct);
                    Interlocked.Increment(ref won);
                    status = "won";
                }
                catch (HoldRuleException ex) when (ex.Code == "SEAT_UNAVAILABLE")
                {
                    await tx.RollbackAsync(ct);
                    Interlocked.Increment(ref conflicts);
                    status = "conflict";
                }
                finally { Interlocked.Decrement(ref running); }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                var code = (ex.GetBaseException() as PostgresException)?.SqlState
                    ?? (ex as HoldRuleException)?.Code ?? ex.GetBaseException().GetType().Name;
                if (Interlocked.CompareExchange(ref error, code, null) is null)
                    logger.LogWarning(ex, "Stress Lab transaction failed on seat {SeatId}", seatId);
            }
            finally
            {
                times[index] = watch.Elapsed.TotalMilliseconds;
                attempts[index] = new(index + 1, status, Ms(times[index]));
                updates.TryWrite(attempts[index]);
                db.ChangeTracker.Clear();
            }
        }

        try
        {
            // Prepare connections separately so authentication time does not distort lock latency.
            await Parallel.ForEachAsync(Enumerable.Range(0, workers),
                new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct },
                async (_, token) =>
                {
                    var db = await contexts.CreateDbContextAsync(token);
                    connections.Add(db);
                    await db.Database.OpenConnectionAsync(token);
                });
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = connections.Select(async (db, index) =>
            {
                await gate.Task;
                for (var i = index; i < count; i += workers)
                    await Attempt(db, i);
            }).ToArray();
            setup.Stop();
            wall.Start();
            gate.SetResult();
            await Task.WhenAll(tasks);
            wall.Stop();
            var ids = created.ToArray();
            active = await audit.SeatHolds.CountAsync(h => ids.Contains(h.Id)
                && h.ExpiresAt > ApplicationDbContext.StatementTimestamp()
                && h.Items.Any(i => i.ShowtimeSeatId == seatId && i.ShowtimeSeat.ActiveHoldId == h.Id), ct);
        }
        finally
        {
            try
            {
                // A closed tab must not leave a synthetic hold on the public map.
                if (!created.IsEmpty) await CleanupAsync(audit, seatId, created.ToArray());
            }
            finally
            {
                foreach (var db in connections) await db.DisposeAsync();
            }
        }

        var testIds = created.ToArray();
        var cleaned = !await audit.SeatHolds.AnyAsync(h => testIds.Contains(h.Id), ct)
            && !await audit.ShowtimeSeats.AnyAsync(s => s.Id == seatId && s.ActiveHoldId.HasValue
                && testIds.Contains(s.ActiveHoldId.Value), ct);
        Array.Sort(times);
        static double Ms(double value) => Math.Round(value, 1);
        return new(count, workers, peak, won, conflicts, count - won - conflicts, active, cleaned,
            Ms(setup.Elapsed.TotalMilliseconds), Ms(wall.Elapsed.TotalMilliseconds),
            Ms(times[0]), Ms(times.Average()), Ms(times[(int)Math.Ceiling(count * .95) - 1]), Ms(times[^1]), error, attempts);
    }

    private static async Task CleanupAsync(ApplicationDbContext db, Guid seatId, Guid[] ids)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.ShowtimeSeats.Where(s => s.Id == seatId && s.ActiveHoldId.HasValue && ids.Contains(s.ActiveHoldId.Value))
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ActiveHoldId, (Guid?)null), token);
        await db.HoldItems.Where(i => ids.Contains(i.HoldId)).ExecuteDeleteAsync(token);
        await db.SeatHolds.Where(h => ids.Contains(h.Id)).ExecuteDeleteAsync(token);
        await tx.CommitAsync(token);
    }
}
