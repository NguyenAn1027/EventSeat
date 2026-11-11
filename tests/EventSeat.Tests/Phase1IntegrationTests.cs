using System.Net;
using System.Text.RegularExpressions;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventSeat.Tests;

public sealed class Phase1IntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string Login = "/Identity/Account/Login";
    private const string Register = "/Identity/Account/Register";
    private const string Logout = "/Identity/Account/Logout";
    private const string AdminEmail = "phase1-admin@example.invalid";
    private const string TestPassword = "Phase1-Test!347";

    [Fact]
    public async Task AdminPolicyAcceptsOnlyAdminPrincipals()
    {
        using var client = NewClient();
        var email = await RegisterUser(client, "/");
        using var scope = fixture.Factory.Services.CreateScope();
        await DemoSeeder.SeedAsync(scope.ServiceProvider, SeedConfig(AdminEmail));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<IdentityUser>>();
        var policy = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var guest = new System.Security.Claims.ClaimsPrincipal();
        var user = await signIn.CreateUserPrincipalAsync((await users.FindByEmailAsync(email))!);
        var admin = await signIn.CreateUserPrincipalAsync((await users.FindByEmailAsync(AdminEmail))!);

        Assert.False((await policy.AuthorizeAsync(guest, AccountRoles.AdminPolicy)).Succeeded);
        Assert.False((await policy.AuthorizeAsync(user, AccountRoles.AdminPolicy)).Succeeded);
        Assert.True((await policy.AuthorizeAsync(admin, AccountRoles.AdminPolicy)).Succeeded);
    }

    [Fact]
    public async Task AccountFormsUseVietnameseValidationAndLocalRedirects()
    {
        using var client = NewClient();
        var email = $"phase1-{Guid.NewGuid():N}@example.invalid";
        var registerPage = await Page(client, Register);
        Assert.Contains("Tạo tài khoản", registerPage);
        var fields = AccountFields(email);
        fields["Input.ConfirmPassword"] = "Different!123";
        using var mismatch = await Post(client, Register, fields, Token(registerPage));
        Assert.Equal(HttpStatusCode.OK, mismatch.StatusCode);
        Assert.Contains("Mật khẩu nhập lại không khớp", await Html(mismatch));
        fields["Input.Password"] = fields["Input.ConfirmPassword"] = "weak";
        using var weak = await Post(client, Register, fields, Token(registerPage));
        Assert.Equal(HttpStatusCode.OK, weak.StatusCode);
        Assert.Contains("Mật khẩu phải có ít nhất 10 ký tự", await Html(weak));

        fields = AccountFields(email);
        fields["returnUrl"] = "https://example.invalid/outside";
        using var valid = await Post(client, Register, fields, Token(registerPage));
        Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
        Assert.Equal("/", valid.Headers.Location!.OriginalString);
        var home = await Page(client, "/");
        Assert.Contains("Đăng ký thành công", home);
        using var logout = await Post(client, Logout, [], Token(home));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.DoesNotContain($"action=\"{Logout}\"", await Page(client, "/"));

        var loginPage = await Page(client, Login + "?returnUrl=%2FEvents");
        Assert.Contains("Đăng nhập", loginPage);
        Assert.Contains("returnUrl=%2FEvents", loginPage);
        fields = new() { ["Input.Email"] = email, ["Input.Password"] = "Wrong!1234", ["returnUrl"] = "/Events" };
        using var wrong = await Post(client, Login, fields, Token(loginPage));
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Contains("Email hoặc mật khẩu không đúng", await Html(wrong));
        fields["Input.Password"] = TestPassword;
        using var login = await Post(client, Login, fields, Token(loginPage));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/Events", login.Headers.Location!.OriginalString);
        Assert.Contains(Logout, await Page(client, "/Events"));

        using var duplicateClient = NewClient();
        using var duplicate = await Post(duplicateClient, Register, AccountFields(email), Token(await Page(duplicateClient, Register)));
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("Email này đã được đăng ký", await Html(duplicate));
    }

    [Fact]
    public async Task UnimplementedIdentityPagesAreUnavailable()
    {
        using var client = NewClient();
        foreach (var path in new[] { "Manage", "ForgotPassword", "ResetPassword", "RegisterConfirmation" })
        {
            using var response = await client.GetAsync("/Identity/Account/" + path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        using var logout = await client.GetAsync(Logout);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, logout.StatusCode);
    }

    [Fact]
    public async Task SeedDoesNotPromoteAnExistingPublicAccount()
    {
        using var user = NewClient();
        var email = await RegisterUser(user, "/");
        using var scope = fixture.Factory.Services.CreateScope();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoSeeder.SeedAsync(scope.ServiceProvider, SeedConfig(email)));
        Assert.Contains("non-admin", error.Message);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.False(await users.IsInRoleAsync((await users.FindByEmailAsync(email))!, AccountRoles.Admin));
    }

    private HttpClient NewClient() => fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static IConfiguration SeedConfig(string email) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Seed:AdminEmail"] = email, ["Seed:AdminPassword"] = TestPassword }).Build();

    private static async Task<string> RegisterUser(HttpClient client, string returnUrl, Action<Dictionary<string, string>>? customize = null)
    {
        var email = $"phase1-{Guid.NewGuid():N}@example.invalid";
        var fields = AccountFields(email);
        fields["returnUrl"] = returnUrl;
        customize?.Invoke(fields);
        using var response = await Post(client, Register, fields, Token(await Page(client, Register)));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return email;
    }

    private static Dictionary<string, string> AccountFields(string email) => new()
    {
        ["Input.Email"] = email, ["Input.Password"] = TestPassword, ["Input.ConfirmPassword"] = TestPassword
    };

    private static async Task<string> Page(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Html(response);
    }

    private static async Task<string> Html(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static string Token(string html) => Hidden(html, "__RequestVerificationToken");

    private static string Hidden(string html, string name)
    {
        var match = Regex.Match(html, $"""<input\b(?=[^>]*\bname="{Regex.Escape(name)}")(?=[^>]*\bvalue="([^"]*)")[^>]*>""");
        Assert.True(match.Success, $"Missing input {name}");
        return match.Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string path, Dictionary<string, string> fields, string? token = null)
    {
        var data = new Dictionary<string, string>(fields);
        if (token is not null) data["__RequestVerificationToken"] = token;
        using var form = new FormUrlEncodedContent(data);
        return await client.PostAsync(path, form);
    }
}
