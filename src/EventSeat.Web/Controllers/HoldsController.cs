using System.Security.Claims;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace EventSeat.Web.Controllers;

[ApiController]
[Authorize(Roles = AccountRoles.User)]
[Route("api/holds")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[HoldErrors]
public sealed class HoldsController(HoldService holds, ConfirmService confirmations, SeatNotifier notifier) : ControllerBase
{
    [HttpPost]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("create-hold")]
    [RequestSizeLimit(8192)]
    public async Task<ActionResult<HoldView>> Create(HoldRequest input, CancellationToken ct)
    {
        if (!TryReadKey(out var key)) return InvalidKey();

        var seatIds = input.SeatIds;
        if (input.ShowtimeId == Guid.Empty || seatIds is null || seatIds.Length is < 1 or > 8
            || seatIds.Contains(Guid.Empty) || seatIds.Distinct().Count() != seatIds.Length)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Chọn từ 1 đến 8 ghế khác nhau cho một suất diễn.");

        var result = await holds.CreateAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, key, input.ShowtimeId, seatIds, ct);
        await notifier.ChangedAsync(input.ShowtimeId);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{id:guid}/confirm")]
    [RequestSizeLimit(8192)]
    public async Task<ActionResult<OrderReceipt>> Confirm(Guid id, CancellationToken ct)
    {
        if (!TryReadKey(out var key)) return InvalidKey();
        if (id == Guid.Empty || HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Xác nhận bằng mã giữ ghế và gửi yêu cầu không có body.");

        var result = await confirmations.ConfirmAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, key, ct);
        if (!result.Created) return Ok(result.Receipt);
        await notifier.ChangedAsync(result.ShowtimeId);
        return Created(Url.Action(nameof(OrdersController.Details), "Orders", new { id = result.Receipt.OrderId }),
            result.Receipt);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Release(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Cần mã giữ ghế hợp lệ.");

        var showId = await holds.ReleaseAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct);
        await notifier.ChangedAsync(showId);
        return NoContent();
    }

    [HttpGet("current")]
    public async Task<ActionResult<List<HoldView>>> Current([FromQuery] Guid showtimeId, CancellationToken ct)
    {
        if (showtimeId == Guid.Empty)
            return HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Cần mã suất diễn hợp lệ.");

        return await holds.CurrentAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, showtimeId, ct);
    }

    private bool TryReadKey(out Guid key)
    {
        key = Guid.Empty;
        var keys = Request.Headers["Idempotency-Key"];
        return keys.Count == 1 && Guid.TryParseExact(keys[0], "D", out key) && key != Guid.Empty;
    }

    private ObjectResult InvalidKey() =>
        HoldErrorsAttribute.Result(HttpContext, 400, "VALIDATION_ERROR", "Idempotency-Key phải là một UUID hợp lệ.");
}
