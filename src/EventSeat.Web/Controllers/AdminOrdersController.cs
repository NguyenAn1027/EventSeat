using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventSeat.Web.Controllers;

[Authorize(Policy = AccountRoles.AdminPolicy), Route("admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminOrdersController(AdminOrdersService service) : Controller
{
    [HttpGet("orders")]
    public async Task<IActionResult> Index([FromQuery] AdminOrderFilter filter, int page = 1, CancellationToken ct = default)
    {
        var (dates, error) = ValidateFilter(filter, page);
        var filters = await service.LoadFiltersAsync(filter, error, ct);
        if (error is not null)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(new AdminOrderListPage(filters, [], 1, false));
        }
        return View(await service.ListAsync(filters, dates, page, ct));
    }

    [HttpGet("orders/export")]
    public async Task<IActionResult> ExportCsv([FromQuery] AdminOrderFilter filter, CancellationToken ct = default)
    {
        var (dates, error) = ValidateFilter(filter);
        if (error is not null) return BadRequest(error);
        var rows = await service.ExportAsync(filter, dates, ct);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("OrderId,EventTitle,ShowtimeUtcPlus7,ConfirmedAtUtcPlus7,TicketCount,TotalVnd");
        static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
        foreach (var r in rows)
        {
            sb.Append(Csv(r.Id.ToString("D"))).Append(',')
              .Append(Csv(r.EventTitle)).Append(',')
              .Append(Csv(VietnamTime.Format(r.StartsAt))).Append(',')
              .Append(Csv(VietnamTime.Format(r.ConfirmedAt))).Append(',')
              .Append(r.TicketCount).Append(',')
              .Append(r.Total.ToString(System.Globalization.CultureInfo.InvariantCulture))
              .AppendLine();
        }
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"eventseat-orders-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard([FromQuery] AdminOrderFilter filter, CancellationToken ct)
    {
        var (dates, error) = ValidateFilter(filter);
        var filters = await service.LoadFiltersAsync(filter, error, ct);
        if (error is not null)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(new AdminDashboardPage(filters, null));
        }
        return View(new AdminDashboardPage(filters, await service.TotalsAsync(filter, dates, ct)));
    }

    private (AdminOrderDateRange Dates, string? Error) ValidateFilter(AdminOrderFilter filter, int page = 1)
    {
        if (!ModelState.IsValid) return (default, "Bộ lọc hoặc số trang sai định dạng.");
        if (page is < 1 or > AdminOrdersService.LastPage) return (default, "Số trang phải từ 1 đến 10.000.");
        if (filter.From > filter.To) return (default, "Từ ngày phải trước hoặc bằng đến ngày.");

        try
        {
            DateTime? fromUtc = filter.From is { } from ? VietnamTime.ToUtc(from.ToDateTime(TimeOnly.MinValue)) : null;
            DateTime? beforeUtc = filter.To switch
            {
                null => null,
                // The next local midnight falls beyond DateOnly's range, while its UTC instant still fits.
                { } to when to == DateOnly.MaxValue => VietnamTime.ToUtc(to.ToDateTime(TimeOnly.MaxValue)).AddTicks(1),
                { } to => VietnamTime.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue))
            };
            return (new(fromUtc, beforeUtc), null);
        }
        catch (ArgumentException)
        {
            return (default, "Không thể quy đổi ngày đã chọn sang giờ Việt Nam.");
        }
    }
}
