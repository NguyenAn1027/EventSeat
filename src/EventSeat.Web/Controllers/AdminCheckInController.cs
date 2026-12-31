using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Controllers;

public sealed record CheckInResult(
    bool Success,
    string Status,
    string Message,
    Guid? TicketId = null,
    string? EventTitle = null,
    DateTime? StartsAt = null,
    string? SeatLabel = null,
    DateTime? CheckedInAt = null);

public sealed record GateEntry(string EventTitle, string Seat, DateTime Time);
public sealed record GateShow(Guid Id, Guid EventId, string Title, DateTime StartsAt, string Venue);
public sealed record AdminCheckInPage(CheckInResult? Result, int TotalCheckedIn, int TotalTickets,
    List<GateEntry> Recent, List<GateShow> Shows, GateShow? Selected, bool AllowDemo, bool Demo);

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/checkin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminCheckInController(ApplicationDbContext db, TicketQrService qr, IWebHostEnvironment env) : Controller
{
    private IQueryable<GateShow> Shows(Guid? id = null) => db.Showtimes.AsNoTracking()
        .Where(s => (s.Event.Status == PublicationStatus.Published || s.Event.Status == PublicationStatus.SalesPaused) && (id == null || s.Id == id))
        .OrderBy(s => s.StartsAt).ThenBy(s => s.Event.Title)
        .Select(s => new GateShow(s.Id, s.EventId, s.Event.Title, s.StartsAt, s.Venue.Name));

    [HttpGet]
    public Task<IActionResult> Index(Guid? showtimeId, CancellationToken ct) => Readout(showtimeId, null, false, ct);

    private async Task<IActionResult> Readout(Guid? id, CheckInResult? result, bool demo, CancellationToken ct)
    {
        var shows = await Shows().ToListAsync(ct);
        var selected = shows.SingleOrDefault(s => s.Id == id);
        var tickets = db.Tickets.AsNoTracking().Where(t => t.ShowtimeSeat.ShowtimeId == id);
        var total = selected is null ? 0 : await tickets.CountAsync(ct);
        var used = total == 0 ? 0 : await tickets.CountAsync(t => t.CheckedInAt != null, ct);
        List<GateEntry> recent = used == 0 ? [] : await tickets.Where(t => t.CheckedInAt != null)
            .OrderByDescending(t => t.CheckedInAt).ThenBy(t => t.Id).Take(5)
            .Select(t => new GateEntry(t.ShowtimeSeat.Showtime.Event.Title, t.ShowtimeSeat.Label, t.CheckedInAt!.Value))
            .ToListAsync(ct);
        return View("Index", new AdminCheckInPage(result, used, total, recent, shows, selected, env.IsDevelopment(), demo));
    }

    [HttpPost]
    public async Task<IActionResult> Index([FromForm] Guid showtimeId, string? code, [FromForm] bool demo, CancellationToken ct)
    {
        if (!ModelState.IsValid || showtimeId == Guid.Empty) return BadRequest();
        if (demo && !env.IsDevelopment()) return Forbid();
        var show = await Shows(showtimeId).SingleOrDefaultAsync(ct);
        if (show is null) return NotFound();
        CheckInResult result;
        if (!qr.TryVerifyPayload(code?.Trim() ?? "", out var ticketId, out var error))
            result = new(false, "invalid", error);
        else
            result = await Admit(show, ticketId, demo, ct);
        return await Readout(showtimeId, result, demo, ct);
    }

    private async Task<CheckInResult> Admit(GateShow show, Guid ticketId, bool demo, CancellationToken ct)
    {
        // Test the seat's actual show and the server clock in the same write as the one-use guard.
        var opens = show.StartsAt.AddHours(-2);
        var closes = show.StartsAt.AddHours(4);
        var updated = await db.Tickets.Where(t => t.Id == ticketId && t.CheckedInAt == null
                && t.ShowtimeSeat.ShowtimeId == show.Id
                && (t.ShowtimeSeat.Showtime.Event.Status == PublicationStatus.Published || t.ShowtimeSeat.Showtime.Event.Status == PublicationStatus.SalesPaused)
                && (demo || (ApplicationDbContext.StatementTimestamp() >= opens
                    && ApplicationDbContext.StatementTimestamp() < closes)))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CheckedInAt, t => ApplicationDbContext.StatementTimestamp()), ct);

        var ticket = await db.Tickets.AsNoTracking().Where(t => t.Id == ticketId)
            .Select(t => new { t.ShowtimeSeat.ShowtimeId, t.ShowtimeSeat.Showtime.EventId,
                t.ShowtimeSeat.Label, t.CheckedInAt, Now = ApplicationDbContext.StatementTimestamp() })
            .SingleOrDefaultAsync(ct);
        if (ticket is null) return new(false, "not_found", "Không tìm thấy vé.");
        if (ticket.EventId != show.EventId) return new(false, "wrong_event", "Vé thuộc sự kiện khác.");
        if (ticket.ShowtimeId != show.Id) return new(false, "wrong_showtime", "Vé thuộc suất diễn khác.");
        if (updated == 1)
            return new(true, "ok", $"Cho phép vào cửa · Ghế {ticket.Label}.",
                ticketId, show.Title, show.StartsAt, ticket.Label, ticket.CheckedInAt);
        if (ticket.CheckedInAt.HasValue)
            return new(false, "already_used", "Vé đã được sử dụng. Từ chối vào cửa.",
                ticketId, show.Title, show.StartsAt, ticket.Label, ticket.CheckedInAt);
        if (ticket.Now < opens) return new(false, "too_early", "Chưa đến giờ mở cổng.");
        return new(false, "closed", "Cổng đã đóng hoặc suất diễn đã ngừng hoạt động.");
    }
}
