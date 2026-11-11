using System.Data;
using System.Security.Cryptography;
using System.Text;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Modules.Booking;

public sealed class HoldService(IDbContextFactory<ApplicationDbContext> contexts)
{
    private const string Operation = "CreateHold";
    private const int MaxAttempts = 3;

    public async Task<HoldView> CreateAsync(string userId, Guid key, Guid showtimeId, Guid[] seatIds, CancellationToken ct)
    {
        var canonical = $"{Operation}:{showtimeId:D}:{string.Join(',', seatIds.Order())}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));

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
                    VALUES ({userId}, {Operation}, {key}, {hash})
                    ON CONFLICT ("UserId", "Operation", "Key") DO NOTHING
                    """, ct);
                if (claimed == 0)
                {
                    // A separate statement sees the winner after ON CONFLICT waited for its commit.
                    return await ReadReplayAsync(db, userId, key, hash, ct)
                        ?? throw new InvalidOperationException("The committed hold result is missing.");
                }

                var result = await ReserveAsync(db, userId, showtimeId, seatIds, ct);
                await KeyQuery(db, userId, key).ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.ResultId, result.HoldId), ct);
                committing = true;
                await tx.CommitAsync(ct);
                return result;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && IsRetryable(ex))
            {
                if (committing)
                {
                    await using var recovery = await contexts.CreateDbContextAsync(ct);
                    var result = await ReadReplayAsync(recovery, userId, key, hash, ct);
                    if (result is not null) return result;
                }
                if (attempt == MaxAttempts) throw;
                await Task.Delay(TimeSpan.FromMilliseconds(40 * attempt), ct);
            }
        }
    }

    private static async Task<HoldView> ReserveAsync(
        ApplicationDbContext db, string userId, Guid showtimeId, Guid[] seatIds, CancellationToken ct)
    {
        var parentId = await db.Showtimes.AsNoTracking().Where(x => x.Id == showtimeId)
            .Select(x => (Guid?)x.EventId).SingleOrDefaultAsync(ct);
        if (parentId is null) throw ShowtimeNotFound();

        var item = await db.Events.FromSqlInterpolated($"""
            SELECT * FROM "Events" WHERE "Id" = {parentId.Value} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        if (item?.Status != PublicationStatus.Published) throw ShowtimeNotFound();

        var showtime = await db.Showtimes.FromSqlInterpolated($"""
            SELECT * FROM "Showtimes" WHERE "Id" = {showtimeId} AND "EventId" = {parentId.Value} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct) ?? throw ShowtimeNotFound();
        var inventory = await db.ShowtimeSeats.FromSqlInterpolated($"""
            SELECT * FROM "ShowtimeSeats"
            WHERE "ShowtimeId" = {showtimeId} AND "Id" = ANY({seatIds})
            ORDER BY "Id" FOR UPDATE
            """).ToListAsync(ct);

        var decision = await db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
        if (showtime.SalesCloseAt <= decision)
            throw new HoldRuleException(409, "SALES_CLOSED", "Suất diễn đã đóng bán.");

        var previousHoldIds = inventory.Select(x => x.ActiveHoldId).OfType<Guid>().Distinct().ToArray();
        var active = await db.SeatHolds.AsNoTracking()
            .Where(x => previousHoldIds.Contains(x.Id) && x.ExpiresAt > decision)
            .Select(x => x.Id).ToListAsync(ct);
        var rejected = seatIds.Except(inventory.Select(x => x.Id))
            .Concat(inventory.Where(x => x.ActiveHoldId is Guid holdId && active.Contains(holdId)).Select(x => x.Id))
            .ToArray();
        if (rejected.Length > 0)
            throw new HoldRuleException(409, "SEAT_UNAVAILABLE", "Một hoặc nhiều ghế không còn khả dụng cho suất này.", rejected);

        var maximumExpiry = decision.AddMinutes(5);
        var hold = new SeatHold
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ShowtimeId = showtimeId,
            CreatedAt = decision,
            ExpiresAt = maximumExpiry < showtime.SalesCloseAt ? maximumExpiry : showtime.SalesCloseAt
        };
        foreach (var seat in inventory)
        {
            hold.Items.Add(new HoldItem
            {
                ShowtimeId = showtimeId, ShowtimeSeatId = seat.Id, PriceSnapshot = seat.Price
            });
            seat.ActiveHold = hold;
        }
        db.SeatHolds.Add(hold);
        await db.SaveChangesAsync(ct);
        var items = inventory.OrderBy(s => s.Row).ThenBy(s => s.Column)
            .Select(s => new HeldSeat(s.Id, s.Label, s.Price)).ToArray();
        return new HoldView(hold.Id, items, items.Sum(s => s.Price), hold.ExpiresAt, decision);
    }

    public async Task<List<HoldView>> CurrentAsync(string userId, Guid showtimeId, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        return await Views(db.SeatHolds.AsNoTracking()
            .Where(h => h.UserId == userId && h.ShowtimeId == showtimeId
                && h.ExpiresAt > ApplicationDbContext.StatementTimestamp()
                && h.Showtime.Event.Status == PublicationStatus.Published
                && h.Showtime.SalesCloseAt > ApplicationDbContext.StatementTimestamp())
            .OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)).ToListAsync(ct);
    }

    private static async Task<HoldView?> ReadReplayAsync(
        ApplicationDbContext db, string userId, Guid key, byte[] hash, CancellationToken ct)
    {
        var record = await KeyQuery(db, userId, key).AsNoTracking().SingleOrDefaultAsync(ct);
        if (record is null) return null;
        if (!record.RequestHash.AsSpan().SequenceEqual(hash))
            throw new HoldRuleException(409, "IDEMPOTENCY_PAYLOAD_MISMATCH", "Mã gửi lại đã được dùng cho lựa chọn khác.");
        return await Views(db.SeatHolds.AsNoTracking().Where(h => h.UserId == userId && h.Id == record.ResultId))
            .SingleAsync(ct);
    }

    private static IQueryable<IdempotencyRecord> KeyQuery(ApplicationDbContext db, string userId, Guid key) =>
        db.IdempotencyRecords.Where(x => x.UserId == userId && x.Operation == Operation && x.Key == key);

    private static IQueryable<HoldView> Views(IQueryable<SeatHold> holds) =>
        holds.Select(h => new HoldView(h.Id,
            h.Items.OrderBy(i => i.ShowtimeSeat.Row).ThenBy(i => i.ShowtimeSeat.Column)
                .Select(i => new HeldSeat(i.ShowtimeSeatId, i.ShowtimeSeat.Label, i.PriceSnapshot)).ToList(),
            h.Items.Sum(i => i.PriceSnapshot), h.ExpiresAt, ApplicationDbContext.StatementTimestamp()));

    private static HoldRuleException ShowtimeNotFound() => new(404, "SHOWTIME_NOT_FOUND", "Không tìm thấy suất diễn.");

    internal static bool IsRetryable(Exception ex)
    {
        // The EF provider can wrap transient query failures in InvalidOperationException.
        while ((ex is DbUpdateException or InvalidOperationException) && ex.InnerException is { } inner)
            ex = inner;
        return ex is NpgsqlException { IsTransient: true }
            or PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled
                or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure };
    }
}
