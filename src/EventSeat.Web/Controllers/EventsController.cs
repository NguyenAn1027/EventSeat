using System.ComponentModel.DataAnnotations;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace EventSeat.Web.Controllers;

public sealed class EventSearch
{
    [StringLength(100)] public string? Q { get; set; }
    [StringLength(60)] public string? Category { get; set; }
    [Range(1, 10000)] public int Page { get; set; } = 1;
}

public sealed class EventsController(CatalogService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] EventSearch input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var results = await catalog.SearchAsync(input.Q, input.Category, input.Page, ct);
        return View(new CatalogIndex(results, await catalog.PublishedCategoriesAsync(ct)));
    }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] EventSearch input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        return PartialView("_EventCards", await catalog.SearchAsync(input.Q, input.Category, input.Page, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var item = await catalog.DetailAsync(id, ct);
        return item is null ? NotFound() : View(item);
    }
}
