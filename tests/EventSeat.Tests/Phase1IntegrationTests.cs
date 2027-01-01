using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventSeat.Tests;

public sealed class Phase1IntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string Login = "/Identity/Account/Login";
    private const string Register = "/Identity/Account/Register";
    private const string Logout = "/Identity/Account/Logout";
    private const string Admin = "/admin/events";
    private const string AdminEmail = "phase1-admin@example.invalid";
    private static readonly string TestPassword = $"Fixture!1{Guid.NewGuid():N}";
    private const string ValidSeats = """[{"label":"A1","row":1,"column":1,"price":175000},{"label":"A2","row":1,"column":2,"price":250000}]""";

    [Theory]
    [InlineData("ĐÊM NHẠC")]
    [InlineData("đêm nhạc")]
    [InlineData("đe\u0302m nha\u0323c")]
    public async Task SearchMatchesVietnameseCase(string keyword)
    {
        await using var db = fixture.CreateContext();
        var results = await new CatalogService(db).SearchAsync(keyword, "Âm nhạc", 1, default);
        Assert.Equal(DemoSeeder.MusicId, Assert.Single(results.Items).Id);
    }

    [Fact]
    public async Task SearchMatchesAStoredDecomposedTitle()
    {
        await using var db = fixture.CreateContext();
        var fields = EventFields();
        var item = new Event
        {
            Id = Guid.NewGuid(), Title = ("Đêm nhạc " + fields["Title"]).Normalize(System.Text.NormalizationForm.FormD),
            Slug = fields["Slug"], Category = fields["Category"], Description = fields["Description"],
            Status = PublicationStatus.Published
        };
        db.Events.Add(item);
        await db.SaveChangesAsync();

        var results = await new CatalogService(db).SearchAsync("ĐÊM NHẠC", item.Category, 1, default);
        Assert.Equal(item.Id, Assert.Single(results.Items).Id);
    }

    [Fact]
    public async Task SearchTreatsQuotesAndMarkupAsText()
    {
        await using var db = fixture.CreateContext();
        var fields = EventFields();
        const string title = "QA O'Brien <em>Phase 4</em>";
        var item = new Event
        {
            Id = Guid.NewGuid(), Title = title, Slug = fields["Slug"], Category = fields["Category"],
            Description = fields["Description"], Status = PublicationStatus.Published
        };
        var decoy = new Event
        {
            Id = Guid.NewGuid(), Title = "QA Phase 4", Slug = fields["Slug"] + "-decoy", Category = item.Category,
            Description = fields["Description"], Status = PublicationStatus.Published
        };
        db.Events.AddRange(item, decoy);
        await db.SaveChangesAsync();

        using var guest = NewClient();
        var query = Uri.EscapeDataString("O'Brien <em>");
        var category = Uri.EscapeDataString(item.Category);
        var html = await guest.GetStringAsync($"/Events/Search?q={query}&category={category}");
        Assert.Contains($"/Events/Details/{item.Id:D}", html);
        Assert.DoesNotContain($"/Events/Details/{decoy.Id:D}", html);
        Assert.Contains(title, WebUtility.HtmlDecode(html));
        Assert.Contains("&lt;em&gt;Phase 4&lt;/em&gt;", html);
        Assert.DoesNotContain("<em>Phase 4</em>", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicCatalogOmitsClosedShowtimesAndTheirPrices(bool hasOpenShowtime)
    {
        await using var db = fixture.CreateContext();
        var seat = await db.Seats.FirstAsync(s => s.VenueId == DemoSeeder.VenueId);
        var today = DateTime.UtcNow.Date;
        var closedStarts = today.AddDays(1);
        var openStarts = today.AddDays(3);
        var fields = EventFields();
        var item = new Event
        {
            Id = Guid.NewGuid(), Title = fields["Title"], Slug = fields["Slug"],
            Category = fields["Category"], Description = fields["Description"],
            Status = PublicationStatus.Published,
            Showtimes = [MakeShowtime(closedStarts, today.AddDays(-1), 123000)]
        };
        if (hasOpenShowtime) item.Showtimes.Add(MakeShowtime(openStarts, today.AddDays(2), 279000));
        db.Events.Add(item);
        await db.SaveChangesAsync();

        using var guest = NewClient();
        var query = Uri.EscapeDataString(item.Title);
        foreach (var path in new[] { $"/Events?q={query}", $"/Events/Search?q={query}", $"/Events/Details/{item.Id}" })
        {
            var html = await Page(guest, path);
            Assert.Contains(item.Title, html);
            Assert.DoesNotContain(VietnamTime.Format(closedStarts), html);
            Assert.DoesNotContain("123.000", html);
            if (hasOpenShowtime)
            {
                Assert.Contains(VietnamTime.Format(openStarts), html);
                Assert.Contains("279.000", html);
            }
            else
            {
                Assert.Contains("Hiện không có suất còn mở bán.", html);
                Assert.DoesNotContain("class=\"showtime\"", html);
            }
        }

        Showtime MakeShowtime(DateTime starts, DateTime closes, decimal price) => new()
        {
            Id = Guid.NewGuid(), VenueId = seat.VenueId, StartsAt = starts, SalesCloseAt = closes,
            Seats = [new ShowtimeSeat
            {
                Id = Guid.NewGuid(), VenueId = seat.VenueId, SeatId = seat.Id,
                Label = seat.Label, Row = seat.Row, Column = seat.Column, Price = price
            }]
        };
    }

    [Fact]
    public async Task AdminRequiresRoleOnPagesAndMutations()
    {
        using var guest = NewClient();
        using var challenge = await guest.GetAsync(Admin);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal(Login, challenge.Headers.Location!.AbsolutePath);
        Assert.Contains("ReturnUrl=%2Fadmin%2Fevents", challenge.Headers.Location.Query, StringComparison.OrdinalIgnoreCase);
        using var guestPost = await Post(guest, $"{Admin}/create", []);
        Assert.Equal(HttpStatusCode.Redirect, guestPost.StatusCode);

        using var user = NewClient();
        var email = await RegisterUser(user, "/", fields => fields["Role"] = AccountRoles.Admin);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var account = await manager.FindByEmailAsync(email);
            Assert.NotNull(account);
            Assert.Equal(new[] { AccountRoles.User }, await manager.GetRolesAsync(account));
        }
        var signedIn = await Page(user, "/Events");
        Assert.DoesNotContain("Quản trị sự kiện", signedIn);
        Assert.Contains(Logout, signedIn);
        using var deniedGet = await user.GetAsync(Admin);
        Assert.Equal(HttpStatusCode.Forbidden, deniedGet.StatusCode);
        using var deniedPost = await Post(user, $"{Admin}/{DemoSeeder.DraftId}/publish", [], Token(signedIn));
        Assert.Equal(HttpStatusCode.Forbidden, deniedPost.StatusCode);
        using var deniedShow = await Post(user, $"{Admin}/{DemoSeeder.DraftId}/showtimes/save", [], Token(signedIn));
        Assert.Equal(HttpStatusCode.Forbidden, deniedShow.StatusCode);

        using var admin = await SignInAdmin();
        Assert.Contains("Quản trị sự kiện", await Page(admin, Admin));
        using var missingCsrf = await Post(admin, $"{Admin}/create", EventFields());
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.Equal(PublicationStatus.Draft, await db.Events.Where(e => e.Id == DemoSeeder.DraftId).Select(e => e.Status).SingleAsync());
    }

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

    [Fact]
    public async Task AdminCanSetSeatLimitAndInvalidLimitDoesNotOverwriteIt()
    {
        using var admin = await SignInAdmin();
        var fields = EventFields();
        var id = await CreateDraft(admin, fields);
        var path = $"{Admin}/{id}/edit";
        var form = await Page(admin, path);
        Assert.Contains("name=\"SeatLimit\"", form);
        fields["SeatLimit"] = "6";
        using var saved = await Post(admin, path, fields, Token(form));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        fields["SeatLimit"] = "5";
        using var invalid = await Post(admin, path, fields, Token(await Page(admin, path)));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.Equal(6, (await db.Events.SingleAsync(e => e.Id == id)).SeatLimit);
    }

    [Fact]
    public async Task DraftToPublishedToArchivedControlsCatalogAndStructuralEdits()
    {
        using var admin = await SignInAdmin();
        using var guest = NewClient();
        var fields = EventFields();
        var title = fields["Title"];
        var category = fields["Category"];
        var eventId = await CreateDraft(admin, fields);
        var adminPath = $"{Admin}/{eventId}";
        var publicPath = $"/Events/Details/{eventId}";
        var search = $"/Events/Search?q={Uri.EscapeDataString(title)}";
        var details = await Page(admin, adminPath);
        Assert.Contains("status-draft", details);
        Assert.DoesNotContain(category, await Page(guest, "/Events"));
        Assert.Contains("empty-state", await Page(guest, search));
        using var hidden = await guest.GetAsync(publicPath);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var premature = await Post(admin, adminPath + "/publish", [], Token(details));
        Assert.Equal(HttpStatusCode.BadRequest, premature.StatusCode);
        Assert.Contains("Cần ít nhất một suất diễn", await Html(premature));

        var showForm = await Page(admin, adminPath + "/showtimes/create");
        var showId = Guid.Parse(Hidden(showForm, "Id"));
        var (showFields, start) = ShowtimeFields(showId, ValidSeats);
        using var saved = await Post(admin, adminPath + "/showtimes/save", showFields, Token(showForm));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var db = fixture.CreateContext();
        var show = await db.Showtimes.AsNoTracking().Include(s => s.Seats).Include(s => s.Venue).SingleAsync(s => s.Id == showId);
        Assert.Equal(start, show.StartsAt);
        Assert.Equal(start.AddHours(-1), show.SalesCloseAt);
        Assert.Equal(2, show.Seats.Count);
        Assert.All(show.Seats, s => Assert.Equal(show.VenueId, s.VenueId));
        Assert.Equal(175000m, show.Seats.Min(s => s.Price));
        Assert.Equal(2, await db.Seats.CountAsync(s => s.VenueId == show.VenueId));
        Assert.Contains("empty-state", await Page(guest, search));

        details = await Page(admin, adminPath);
        using var deleteWithShow = await Post(admin, adminPath + "/delete", [], Token(details));
        Assert.Equal(HttpStatusCode.Conflict, deleteWithShow.StatusCode);
        using var published = await Post(admin, adminPath + "/publish", [], Token(details));
        Assert.Equal(HttpStatusCode.Redirect, published.StatusCode);
        var catalog = await Page(guest, "/Events");
        Assert.Contains(title, catalog);
        Assert.Contains($"value=\"{category}\"", catalog);
        var partial = await Page(guest, search + $"&category={Uri.EscapeDataString(category)}");
        Assert.Contains(title, partial);
        Assert.DoesNotContain("<html", partial);
        var publicDetail = await Page(guest, publicPath);
        Assert.Contains(VietnamTime.Format(start), publicDetail);
        Assert.Contains(show.Venue.Name, publicDetail);
        Assert.Contains("175.000", publicDetail);

        details = await Page(admin, adminPath);
        Assert.Contains("status-published", details);
        Assert.DoesNotContain("Thêm suất diễn", details);
        using var blockedForm = await admin.GetAsync(adminPath + $"/showtimes/{showId}/edit");
        Assert.Equal(HttpStatusCode.Conflict, blockedForm.StatusCode);
        showFields["SeatsJson"] = ValidSeats.Replace("175000", "1", StringComparison.Ordinal);
        using var blockedSave = await Post(admin, adminPath + "/showtimes/save", showFields, Token(details));
        Assert.Equal(HttpStatusCode.Conflict, blockedSave.StatusCode);
        using var blockedDelete = await Post(admin, adminPath + "/delete", [], Token(details));
        Assert.Equal(HttpStatusCode.Conflict, blockedDelete.StatusCode);
        Assert.Equal(175000m, await db.ShowtimeSeats.Where(s => s.ShowtimeId == showId).MinAsync(s => s.Price));

        var editForm = await Page(admin, adminPath + "/edit");
        Assert.Contains($"action=\"{adminPath}/edit\"", editForm);
        fields["Title"] += " cập nhật";
        using var edited = await Post(admin, adminPath + "/edit", fields, Token(editForm));
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        Assert.Contains(fields["Title"], await Page(guest, publicPath));
        using var archived = await Post(admin, adminPath + "/archive", [], Token(details));
        Assert.Equal(HttpStatusCode.Redirect, archived.StatusCode);
        using var removed = await guest.GetAsync(publicPath);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.Contains("empty-state", await Page(guest, search));
        using var republish = await Post(admin, adminPath + "/publish", [], Token(details));
        Assert.Equal(HttpStatusCode.Conflict, republish.StatusCode);
        Assert.Equal(2, await db.ShowtimeSeats.CountAsync(s => s.ShowtimeId == showId));
    }

    [Fact]
    public async Task DraftInventoryCanBeEditedAndRetriedWithoutReplacingRetainedIds()
    {
        using var admin = await SignInAdmin();
        var eventId = await CreateDraft(admin, EventFields());
        var adminPath = $"{Admin}/{eventId}";
        var form = await Page(admin, adminPath + "/showtimes/create");
        var showId = Guid.Parse(Hidden(form, "Id"));
        var (fields, _) = ShowtimeFields(showId, ValidSeats);
        fields["VenueId"] = DemoSeeder.VenueId.ToString();
        using var created = await Post(admin, adminPath + "/showtimes/save", fields, Token(form));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        await using var db = fixture.CreateContext();
        var retained = await db.ShowtimeSeats.AsNoTracking().SingleAsync(s => s.ShowtimeId == showId && s.Label == "A2");
        var edit = await Page(admin, adminPath + $"/showtimes/{showId}/edit");
        Assert.Contains("Cố định theo suất diễn", edit);
        Assert.Contains(fields["StartsLocal"], edit);
        fields["SeatsJson"] = """[{"label":"A2","row":1,"column":2,"price":999},{"label":"A3","row":1,"column":3,"price":500}]""";
        using var edited = await Post(admin, adminPath + "/showtimes/save", fields, Token(edit));
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        var changed = await db.ShowtimeSeats.AsNoTracking().Where(s => s.ShowtimeId == showId).OrderBy(s => s.Label).ToListAsync();
        Assert.Equal(new[] { "A2", "A3" }, changed.Select(s => s.Label));
        Assert.Equal(retained.Id, changed[0].Id);
        Assert.Equal(999m, changed[0].Price);

        using var retry = await Post(admin, adminPath + "/showtimes/save", fields, Token(edit));
        Assert.Equal(HttpStatusCode.Redirect, retry.StatusCode);
        Assert.Equal(changed.Select(s => s.Id), await db.ShowtimeSeats.Where(s => s.ShowtimeId == showId).OrderBy(s => s.Label).Select(s => s.Id).ToListAsync());

        var otherId = await CreateDraft(admin, EventFields());
        using var mismatched = await Post(admin, $"{Admin}/{otherId}/showtimes/save", fields, Token(edit));
        Assert.Equal(HttpStatusCode.NotFound, mismatched.StatusCode);
        Assert.Empty(await db.Showtimes.Where(s => s.EventId == otherId).ToListAsync());
    }

    [Theory]
    [InlineData("""[{"label":"A1","row":1,"column":1}]""", "Mỗi ghế cần")]
    [InlineData("""[{"label":"A1","row":1,"column":1,"price":"10"}]""", "Mỗi ghế cần")]
    [InlineData("""[{"label":"A1","row":1,"column":1,"price":1,"price":10}]""", "Mỗi ghế cần")]
    [InlineData("""[{"label":"A1","row":1,"column":1,"price":10},{"label":"B1","row":1,"column":1,"price":10}]""", "Trùng mã ghế")]
    [InlineData("""[{"label":"A1","row":1,"column":1,"price":1.5}]""", "Giá phải là số nguyên")]
    [InlineData("""[{"label":"A1","row":1,"column":1,"price":10,"seatId":"30000000-0000-0000-0000-000000000101"}]""", "không thuộc địa điểm mới")]
    public async Task InvalidSeatMapsDoNotWriteShowtimeOrVenue(string json, string error)
    {
        using var admin = await SignInAdmin();
        var eventId = await CreateDraft(admin, EventFields());
        var path = $"{Admin}/{eventId}/showtimes";
        var form = await Page(admin, path + "/create");
        var id = Guid.Parse(Hidden(form, "Id"));
        var (fields, _) = ShowtimeFields(id, json);
        using var invalid = await Post(admin, path + "/save", fields, Token(form));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains(error, await Html(invalid));
        await using var db = fixture.CreateContext();
        Assert.False(await db.Showtimes.AnyAsync(s => s.Id == id));
        Assert.False(await db.Venues.AnyAsync(v => v.Name == fields["VenueName"]));
    }

    [Fact]
    public async Task ShowtimeRejectsLateSalesCloseAndIncorrectVenueGeometry()
    {
        using var admin = await SignInAdmin();
        var eventId = await CreateDraft(admin, EventFields());
        var path = $"{Admin}/{eventId}/showtimes";
        var form = await Page(admin, path + "/create");
        var id = Guid.Parse(Hidden(form, "Id"));
        var (fields, start) = ShowtimeFields(id, ValidSeats);
        fields["SalesCloseLocal"] = LocalInput(start.AddMinutes(1));
        using var late = await Post(admin, path + "/save", fields, Token(form));
        Assert.Equal(HttpStatusCode.BadRequest, late.StatusCode);
        Assert.Contains("không sau giờ bắt đầu", await Html(late));
        fields["SalesCloseLocal"] = LocalInput(start.AddHours(-1));
        fields["VenueId"] = DemoSeeder.VenueId.ToString();
        fields["SeatsJson"] = """[{"label":"A1","row":1,"column":9,"price":10}]""";
        using var geometry = await Post(admin, path + "/save", fields, Token(form));
        Assert.Equal(HttpStatusCode.BadRequest, geometry.StatusCode);
        Assert.Contains("khớp mã/tọa độ gốc", await Html(geometry));
    }

    [Fact]
    public async Task EventFormRejectsDuplicateSlugAndOnlyEmptyDraftCanBeDeleted()
    {
        using var admin = await SignInAdmin();
        var fields = EventFields();
        var id = await CreateDraft(admin, fields);
        var form = await Page(admin, Admin + "/create");
        using var duplicate = await Post(admin, Admin + "/create", fields, Token(form));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var details = $"{Admin}/{id}";
        using var deleted = await Post(admin, details + "/delete", [], Token(await Page(admin, details)));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        using var gone = await admin.GetAsync(details);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    private HttpClient NewClient() => fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static IConfiguration SeedConfig(string email) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Seed:AdminEmail"] = email, ["Seed:AdminPassword"] = TestPassword }).Build();

    private async Task<HttpClient> SignInAdmin()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await DemoSeeder.SeedAsync(scope.ServiceProvider, SeedConfig(AdminEmail));
        var client = NewClient();
        var fields = new Dictionary<string, string> { ["Input.Email"] = AdminEmail, ["Input.Password"] = TestPassword };
        using var result = await Post(client, Login, fields, Token(await Page(client, Login)));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        return client;
    }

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

    private static Dictionary<string, string> EventFields()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        return new()
        {
            ["Title"] = "Workshop Phase 1 " + suffix, ["Slug"] = "phase1-" + suffix,
            ["Category"] = "Workshop " + suffix, ["Description"] = "Sự kiện để kiểm tra luồng Phase 1."
        };
    }

    private static async Task<Guid> CreateDraft(HttpClient client, Dictionary<string, string> fields)
    {
        var form = await Page(client, Admin + "/create");
        Assert.Contains($"action=\"{Admin}/create\"", form);
        using var response = await Post(client, Admin + "/create", fields, Token(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Guid.Parse(response.Headers.Location!.OriginalString.Split('/')[^1]);
    }

    private static (Dictionary<string, string> Fields, DateTime Start) ShowtimeFields(Guid id, string json)
    {
        var start = DateTime.UtcNow.Date.AddDays(30).AddHours(3);
        return (new()
        {
            ["Id"] = id.ToString(), ["StartsLocal"] = LocalInput(start), ["SalesCloseLocal"] = LocalInput(start.AddHours(-1)),
            ["SeatsJson"] = json, ["VenueName"] = $"Phòng thử {id:N}", ["VenueAddress"] = "TP. Hồ Chí Minh"
        }, start);
    }

    private static string LocalInput(DateTime utc) => VietnamTime.ToLocal(utc).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static async Task<string> Page(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Html(response);
    }

    private static async Task<string> Html(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    internal static string Token(string html) => Hidden(html, "__RequestVerificationToken");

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
