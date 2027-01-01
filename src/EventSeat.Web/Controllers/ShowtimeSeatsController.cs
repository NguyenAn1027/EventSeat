using System.Security.Claims;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventSeat.Web.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/showtimes/{id:guid}/seats")]
public sealed class ShowtimeSeatsController(CatalogService catalog) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SeatMap>> Get(Guid id, CancellationToken ct)
    {
        var map = await catalog.ReadSeatMapAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier), ct);
        return map is null ? NotFound() : Ok(map);
    }
}
