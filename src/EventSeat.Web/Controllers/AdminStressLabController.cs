using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics;
using System.Security.Claims;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Controllers;

public sealed record StressSeatOption(Guid Id, Guid ShowtimeId, string EventTitle, DateTime StartsAt, string Label, string Status);
public sealed record StressLabReport(
    string EventTitle,
    string SeatLabel,
    int TotalRequests,
    int WonCount,
    int ConflictCount,
    int ErrorCount,
    int AuditedActiveHolds,
    double MinMs,
    double AvgMs,
    double P95Ms,
    double MaxMs,
    double TotalWallMs,
    string? Warning = null);

public sealed record AdminStressLabPage(
    IReadOnlyList<StressSeatOption> Seats,
    Guid? SelectedSeatId,
    int RequestCount,
    StressLabReport? Report,
    string? Error = null);

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/stress-lab")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminStressLabController(IDbContextFactory<ApplicationDbContext> contexts) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var seats = await LoadSeatsAsync(ct);
        return View(new AdminStressLabPage(seats, seats.FirstOrDefault(s => s.Status == "Available")?.Id ?? seats.FirstOrDefault()?.Id, 50, null));
    }

    [HttpPost]
    public async Task<IActionResult> Index(Guid seatId, int requestCount = 50, CancellationToken ct = default)
    {
        var seats = await LoadSeatsAsync(ct);
        requestCount = Math.Clamp(requestCount, 5, 100);
        var target = seats.FirstOrDefault(s => s.Id == seatId);
        if (target is null)
            return View(new AdminStressLabPage(seats, seatId, requestCount, null, "Không tìm thấy ghế đã chọn."));

        if (target.Status != "Available")
            return View(new AdminStressLabPage(seats, seatId, requestCount, null,
                $"Ghế {target.Label} hiện đang ở trạng thái {target.Status}. Hãy chọn một ghế Còn trống để chạy Stress Lab."));

        var adminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var createdHoldIds = new ConcurrentBag<Guid>();
        var firstError = new ConcurrentQueue<string>();
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wall = Stopwatch.StartNew();

        var tasks = Enumerable.Range(1, requestCount).Select(async _ =>
        {
            await barrier.Task;
            var sw = Stopwatch.StartNew();
            try
            {
                await using var db = await contexts.CreateDbContextAsync(ct);
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '8s'", ct);

                var locked = await BookingTransaction.LockInventoryAsync(db, target.ShowtimeId, [target.Id], ct);
                var seat = locked.SingleOrDefault();
                var now = await BookingTransaction.ReadDecisionTimeAsync(db, ct);
                if (seat is null)
                {
                    await tx.RollbackAsync(ct);
                    return (Status: 404, Ms: sw.Elapsed.TotalMilliseconds);
                }

                var hasTicket = await db.Tickets.AnyAsync(t => t.ShowtimeSeatId == seat.Id, ct);
                var hasActiveHold = seat.ActiveHoldId is Guid holdId
                    && await db.SeatHolds.AsNoTracking().AnyAsync(h => h.Id == holdId && h.ExpiresAt > now, ct);

                if (hasTicket || hasActiveHold)
                {
                    await tx.RollbackAsync(ct);
                    return (Status: 409, Ms: sw.Elapsed.TotalMilliseconds);
                }

                var hold = new SeatHold
                {
                    Id = Guid.NewGuid(),
                    UserId = adminUserId,
                    ShowtimeId = target.ShowtimeId,
                    CreatedAt = now,
                    ExpiresAt = now.AddMinutes(5)
                };
                hold.Items.Add(new HoldItem
                {
                    ShowtimeId = target.ShowtimeId,
                    ShowtimeSeatId = seat.Id,
                    PriceSnapshot = 0
                });
                seat.ActiveHold = hold;
                db.SeatHolds.Add(hold);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                createdHoldIds.Add(hold.Id);
                return (Status: 201, Ms: sw.Elapsed.TotalMilliseconds);
            }
            catch (Exception ex)
            {
                firstError.Enqueue(ex.InnerException?.Message ?? ex.Message);
                return (Status: 500, Ms: sw.Elapsed.TotalMilliseconds);
            }
        }).ToArray();

        // Release all concurrent requests together for maximum contention.
        barrier.SetResult();
        var results = await Task.WhenAll(tasks);
        wall.Stop();

        var holdIdList = createdHoldIds.ToList();
        int auditedActive;
        await using (var auditDb = await contexts.CreateDbContextAsync(ct))
        {
            var now = await BookingTransaction.ReadDecisionTimeAsync(auditDb, ct);
            auditedActive = holdIdList.Count == 0
                ? 0
                : await auditDb.SeatHolds.AsNoTracking()
                    .CountAsync(h => holdIdList.Contains(h.Id) && h.ExpiresAt > now, ct);

            // Clean up synthetic stress holds so the seat remains available for the next demo.
            if (holdIdList.Count > 0)
            {
                await using var cleanupTx = await auditDb.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await auditDb.ShowtimeSeats.Where(s => s.ActiveHoldId != null && holdIdList.Contains(s.ActiveHoldId.Value))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveHoldId, (Guid?)null), ct);
                await auditDb.HoldItems.Where(i => holdIdList.Contains(i.HoldId)).ExecuteDeleteAsync(ct);
                await auditDb.SeatHolds.Where(h => holdIdList.Contains(h.Id)).ExecuteDeleteAsync(ct);
                await cleanupTx.CommitAsync(ct);
            }
        }

        var latencies = results.Select(r => r.Ms).OrderBy(x => x).ToArray();
        var p95Index = Math.Clamp((int)Math.Ceiling(latencies.Length * 0.95) - 1, 0, latencies.Length - 1);
        firstError.TryDequeue(out var warning);
        var report = new StressLabReport(
            target.EventTitle,
            target.Label,
            requestCount,
            results.Count(r => r.Status == 201),
            results.Count(r => r.Status == 409),
            results.Count(r => r.Status is not (201 or 409)),
            auditedActive,
            Math.Round(latencies.First(), 1),
            Math.Round(latencies.Average(), 1),
            Math.Round(latencies[p95Index], 1),
            Math.Round(latencies.Last(), 1),
            Math.Round(wall.Elapsed.TotalMilliseconds, 1),
            warning);

        return View(new AdminStressLabPage(seats, seatId, requestCount, report));
    }

    private async Task<List<StressSeatOption>> LoadSeatsAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        return await db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.Showtime.Event.Status == PublicationStatus.Published && s.Showtime.SalesCloseAt > now)
            .OrderBy(s => s.Showtime.Event.Title).ThenBy(s => s.Row).ThenBy(s => s.Column)
            .Take(120)
            .Select(s => new StressSeatOption(
                s.Id,
                s.ShowtimeId,
                s.Showtime.Event.Title,
                s.Showtime.StartsAt,
                s.Label,
                db.Tickets.Any(t => t.ShowtimeSeatId == s.Id) ? "Booked"
                    : s.ActiveHold != null && s.ActiveHold.ExpiresAt > now ? "Held" : "Available"))
            .ToListAsync(ct);
    }
}
