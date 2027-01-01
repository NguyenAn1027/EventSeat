using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Booking;

public sealed class HoldService(IDbContextFactory<ApplicationDbContext> contexts)
{
    public Task<HoldView> CreateAsync(string userId, Guid key, Guid showtimeId, Guid[] seatIds, CancellationToken ct)
    {
        var booking = new BookingTransaction(userId, "CreateHold", key, $"{showtimeId:D}:{string.Join(',', seatIds.Order())}");
        return booking.ExecuteAsync<HoldView>(contexts, async (db, token) =>
        {
            var result = await ReserveAsync(db, userId, showtimeId, seatIds, token);
            return (result.HoldId, result);
        }, async (db, token) =>
        {
            var resultId = await booking.ReadResultIdAsync(db, token);
            return resultId is null ? null : await Views(db.SeatHolds.AsNoTracking()
                .Where(h => h.UserId == userId && h.Id == resultId)).SingleAsync(token);
        }, ct);
    }

    internal static async Task<HoldView> ReserveAsync(
        ApplicationDbContext db, string userId, Guid showtimeId, Guid[] seatIds, CancellationToken ct)
    {
        var parentId = await db.Showtimes.AsNoTracking().Where(x => x.Id == showtimeId)
            .Select(x => (Guid?)x.EventId).SingleOrDefaultAsync(ct);
        if (parentId is null) throw ShowtimeNotFound();

        var item = await BookingTransaction.LockEventAsync(db, parentId.Value, ct);
        if (item?.Status == PublicationStatus.SalesPaused)
            throw new HoldRuleException(409, "SALES_PAUSED", "Sự kiện đang tạm ngừng bán vé.");
        if (item?.Status != PublicationStatus.Published) throw ShowtimeNotFound();

        var showtime = await BookingTransaction.LockShowtimeAsync(db, parentId.Value, showtimeId, ct)
            ?? throw ShowtimeNotFound();
        var inventory = await BookingTransaction.LockInventoryAsync(db, showtimeId, seatIds, ct);
        // Disjoint seats do not share a row lock. Serialize quota checks across processes.
        var quotaKey = $"hold:{showtimeId:D}:{userId}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({quotaKey}, 0))", ct);
        var decision = await BookingTransaction.ReadDecisionTimeAsync(db, ct);
        if (showtime.SalesCloseAt <= decision)
            throw new HoldRuleException(409, "SALES_CLOSED", "Suất diễn đã đóng bán.");

        var previousHoldIds = inventory.Select(x => x.ActiveHoldId).OfType<Guid>().Distinct().ToArray();
        var active = await db.SeatHolds.AsNoTracking()
            .Where(x => previousHoldIds.Contains(x.Id) && x.ExpiresAt > decision)
            .Select(x => x.Id).ToListAsync(ct);
        var booked = await db.Tickets.Where(x => seatIds.Contains(x.ShowtimeSeatId))
            .Select(x => x.ShowtimeSeatId).ToListAsync(ct);
        var rejected = seatIds.Except(inventory.Select(x => x.Id))
            .Concat(inventory.Where(x => x.ActiveHoldId is Guid holdId && active.Contains(holdId)).Select(x => x.Id))
            .Union(booked)
            .ToArray();
        if (rejected.Length > 0)
            throw new HoldRuleException(409, "SEAT_UNAVAILABLE", "Một hoặc nhiều ghế không còn khả dụng cho suất này.", rejected);

        // One statement sees either a live hold or its confirmed ticket during concurrent checkout.
        var used = await db.ShowtimeSeats.CountAsync(s => s.ShowtimeId == showtimeId
            && ((s.ActiveHold != null && s.ActiveHold.UserId == userId && s.ActiveHold.ExpiresAt > decision)
                || db.Tickets.Any(t => t.ShowtimeSeatId == s.Id && t.Order.UserId == userId)), ct);
        if (used + seatIds.Length > item.SeatLimit)
            throw new HoldRuleException(409, "HOLD_LIMIT_EXCEEDED",
                $"Bạn đã mua hoặc đang giữ {used} ghế. Mỗi tài khoản được tối đa {item.SeatLimit} ghế cho suất này.");

        var maximumExpiry = decision.AddMinutes(10);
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

    public async Task<Guid> ReleaseAsync(string userId, Guid holdId, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
        var hold = await db.SeatHolds.FromSqlInterpolated($"""
            SELECT * FROM "SeatHolds" WHERE "Id" = {holdId} FOR UPDATE
            """).SingleOrDefaultAsync(ct);
        if (hold is null || hold.UserId != userId)
            throw new HoldRuleException(404, "HOLD_NOT_FOUND", "Không tìm thấy lượt giữ ghế.");

        var hasOrder = await db.Orders.AnyAsync(o => o.HoldId == holdId, ct);
        if (hasOrder)
            throw new HoldRuleException(409, "HOLD_ALREADY_CONFIRMED", "Lượt giữ ghế đã được xác nhận đặt vé.");

        var now = await BookingTransaction.ReadDecisionTimeAsync(db, ct);
        await db.ShowtimeSeats.Where(s => s.ActiveHoldId == holdId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveHoldId, (Guid?)null), ct);
        if (hold.ExpiresAt > now)
        {
            hold.ExpiresAt = now;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return hold.ShowtimeId;
    }

    public async Task<List<HoldView>> CurrentAsync(string userId, Guid showtimeId, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        return await Views(db.SeatHolds.AsNoTracking()
            .Where(h => h.UserId == userId && h.ShowtimeId == showtimeId
                && h.ExpiresAt > ApplicationDbContext.StatementTimestamp()
                && (h.Showtime.Event.Status == PublicationStatus.Published || h.Showtime.Event.Status == PublicationStatus.SalesPaused)
                && h.Showtime.SalesCloseAt > ApplicationDbContext.StatementTimestamp()
                && !db.Orders.Any(order => order.HoldId == h.Id))
            .OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)).ToListAsync(ct);
    }

    private static IQueryable<HoldView> Views(IQueryable<SeatHold> holds) =>
        holds.Select(h => new HoldView(h.Id,
            h.Items.OrderBy(i => i.ShowtimeSeat.Row).ThenBy(i => i.ShowtimeSeat.Column)
                .Select(i => new HeldSeat(i.ShowtimeSeatId, i.ShowtimeSeat.Label, i.PriceSnapshot)).ToList(),
            h.Items.Sum(i => i.PriceSnapshot), h.ExpiresAt, ApplicationDbContext.StatementTimestamp()));

    private static HoldRuleException ShowtimeNotFound() => new(404, "SHOWTIME_NOT_FOUND", "Không tìm thấy suất diễn.");
}
