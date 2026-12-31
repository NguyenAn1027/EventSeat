using System.Net;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventSeat.Tests;

// Always PostgreSQL. A missing connection fails explicitly instead of silently skipping.
public class DatabaseFixture : IAsyncLifetime
{
    protected virtual bool SeedDemo => true;

    public ApplicationDbContext CreateContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        // Identity's store options participate in its EF model (e.g. key lengths).
        // Reuse the app services rather than constructing a different bare model.
        .UseApplicationServiceProvider(Factory.Services)
        .UseNpgsql(Connection, p => p.SetPostgresVersion(17, 0)).Options);
    public string Connection { get; }
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    private readonly string adminConnection;
    private readonly string database = "eventseat_test_" + Guid.NewGuid().ToString("N");

    public DatabaseFixture()
    {
        adminConnection = Environment.GetEnvironmentVariable("EVENTSEAT_TEST_ADMIN_CONNECTION")
            ?? throw new InvalidOperationException("Set EVENTSEAT_TEST_ADMIN_CONNECTION to an isolated PostgreSQL server with CREATEDB permission. Never use production.");
        var b = new NpgsqlConnectionStringBuilder(adminConnection) { Database = database };
        Connection = b.ConnectionString;
    }
    public async Task InitializeAsync()
    {
        await using (var conn = new NpgsqlConnection(adminConnection))
        {
            await conn.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", conn);
            await command.ExecuteNonQueryAsync();
        }
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            { ["ConnectionStrings:DefaultConnection"] = Connection }));
            b.ConfigureServices(services =>
            {
                // Replace the runtime DB options as Program may have read configuration earlier.
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
                if (descriptor is not null) services.Remove(descriptor);
                services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(Connection, p => p.SetPostgresVersion(17, 0)));
            });
        });
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        if (SeedDemo) await DemoSeeder.SeedAsync(scope.ServiceProvider, new ConfigurationBuilder().Build());
    }
    public async Task DisposeAsync()
    {
        if (Factory is not null) await Factory.DisposeAsync();
        using (var pooled = new NpgsqlConnection(Connection)) NpgsqlConnection.ClearPool(pooled);
        await using var conn = new NpgsqlConnection(adminConnection);
        await conn.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", conn);
        await command.ExecuteNonQueryAsync();
    }
}

public sealed class CatalogIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatabaseRejectsSeatFromAnotherVenue(bool useSeatVenue)
    {
        await using var db = fixture.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync();
        var venue = new Venue { Id = Guid.NewGuid(), Name = "Other venue", Address = "Test" };
        var seat = new Seat { Id = Guid.NewGuid(), Venue = venue, Label = "Z1", Row = 1, Column = 1 };
        db.Seats.Add(seat);
        await db.SaveChangesAsync();
        db.ShowtimeSeats.Add(new ShowtimeSeat
        {
            Id = Guid.NewGuid(), VenueId = useSeatVenue ? venue.Id : DemoSeeder.VenueId,
            ShowtimeId = await db.Showtimes.Select(x => x.Id).FirstAsync(),
            SeatId = seat.Id, Label = "Z1", Row = 99, Column = 1, Price = 100000
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("Seed:AdminEmail", "admin@example.test")]
    [InlineData("Seed:AdminPassword", "Test-only-password1!")]
    public async Task IncompleteAdminSeedFailsClearly(string key, string value)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [key] = value }).Build();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoSeeder.SeedAsync(scope.ServiceProvider, config));
        Assert.Contains("both", error.Message);
    }

    [Fact]
    public void ModelMatchesMigrationSnapshot()
    {
        using var db = fixture.CreateContext();
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task SearchReturnsPublishedAndFilters()
    {
        await using var db = fixture.CreateContext();
        var service = new CatalogService(db);
        var all = await service.SearchAsync(null, null, 1, default);
        Assert.Equal(5, all.Items.Count);
        Assert.DoesNotContain(all.Items, e => e.Id == DemoSeeder.DraftId);
        var filtered = await service.SearchAsync("Công nghệ", "Công nghệ", 1, default);
        Assert.Equal(DemoSeeder.TechId, Assert.Single(filtered.Items).Id);
        Assert.Empty((await service.SearchAsync("not-found-123", null, 1, default)).Items);
    }

    [Fact]
    public async Task DetailRejectsDraftAndUnknown()
    {
        var client = fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Events/Details/{DemoSeeder.DraftId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Events/Details/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Events/Details/{DemoSeeder.MusicId}")).StatusCode);
    }

    [Theory]
    [InlineData("/Events?page=0")]
    [InlineData("/Events/Search?page=10001")]
    public async Task InvalidPaginationReturnsBadRequest(string url) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Factory.CreateClient().GetAsync(url)).StatusCode);

    [Fact]
    public async Task DemoScheduleUsesVietnamEveningsAndPreservesExistingTimes()
    {
        await using var db = fixture.CreateContext();
        var before = await db.Showtimes.AsNoTracking().Where(s => s.Event.Status == PublicationStatus.Published)
            .OrderBy(s => s.StartsAt).ToListAsync();
        var today = VietnamTime.ToLocal(DateTime.UtcNow).Date;
        int[] offsets = [7, 14, 21, 30, 45];
        Assert.Equal(offsets.Length, before.Count);
        for (var i = 0; i < before.Count; i++)
        {
            var local = VietnamTime.ToLocal(before[i].StartsAt);
            Assert.Equal(19, local.Hour);
            Assert.InRange((local.Date - today).Days, offsets[i] - 1, offsets[i]);
            Assert.Equal(before[i].StartsAt.AddMinutes(-30), before[i].SalesCloseAt);
        }
        using var scope = fixture.Factory.Services.CreateScope();
        await DemoSeeder.SeedAsync(scope.ServiceProvider, new ConfigurationBuilder().Build());
        Assert.Equal(before.Select(s => s.StartsAt), await db.Showtimes.Where(s => s.Event.Status == PublicationStatus.Published)
            .OrderBy(s => s.StartsAt).Select(s => s.StartsAt).ToArrayAsync());
    }

    [Fact]
    public async Task SeedCanRunTwiceWithoutDuplicates()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await DemoSeeder.SeedAsync(scope.ServiceProvider, new ConfigurationBuilder().Build());
        await DemoSeeder.SeedAsync(scope.ServiceProvider, new ConfigurationBuilder().Build());
        await using var db = fixture.CreateContext();
        Assert.Equal(6, await db.Events.CountAsync());
        Assert.Equal(60, await db.Seats.CountAsync());
        Assert.Equal(360, await db.ShowtimeSeats.CountAsync());
        Assert.Equal(2, await db.Roles.CountAsync());
    }

    [Fact]
    public async Task DatabaseRejectsDuplicateSeatInShowtime()
    {
        await using var db = fixture.CreateContext();
        var item = await db.ShowtimeSeats.AsNoTracking().FirstAsync();
        item.Id = Guid.NewGuid();
        db.ShowtimeSeats.Add(item);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task DatabaseRejectsNegativePrice()
    {
        await using var db = fixture.CreateContext();
        var item = await db.ShowtimeSeats.FirstAsync();
        item.Price = -1;
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task LogoutWithoutAntiforgeryIsRejected()
    {
        var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/Identity/Account/Logout", new FormUrlEncodedContent([]))).StatusCode);
    }

    [Fact]
    public async Task HomeSearchAndReadinessWork()
    {
        var client = fixture.Factory.CreateClient();
        foreach (var url in new[] { "/", "/Events", "/Events/Search", "/health/ready", "/Identity/Account/Login" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }
}
