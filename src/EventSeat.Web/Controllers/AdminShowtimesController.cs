using System.Text.Json;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Controllers;

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/events/{eventId:guid}/showtimes")]
public sealed class AdminShowtimesController(ApplicationDbContext db, AdminCatalogService service) : Controller
{
    private static readonly JsonSerializerOptions FormJson = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    [HttpGet("venue-seats")]
    public async Task<IActionResult> VenueSeats(Guid venueId, CancellationToken ct) =>
        Json(await db.Seats.AsNoTracking().Where(s => s.VenueId == venueId)
            .OrderBy(s => s.Row).ThenBy(s => s.Column)
            .Select(s => new { s.Label, s.Row, s.Column }).ToListAsync(ct));

    [HttpGet("create")]
    public async Task<IActionResult> Create(Guid eventId, CancellationToken ct)
    {
        var item = await db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId, ct);
        if (item is null) return NotFound();
        if (item.Status != PublicationStatus.Draft) return Conflict("Chỉ sự kiện Nháp được cấu hình suất.");
        await Populate(item.Title, null, ct);
        return View("Edit", new ShowtimeInput
        {
            Id = Guid.NewGuid(), EventId = eventId,
            SeatsJson = """
                [
                  { "label": "A1", "row": 1, "column": 1, "price": 250000 },
                  { "label": "A2", "row": 1, "column": 2, "price": 250000 }
                ]
                """
        });
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid eventId, Guid id, CancellationToken ct)
    {
        var item = await db.Showtimes.AsNoTracking().Include(s => s.Event).Include(s => s.Venue).Include(s => s.Seats)
            .SingleOrDefaultAsync(s => s.Id == id && s.EventId == eventId, ct);
        if (item is null) return NotFound();
        if (item.Event.Status != PublicationStatus.Draft) return Conflict("Chỉ sự kiện Nháp được cấu hình suất.");
        ViewData["FixedVenueId"] = item.VenueId;
        await Populate(item.Event.Title, item.Venue.Name, ct);
        return View(new ShowtimeInput
        {
            Id = id, EventId = eventId,
            StartsLocal = VietnamTime.ToLocal(item.StartsAt), SalesCloseLocal = VietnamTime.ToLocal(item.SalesCloseAt),
            SeatsJson = JsonSerializer.Serialize(item.Seats.OrderBy(s => s.Row).ThenBy(s => s.Column)
                .Select(s => new SeatInput(s.Label, s.Row, s.Column, s.Price, s.SeatId)), FormJson)
        });
    }

    [HttpPost("save"), RequestSizeLimit(100000)]
    public async Task<IActionResult> Save([FromRoute] Guid eventId, [FromForm] ShowtimeInput input, CancellationToken ct)
    {
        input.EventId = eventId; // Route is authoritative; service checks the show's parent again under lock.
        if (ModelState.IsValid)
        {
            try
            {
                await service.SaveShowtimeAsync(input, ct);
                TempData["Message"] = "Đã lưu suất diễn, sơ đồ ghế và giá.";
                return RedirectToAction("Details", "AdminEvents", new { id = eventId });
            }
            catch (CatalogRuleException ex)
            {
                if (ex.Status == 404) return NotFound();
                Response.StatusCode = ex.Status;
                ModelState.AddModelError("", ex.Message);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.CheckViolation })
            {
                Response.StatusCode = 409;
                ModelState.AddModelError("", "Dữ liệu ghế không hợp lệ hoặc đã thay đổi. Hãy kiểm tra lại địa điểm và mã ghế.");
            }
        }
        else Response.StatusCode = 400;
        var title = await db.Events.Where(e => e.Id == eventId).Select(e => e.Title).SingleOrDefaultAsync(ct);
        if (title is null) return NotFound();
        var fixedVenue = await db.Showtimes.Where(s => s.EventId == eventId && s.Id == input.Id)
            .Select(s => new { s.VenueId, s.Venue.Name }).SingleOrDefaultAsync(ct);
        ViewData["FixedVenueId"] = fixedVenue?.VenueId;
        await Populate(title, fixedVenue?.Name, ct);
        return View("Edit", input);
    }

    private async Task Populate(string title, string? fixedVenue, CancellationToken ct)
    {
        ViewData["EventTitle"] = title;
        ViewData["FixedVenue"] = fixedVenue;
        if (fixedVenue is null)
            ViewData["Venues"] = await db.Venues.AsNoTracking().OrderBy(v => v.Name).ThenBy(v => v.Id).ToListAsync(ct);
    }
}
