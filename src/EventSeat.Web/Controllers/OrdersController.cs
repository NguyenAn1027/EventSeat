using System.Security.Claims;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Controllers;

[Authorize]
[Route("orders")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrdersController(ApplicationDbContext db) : Controller
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = User.IsInRole(AccountRoles.Admin);
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == id && (admin || o.UserId == userId))
            .Select(o => new OrderDetails(o.Id, o.Hold.Showtime.Event.Title, o.Hold.Showtime.StartsAt,
                o.Hold.Showtime.Venue.Name, o.Hold.Showtime.Venue.Address, o.ConfirmedAt, o.Total,
                o.Hold.Items.OrderBy(i => i.ShowtimeSeat.Row).ThenBy(i => i.ShowtimeSeat.Column)
                    .Select(i => new HeldSeat(i.ShowtimeSeatId, i.ShowtimeSeat.Label, i.PriceSnapshot)).ToList()))
            .SingleOrDefaultAsync(ct);
        return order is null ? NotFound() : View(order);
    }
}
