using System.Security.Claims;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Controllers;

public sealed record StressShow(Guid EventId, string Title, Guid Id, DateTime StartsAt, string Venue);

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/stress-lab")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminStressLabController(
    ApplicationDbContext db, StressLabService lab, ILogger<AdminStressLabController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await db.Showtimes.AsNoTracking()
            .Where(s => s.Event.Status == PublicationStatus.Published
                && s.SalesCloseAt > ApplicationDbContext.StatementTimestamp() && s.Seats.Any())
            .OrderBy(s => s.Event.Title).ThenBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => new StressShow(s.EventId, s.Event.Title, s.Id, s.StartsAt, s.Venue.Name))
            .ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Index(Guid seatId, Guid runId, int requestCount = 50, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || seatId == Guid.Empty || requestCount is not (10 or 25 or 50 or 100))
            return BadRequest(new { message = "Chọn một ghế và mức tải hợp lệ." });

        var target = await db.ShowtimeSeats.AsNoTracking()
            .Where(s => s.Id == seatId && s.Showtime.Event.Status == PublicationStatus.Published
                && s.Showtime.SalesCloseAt > ApplicationDbContext.StatementTimestamp()
                && !db.Tickets.Any(t => t.ShowtimeSeatId == s.Id)
                && (s.ActiveHold == null || s.ActiveHold.ExpiresAt <= ApplicationDbContext.StatementTimestamp()))
            .Select(s => new { s.ShowtimeId, s.Label }).SingleOrDefaultAsync(ct);
        if (target is null)
            return Conflict(new { message = "Ghế đã có người giữ, đã bán hoặc suất đã đóng. Hãy chọn ghế trống khác." });

        try
        {
            var result = await lab.RunAsync(runId, User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                target.ShowtimeId, seatId, requestCount, ct);
            if (result is null)
                return Conflict(new { message = "Một lượt thử khác đang chạy. Vui lòng chờ kết quả." });
            return Json(new { target.Label, report = result });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Stress Lab failed for seat {SeatId}", seatId);
            return StatusCode(503, new { message = "Không hoàn tất được kiểm thử. Kiểm tra trạng thái ghế và nhật ký máy chủ." });
        }
    }
}
