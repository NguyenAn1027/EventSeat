using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventSeat.Web.Controllers;

[Route("Identity/Account")]
public sealed class AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn,
    ApplicationDbContext db, RoleManager<IdentityRole> roles) : Controller
{
    private const string InputPrefix = "Input";

    private string SafeReturn(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Content("~/");

    [HttpGet("Login")]
    public IActionResult Login(string? returnUrl)
    {
        ViewData["ReturnUrl"] = SafeReturn(returnUrl);
        return View(new LoginInput());
    }

    [HttpPost("Login")]
    public async Task<IActionResult> Login([Bind(Prefix = InputPrefix)] LoginInput input, string? returnUrl)
    {
        ViewData["ReturnUrl"] = SafeReturn(returnUrl);
        if (ModelState.IsValid)
        {
            var result = await signIn.PasswordSignInAsync(input.Email.Trim(), input.Password, input.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded) return LocalRedirect(SafeReturn(returnUrl));
            ModelState.AddModelError(InputPrefix, result.IsLockedOut
                ? "Tài khoản tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau."
                : "Email hoặc mật khẩu không đúng.");
        }
        return View(input);
    }

    [HttpGet("Register")]
    public IActionResult Register(string? returnUrl)
    {
        ViewData["ReturnUrl"] = SafeReturn(returnUrl);
        return View(new RegisterInput());
    }

    [HttpPost("Register")]
    public async Task<IActionResult> Register([Bind(Prefix = InputPrefix)] RegisterInput input, string? returnUrl)
    {
        ViewData["ReturnUrl"] = SafeReturn(returnUrl);
        if (!ModelState.IsValid) return View(input);
        if (!await roles.RoleExistsAsync(AccountRoles.User))
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            ModelState.AddModelError(InputPrefix, "Chưa thể đăng ký tài khoản. Vui lòng thử lại sau.");
            return View(input);
        }
        // User and role are committed together. Public input never contains a role or user ID.
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Email = input.Email.Trim(), UserName = input.Email.Trim() };
        try
        {
            var result = await users.CreateAsync(user, input.Password);
            if (result.Succeeded) result = await users.AddToRoleAsync(user, AccountRoles.User);
            if (!result.Succeeded)
            {
                foreach (var description in result.Errors.Select(e => e.Description).Distinct())
                    ModelState.AddModelError(InputPrefix, description);
                return View(input);
            }
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" })
        {
            ModelState.AddModelError(InputPrefix, "Email này đã được đăng ký.");
            return View(input);
        }
        await signIn.SignInAsync(user, isPersistent: false);
        TempData["Message"] = "Đăng ký thành công.";
        return LocalRedirect(SafeReturn(returnUrl));
    }

    [HttpPost("Logout")]
    public async Task<IActionResult> Logout(string? returnUrl)
    {
        await signIn.SignOutAsync();
        TempData["Message"] = "Bạn đã đăng xuất.";
        return LocalRedirect(SafeReturn(returnUrl));
    }

    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet("Profile")]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        var userRoles = await users.GetRolesAsync(user);
        var orderCount = await db.Orders.AsNoTracking().CountAsync(o => o.UserId == user.Id, ct);
        var ticketCount = await db.Tickets.AsNoTracking().CountAsync(t => t.Order.UserId == user.Id, ct);
        ViewData["Email"] = user.Email;
        ViewData["Roles"] = string.Join(", ", userRoles);
        ViewData["OrderCount"] = orderCount;
        ViewData["TicketCount"] = ticketCount;
        return View();
    }

    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpPost("Profile/Password")]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword, CancellationToken ct)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return NotFound();
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        {
            TempData["ProfileError"] = "Mật khẩu mới và xác nhận mật khẩu không khớp.";
            return RedirectToAction(nameof(Profile));
        }
        var result = await users.ChangePasswordAsync(user, currentPassword ?? "", newPassword);
        if (!result.Succeeded)
        {
            TempData["ProfileError"] = string.Join(" ", result.Errors.Select(e => e.Description).Distinct());
            return RedirectToAction(nameof(Profile));
        }
        await signIn.RefreshSignInAsync(user);
        TempData["Message"] = "Đổi mật khẩu thành công.";
        return RedirectToAction(nameof(Profile));
    }
}
