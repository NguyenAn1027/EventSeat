using EventSeat.Web.Data;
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
public sealed record AdminCheckInPage(CheckInResult? Result, int TotalCheckedIn, int TotalTickets, List<GateEntry> Recent);

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/checkin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminCheckInController(ApplicationDbContext db, TicketQrService qr) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => await Readout(null, ct);

    private async Task<IActionResult> Readout(CheckInResult? result, CancellationToken ct)
    {
        var totalTickets = await db.Tickets.AsNoTracking().CountAsync(ct);
        var totalCheckedIn = await db.Tickets.AsNoTracking().CountAsync(t => t.CheckedInAt != null, ct);
        var recent = await db.Tickets.AsNoTracking().Where(t => t.CheckedInAt != null)
            .OrderByDescending(t => t.CheckedInAt).ThenBy(t => t.Id).Take(5)
            .Select(t => new GateEntry(t.Order.Hold.Showtime.Event.Title, t.ShowtimeSeat.Label, t.CheckedInAt!.Value))
            .ToListAsync(ct);
        return View("Index", new AdminCheckInPage(result, totalCheckedIn, totalTickets, recent));
    }

    [HttpPost]
    public async Task<IActionResult> Index(string? code, CancellationToken ct)
    {
        var raw = code?.Trim() ?? "";
        CheckInResult result;
        if (!qr.TryVerifyPayload(raw, out var ticketId, out var error))
        {
            result = new(false, "invalid", error);
        }
        else
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
            var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Tickets"
                SET "CheckedInAt" = clock_timestamp()
                WHERE "Id" = {ticketId} AND "CheckedInAt" IS NULL
                """, ct);

            var ticket = await db.Tickets.AsNoTracking()
                .Where(t => t.Id == ticketId)
                .Select(t => new
                {
                    t.Id,
                    EventTitle = t.Order.Hold.Showtime.Event.Title,
                    StartsAt = t.Order.Hold.Showtime.StartsAt,
                    SeatLabel = t.ShowtimeSeat.Label,
                    t.CheckedInAt
                })
                .SingleOrDefaultAsync(ct);

            await tx.CommitAsync(ct);

            if (ticket is null)
            {
                result = new(false, "not_found", "Không tìm thấy vé này trong cơ sở dữ liệu.", ticketId);
            }
            else if (updated == 1)
            {
                result = new(true, "ok", $"Hợp lệ — Cho phép vào cửa (Ghế {ticket.SeatLabel}).",
                    ticket.Id, ticket.EventTitle, ticket.StartsAt, ticket.SeatLabel, ticket.CheckedInAt);
            }
            else
            {
                result = new(false, "already_used", $"Vé ghế {ticket.SeatLabel} ĐÃ ĐƯỢC CHECK-IN trước đó. Từ chối vào cửa.",
                    ticket.Id, ticket.EventTitle, ticket.StartsAt, ticket.SeatLabel, ticket.CheckedInAt);
            }
        }

        return await Readout(result, ct);
    }
}
