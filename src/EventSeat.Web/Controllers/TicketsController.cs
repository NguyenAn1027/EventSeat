using System.Security.Claims;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Controllers;

[Authorize]
[Route("tickets")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TicketsController(ApplicationDbContext db, TicketQrService qr) : Controller
{
    private const int PageSize = 12;
    private const int MaxPage = 10000;

    [Authorize(Roles = AccountRoles.User)]
    [HttpGet("/my-tickets")]
    public async Task<IActionResult> Index(CancellationToken ct, [FromQuery] int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > MaxPage) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.UserId == userId && o.Status == OrderStatus.Confirmed && o.Tickets.Any())
            .OrderByDescending(o => o.ConfirmedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(o => new TicketOrder(o.Id, o.Hold.Showtime.Event.Title, o.Hold.Showtime.StartsAt, o.ConfirmedAt,
                o.Tickets.OrderBy(t => t.ShowtimeSeat.Row).ThenBy(t => t.ShowtimeSeat.Column)
                    .Select(t => new TicketLink(t.Id, t.ShowtimeSeat.Label)).ToList()))
            .ToListAsync(ct);
        return View(new TicketHistory(orders.Take(PageSize).ToList(), page, page < MaxPage && orders.Count > PageSize));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = User.IsInRole(AccountRoles.Admin);
        var ticket = await db.Tickets.AsNoTracking()
            .Where(t => t.Id == id && t.Order.Status == OrderStatus.Confirmed && (admin || t.Order.UserId == userId))
            .Select(t => new TicketDetails(t.Id, t.OrderId, t.ShowtimeSeat.Showtime.Event.Title,
                t.ShowtimeSeat.Showtime.StartsAt, t.ShowtimeSeat.Showtime.Venue.Name, t.ShowtimeSeat.Showtime.Venue.Address,
                t.Order.ConfirmedAt, t.ShowtimeSeat.Label, t.HoldItem.PriceSnapshot))
            .SingleOrDefaultAsync(ct);
        if (ticket is null) return NotFound();
        return View(new TicketDetailsPage(ticket, qr.Render(ticket.Id, HttpContext.TraceIdentifier)));
    }

    [HttpGet("{id:guid}/qr-payload")]
    public async Task<IActionResult> QrPayload(Guid id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = User.IsInRole(AccountRoles.Admin);
        var exists = await db.Tickets.AsNoTracking()
            .AnyAsync(t => t.Id == id && t.Order.Status == OrderStatus.Confirmed && (admin || t.Order.UserId == userId), ct);
        if (!exists) return NotFound();
        var payload = qr.BuildPayload(id);
        return payload is null ? StatusCode(StatusCodes.Status503ServiceUnavailable) : Content(payload, "text/plain; charset=utf-8");
    }
}
