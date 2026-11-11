using System.Security.Claims;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventSeat.Web.Controllers;

[ApiController]
[Authorize(Roles = AccountRoles.User)]
[Route("api/holds")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[HoldErrors]
public sealed class HoldsController(HoldService holds) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(8192)]
    public async Task<ActionResult<HoldView>> Create(HoldRequest input, CancellationToken ct)
    {
        var keys = Request.Headers["Idempotency-Key"];
        if (keys.Count != 1 || !Guid.TryParseExact(keys[0], "D", out var key) || key == Guid.Empty)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Idempotency-Key phải là một UUID hợp lệ.");

        var seatIds = input.SeatIds;
        if (input.ShowtimeId == Guid.Empty || seatIds is null || seatIds.Length is < 1 or > 8
            || seatIds.Contains(Guid.Empty) || seatIds.Distinct().Count() != seatIds.Length)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Chọn từ 1 đến 8 ghế khác nhau cho một suất diễn.");

        var result = await holds.CreateAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, key, input.ShowtimeId, seatIds, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("current")]
    public async Task<ActionResult<List<HoldView>>> Current([FromQuery] Guid showtimeId, CancellationToken ct)
    {
        if (showtimeId == Guid.Empty)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Cần mã suất diễn hợp lệ.");

        return await holds.CurrentAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, showtimeId, ct);
    }
}
