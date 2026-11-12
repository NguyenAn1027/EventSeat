using System.Data;
using System.Security.Cryptography;
using System.Text;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Modules.Booking;

internal sealed class BookingTransaction(string userId, string operation, Guid key, string payload)
{
    private const int MaxAttempts = 3;
    private readonly byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{operation}:{payload}"));

    public async Task<T> ExecuteAsync<T>(
        IDbContextFactory<ApplicationDbContext> contexts,
        Func<ApplicationDbContext, CancellationToken, Task<(Guid ResultId, T Response)>> write,
        Func<ApplicationDbContext, CancellationToken, Task<T?>> replay,
        CancellationToken ct) where T : class
    {
        for (var attempt = 1; ; attempt++)
        {
            var committing = false;
            try
            {
                await using var db = await contexts.CreateDbContextAsync(ct);
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '6s'", ct);

                var claimed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "IdempotencyRecords" ("UserId", "Operation", "Key", "RequestHash")
                    VALUES ({userId}, {operation}, {key}, {hash})
                    ON CONFLICT ("UserId", "Operation", "Key") DO NOTHING
                    """, ct);
                if (claimed == 0)
                {
                    // A new statement can see the winner after ON CONFLICT waits for its commit.
                    return await replay(db, ct)
                        ?? throw new InvalidOperationException("The committed booking result is missing.");
                }

                var (resultId, response) = await write(db, ct);
                var completed = await Records(db).ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.ResultId, resultId), ct);
                if (completed != 1) throw new InvalidOperationException("The booking key was not completed.");
                committing = true;
                await tx.CommitAsync(ct);
                return response;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && IsRetryable(ex))
            {
                if (committing)
                {
                    await using var recovery = await contexts.CreateDbContextAsync(ct);
                    var response = await replay(recovery, ct);
                    if (response is not null) return response;
                }
                if (attempt == MaxAttempts) throw;
                await Task.Delay(TimeSpan.FromMilliseconds(40 * attempt), ct);
            }
        }
    }

    public async Task<Guid?> ReadResultIdAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var record = await Records(db).AsNoTracking().SingleOrDefaultAsync(ct);
        if (record is null) return null;
        if (!record.RequestHash.AsSpan().SequenceEqual(hash))
            throw new HoldRuleException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH", "Mã gửi lại đã được dùng cho lựa chọn khác.");
        return record.ResultId ?? throw new InvalidOperationException("The committed booking result is missing.");
    }

    private IQueryable<IdempotencyRecord> Records(ApplicationDbContext db) =>
        db.IdempotencyRecords.Where(x => x.UserId == userId && x.Operation == operation && x.Key == key);

    public static Task<Event?> LockEventAsync(ApplicationDbContext db, Guid eventId, CancellationToken ct) =>
        db.Events.FromSqlInterpolated($"""
            SELECT * FROM "Events" WHERE "Id" = {eventId} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);

    public static Task<Showtime?> LockShowtimeAsync(ApplicationDbContext db, Guid eventId, Guid showtimeId, CancellationToken ct) =>
        db.Showtimes.FromSqlInterpolated($"""
            SELECT * FROM "Showtimes" WHERE "Id" = {showtimeId} AND "EventId" = {eventId} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);

    public static Task<List<ShowtimeSeat>> LockInventoryAsync(
        ApplicationDbContext db, Guid showtimeId, Guid[] seatIds, CancellationToken ct) =>
        db.ShowtimeSeats.FromSqlInterpolated($"""
            SELECT * FROM "ShowtimeSeats"
            WHERE "ShowtimeId" = {showtimeId} AND "Id" = ANY({seatIds})
            ORDER BY "Id" FOR UPDATE
            """).ToListAsync(ct);

    public static Task<DateTime> ReadDecisionTimeAsync(ApplicationDbContext db, CancellationToken ct) =>
        db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);

    public static bool IsRetryable(Exception ex)
    {
        // The EF provider can wrap transient query failures in InvalidOperationException.
        while ((ex is DbUpdateException or InvalidOperationException) && ex.InnerException is { } inner)
            ex = inner;
        return ex is NpgsqlException { IsTransient: true }
            or PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled
                or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure };
    }
}
