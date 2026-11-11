using System.Net;
using EventSeat.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace EventSeat.Tests;

public sealed class MigrationIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string Initial = "20261110114206_InitialCatalogAndIdentity";

    [Fact]
    public async Task UpgradeBackfillsVenueWithoutLosingInventoryAndReadinessDetectsOldSchema()
    {
        await using var db = fixture.CreateContext();
        var original = await db.ShowtimeSeats.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.ShowtimeId, x.SeatId, x.Label, x.Row, x.Column, x.Price }).ToListAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Initial);
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await fixture.Factory.CreateClient().GetAsync("/health/ready")).StatusCode);
        }
        finally { await migrator.MigrateAsync(); }

        var upgraded = await db.ShowtimeSeats.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.ShowtimeId, x.SeatId, x.Label, x.Row, x.Column, x.Price }).ToListAsync();
        Assert.Equal(96, upgraded.Count);
        Assert.Equal(original, upgraded);
        Assert.All(await db.ShowtimeSeats.AsNoTracking().ToListAsync(), row =>
        {
            Assert.Equal(DemoSeeder.VenueId, row.VenueId);
            Assert.Null(row.ActiveHoldId);
        });
        Assert.Empty(await db.SeatHolds.ToListAsync());
        Assert.Equal(HttpStatusCode.OK, (await fixture.Factory.CreateClient().GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task UpgradeRejectsExistingCrossVenueDataAndRollsBack()
    {
        await using var db = fixture.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Initial);
        var foreignVenue = Guid.NewGuid();
        var seatId = await db.Seats.Select(x => x.Id).FirstAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Venues\" (\"Id\", \"Name\", \"Address\") VALUES ({foreignVenue}, 'Other venue', 'Test')");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Seats\" SET \"VenueId\" = {foreignVenue} WHERE \"Id\" = {seatId}");
        try
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
            Assert.Single(await db.Database.GetAppliedMigrationsAsync());
            await using var connection = new NpgsqlConnection(fixture.Connection);
            await connection.OpenAsync();
            await using var count = new NpgsqlCommand("SELECT count(*) FROM \"ShowtimeSeats\"", connection);
            Assert.Equal(96L, await count.ExecuteScalarAsync());
        }
        finally
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Seats\" SET \"VenueId\" = {DemoSeeder.VenueId} WHERE \"Id\" = {seatId}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Venues\" WHERE \"Id\" = {foreignVenue}");
            await migrator.MigrateAsync();
        }
    }
}
