using System.Diagnostics;
using EventSeat.Web.Modules.Booking;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EventSeat.Web.Controllers;

internal sealed class HoldErrorsAttribute : Attribute, IExceptionFilter, IAlwaysRunResultFilter, IOrderedFilter
{
    // Read the antiforgery result before ApiController maps it to a generic ProblemDetails.
    public int Order => -2100;

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is HoldRuleException rule)
            context.Result = Result(context.HttpContext, rule.Status, rule.Code, rule.Message, rule.SeatIds);
        else if (BookingTransaction.IsRetryable(context.Exception) && !context.HttpContext.RequestAborted.IsCancellationRequested)
            context.Result = Result(context.HttpContext, 503, "DATABASE_UNAVAILABLE", "Chưa thể xử lý đặt vé. Vui lòng thử lại.");
    }

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is IAntiforgeryValidationFailedResult)
            context.Result = Result(context.HttpContext, 400, "CSRF_INVALID", "Phiên xác thực biểu mẫu đã thay đổi. Tải lại trang rồi thử lại.");
        else if (context.Result is ObjectResult { Value: ValidationProblemDetails problem })
            problem.Extensions["code"] = "VALIDATION_ERROR";
    }

    public void OnResultExecuted(ResultExecutedContext context) { }

    public static bool Matches(HttpRequest request) => request.Path.StartsWithSegments("/api/holds");

    public static Task WriteAsync(HttpContext context, int status, string code, string title) =>
        Results.Problem(Details(context, status, code, title, null)).ExecuteAsync(context);

    public static ObjectResult Result(HttpContext context, int status, string code, string title, Guid[]? seatIds = null) =>
        new(Details(context, status, code, title, seatIds)) { StatusCode = status, ContentTypes = { "application/problem+json" } };

    private static ProblemDetails Details(HttpContext context, int status, string code, string title, Guid[]? seatIds)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        problem.Extensions["code"] = code;
        if (seatIds is not null) problem.Extensions["seatIds"] = seatIds;
        context.Response.Headers.CacheControl = "no-store";
        return problem;
    }
}
