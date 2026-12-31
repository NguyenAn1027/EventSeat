using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using EventSeat.Web.Controllers;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Administration;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connection = DatabaseConfiguration.GetConnectionString(builder.Configuration);
if (builder.Environment.IsDevelopment())
{
    var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
    if (!settings.ShouldSerialize("Maximum Pool Size")) settings.MaxPoolSize = 110;
    connection = settings.ConnectionString;
}
builder.Services.AddDbContextFactory<ApplicationDbContext>(
    o => o.UseNpgsql(connection, p => p.SetPostgresVersion(17, 0)), ServiceLifetime.Scoped);
builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
{
    o.SignIn.RequireConfirmedAccount = false; // MVP has no email delivery.
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 10;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Stores.MaxLengthForKeys = 128; // Match the existing Identity migration after switching from AddDefaultIdentity.
}).AddEntityFrameworkStores<ApplicationDbContext>().AddErrorDescriber<VietnameseIdentityErrors>();
builder.Services.AddAuthorization(o => o.AddPolicy(AccountRoles.AdminPolicy, p => p.RequireRole(AccountRoles.Admin)));
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.LoginPath = "/Identity/Account/Login";
    var redirectToLogin = o.Events.OnRedirectToLogin;
    o.Events.OnRedirectToLogin = context => HoldErrorsAttribute.Matches(context.Request)
        ? HoldErrorsAttribute.WriteAsync(context.HttpContext, 401, "AUTH_REQUIRED", "Bạn cần đăng nhập để đặt vé.")
        : redirectToLogin(context);
    o.Events.OnRedirectToAccessDenied = context =>
    {
        if (HoldErrorsAttribute.Matches(context.Request))
            return HoldErrorsAttribute.WriteAsync(context.HttpContext, 403, "USER_ROLE_REQUIRED", "Cần tài khoản có quyền User để đặt vé.");
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "text/plain; charset=utf-8";
        return context.Response.WriteAsync("Bạn không có quyền truy cập trang này.");
    };
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<AdminCatalogService>();
builder.Services.AddScoped<AdminOrdersService>();
builder.Services.AddScoped<StressLabService>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("create-hold", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1), PermitLimit = 30, QueueLimit = 0
        }));
    options.OnRejected = async (rejection, _) =>
    {
        if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
            rejection.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(delay.TotalSeconds)).ToString();
        await HoldErrorsAttribute.WriteAsync(rejection.HttpContext, 429, "HOLD_RATE_LIMIT",
            "Bạn đã gửi quá nhiều yêu cầu giữ ghế. Vui lòng thử lại sau một phút.");
    };
});
builder.Services.AddSignalR();
builder.Services.AddSingleton<SeatNotifier>();
builder.Services.AddScoped<HoldService>();
builder.Services.AddScoped<ConfirmService>();
builder.Services.AddSingleton<TicketQrService>();
builder.Services.AddProblemDetails();
var app = builder.Build();

// Explicit maintenance command, never automatic production migrations at startup.
if (args.Contains("--initialize-database"))
{
    if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
        throw new InvalidOperationException("Demo initialization is restricted to Development or Testing.");
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    await DemoSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
    return;
}
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    if (app.Configuration["ReverseProxy:KnownAddress"] is { Length: > 0 } address)
    {
        if (!IPAddress.TryParse(address, out var proxy) || proxy.Equals(IPAddress.Any) || proxy.Equals(IPAddress.IPv6Any))
            throw new InvalidOperationException("ReverseProxy:KnownAddress must be the IP address of the trusted proxy.");

        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1
        };
        forwarded.KnownIPNetworks.Clear();
        forwarded.KnownProxies.Clear();
        forwarded.KnownProxies.Add(proxy);
        app.UseForwardedHeaders(forwarded);
    }
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapHub<SeatHub>("/live/seats");
app.MapHub<MonitorHub>("/live/monitor");
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (ApplicationDbContext db, RoleManager<IdentityRole> roles, CancellationToken ct) =>
{
    try
    {
        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any()
            || !await roles.RoleExistsAsync(AccountRoles.User)
            || !await roles.RoleExistsAsync(AccountRoles.Admin))
            return Results.StatusCode(503);
        await db.Events.AsNoTracking().Select(e => e.Id).Take(1).ToListAsync(ct);
        return Results.Ok(new { status = "ready" });
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return Results.StatusCode(503);
    }
});
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
public partial class Program { }
