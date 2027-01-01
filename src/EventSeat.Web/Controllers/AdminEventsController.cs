using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Controllers;

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin/events")]
public sealed class AdminEventsController(ApplicationDbContext db, AdminCatalogService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || page is < 1 or > 10000) return BadRequest();
        ViewData["Page"] = page;
        var items = await db.Events.AsNoTracking().OrderBy(e => e.Title).ThenBy(e => e.Id)
            .Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        ViewData["HasNext"] = page < 10000 && items.Count > 20;
        return View(items.Take(20).ToList());
    }

    [HttpGet("create")]
    public IActionResult Create() => View("Edit", new EventInput());

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Details(Guid id, CancellationToken ct) => DetailsPage(id, ct);

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var item = await db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);
        if (item is null) return NotFound();
        if (item.Status == PublicationStatus.Archived) return Conflict("Sự kiện đã lưu trữ không được sửa.");
        ViewData["Id"] = id;
        return View(new EventInput { Title = item.Title, Slug = item.Slug, Description = item.Description, Category = item.Category, SeatLimit = item.SeatLimit });
    }

    [HttpPost("create", Name = "AdminEventCreate"), HttpPost("{id:guid}/edit", Name = "AdminEventEdit")]
    public async Task<IActionResult> Save([FromRoute] Guid? id, [FromForm] EventInput input, CancellationToken ct)
    {
        ViewData["Id"] = id;
        if (!ModelState.IsValid)
        {
            Response.StatusCode = 400;
            return View("Edit", input);
        }
        try
        {
            var saved = await service.SaveEventAsync(id, input, ct);
            TempData["Message"] = "Đã lưu sự kiện.";
            return RedirectToAction(nameof(Details), new { id = saved });
        }
        catch (CatalogRuleException ex)
        {
            if (ex.Status == 404) return NotFound();
            Response.StatusCode = ex.Status;
            ModelState.AddModelError("", ex.Message);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Events_Slug" })
        {
            Response.StatusCode = 409;
            ModelState.AddModelError(nameof(input.Slug), "Slug đã được sử dụng.");
        }
        return View("Edit", input);
    }

    [HttpPost("{id:guid}/publish")]
    public Task<IActionResult> Publish(Guid id, CancellationToken ct) =>
        Change(id, () => service.ChangeStatusAsync(id, false, ct), "Đã công bố sự kiện.", ct);

    [HttpPost("{id:guid}/pause")]
    public Task<IActionResult> Pause(Guid id, CancellationToken ct) =>
        Change(id, () => service.SetSalesAsync(id, true, ct), "Đã tạm ngừng bán. Lượt giữ còn hạn vẫn được xác nhận.", ct);

    [HttpPost("{id:guid}/resume")]
    public Task<IActionResult> Resume(Guid id, CancellationToken ct) =>
        Change(id, () => service.SetSalesAsync(id, false, ct), "Đã mở bán lại.", ct);

    [HttpPost("{id:guid}/archive")]
    public Task<IActionResult> Archive(Guid id, CancellationToken ct) =>
        Change(id, () => service.ChangeStatusAsync(id, true, ct), "Đã lưu trữ sự kiện.", ct);

    [HttpPost("{id:guid}/delete")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        Change(id, () => service.DeleteEventAsync(id, ct), "Đã xóa sự kiện nháp.", ct, deleted: true);

    private async Task<IActionResult> Change(Guid id, Func<Task> work, string message, CancellationToken ct, bool deleted = false)
    {
        try
        {
            await work();
            TempData["Message"] = message;
            return deleted ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
        }
        catch (CatalogRuleException ex)
        {
            if (ex.Status == 404) return NotFound();
            Response.StatusCode = ex.Status;
            ViewData["ActionError"] = ex.Message;
            return await DetailsPage(id, ct);
        }
    }

    private async Task<IActionResult> DetailsPage(Guid id, CancellationToken ct)
    {
        var item = await db.Events.AsNoTracking().Include(e => e.Showtimes).ThenInclude(s => s.Venue)
            .Include(e => e.Showtimes).ThenInclude(s => s.Seats).SingleOrDefaultAsync(e => e.Id == id, ct);
        if (item is null) return NotFound();
        ViewData["Impact"] = await service.ImpactAsync(id, ct);
        return View("Details", item);
    }
}
