using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Booking;

public sealed class ConfirmService(IDbContextFactory<ApplicationDbContext> contexts)
{
    public Task<OrderConfirmation> ConfirmAsync(string userId, Guid holdId, Guid key, CancellationToken ct)
    {
        var booking = new BookingTransaction(userId, "ConfirmHold", key, holdId.ToString("D"));
        return booking.ExecuteAsync<OrderConfirmation>(contexts, async (db, token) =>
        {
            var result = await ConfirmUnderLockAsync(db, userId, holdId, token);
            return (result.Receipt.OrderId, result);
        }, async (db, token) =>
        {
            if (!await OwnedHold(db, userId, holdId).AnyAsync(token)) throw HoldNotFound();
            var resultId = await booking.ReadResultIdAsync(db, token);
            if (resultId is null) return null;
            var receipt = await Receipts(db, userId, holdId, resultId).SingleAsync(token);
            return new OrderConfirmation(receipt, Created: false);
        }, ct);
    }

    private static async Task<OrderConfirmation> ConfirmUnderLockAsync(
        ApplicationDbContext db, string userId, Guid holdId, CancellationToken ct)
    {
        var parent = await OwnedHold(db, userId, holdId)
            .Select(h => new { h.ShowtimeId, h.Showtime.EventId }).SingleOrDefaultAsync(ct)
            ?? throw HoldNotFound();
        var item = await BookingTransaction.LockEventAsync(db, parent.EventId, ct) ?? throw InvalidHold();
        var showtime = await BookingTransaction.LockShowtimeAsync(db, parent.EventId, parent.ShowtimeId, ct)
            ?? throw InvalidHold();
        var hold = await db.SeatHolds.FromSqlInterpolated($"""
            SELECT * FROM "SeatHolds"
            WHERE "Id" = {holdId} AND "ShowtimeId" = {showtime.Id} AND "UserId" = {userId}
            FOR UPDATE
            """).AsNoTracking().SingleOrDefaultAsync(ct) ?? throw HoldNotFound();

        var items = await db.HoldItems.AsNoTracking().Where(i => i.HoldId == holdId).ToListAsync(ct);
        var seatIds = items.Select(i => i.ShowtimeSeatId).ToArray();
        var inventory = await BookingTransaction.LockInventoryAsync(db, showtime.Id, seatIds, ct);

        // A committed order is still the result after expiry, a sales cutoff, or archive.
        var previous = await Receipts(db, userId, holdId).SingleOrDefaultAsync(ct);
        if (previous is not null) return new OrderConfirmation(previous, Created: false);

        var decision = await BookingTransaction.ReadDecisionTimeAsync(db, ct);
        if (hold.ExpiresAt <= decision)
            throw new HoldRuleException(409, "HOLD_EXPIRED", "Lượt giữ ghế đã hết hạn. Vui lòng chọn ghế lại.");
        if (showtime.SalesCloseAt <= decision)
            throw new HoldRuleException(409, "SALES_CLOSED", "Suất diễn đã đóng bán.");
        if (item.Status is not (PublicationStatus.Published or PublicationStatus.SalesPaused) || items.Count == 0 || inventory.Count != items.Count
            || inventory.Any(s => s.ActiveHoldId != holdId)
            || await db.Tickets.AnyAsync(t => seatIds.Contains(t.ShowtimeSeatId), ct))
            throw InvalidHold();

        var order = new Order
        {
            Id = Guid.NewGuid(), HoldId = holdId, UserId = userId, ConfirmedAt = decision,
            Total = items.Sum(i => i.PriceSnapshot),
            Tickets = items.Select(i => new Ticket
            {
                Id = Guid.NewGuid(), HoldId = holdId, ShowtimeSeatId = i.ShowtimeSeatId
            }).ToList()
        };
        foreach (var seat in inventory) seat.ActiveHoldId = null;
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return new OrderConfirmation(new OrderReceipt(order.Id, order.Total, order.ConfirmedAt, order.Tickets.Count),
            Created: true, ShowtimeId: showtime.Id);
    }

    private static IQueryable<SeatHold> OwnedHold(ApplicationDbContext db, string userId, Guid holdId) =>
        db.SeatHolds.AsNoTracking().Where(h => h.Id == holdId && h.UserId == userId);

    private static IQueryable<OrderReceipt> Receipts(ApplicationDbContext db, string userId, Guid holdId, Guid? orderId = null) =>
        db.Orders.AsNoTracking().Where(o => o.UserId == userId && o.HoldId == holdId && (orderId == null || o.Id == orderId))
            .Select(o => new OrderReceipt(o.Id, o.Total, o.ConfirmedAt, o.Tickets.Count));

    private static HoldRuleException HoldNotFound() => new(404, "HOLD_NOT_FOUND", "Không tìm thấy lượt giữ ghế.");
    private static HoldRuleException InvalidHold() => new(409, "HOLD_INVALID", "Lượt giữ ghế này không còn dùng được.");
}
