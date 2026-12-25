using System.Net;
using System.Security.Cryptography;
using System.Text;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Booking;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventSeat.Tests;

public sealed class MigrationIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const string Initial = "20261110114206_InitialCatalogAndIdentity";
    private const string Holds = "20261111144215_AddSeatHolds";

    [Fact]
    public async Task CheckoutUpgradePreservesExistingHoldAndEnforcesBookingConstraints()
    {
        await using var db = fixture.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Holds);
        var now = await db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync();
        var user = new IdentityUser("checkout-upgrade");
        var show = await db.Showtimes.Include(s => s.Seats).FirstAsync(s => s.Event.Status == PublicationStatus.Published);
        show.StartsAt = now.AddHours(2);
        show.SalesCloseAt = now.AddHours(1);
        var seat = show.Seats[0];
        var outsideHold = show.Seats[1];
        var hold = new SeatHold
        {
            Id = Guid.NewGuid(), UserId = user.Id, ShowtimeId = show.Id,
            CreatedAt = now, ExpiresAt = now.AddMinutes(5),
            Items = [new HoldItem { ShowtimeId = show.Id, ShowtimeSeatId = seat.Id, PriceSnapshot = seat.Price }]
        };
        seat.ActiveHold = hold;
        var key = Guid.NewGuid();
        db.Users.Add(user);
        db.SeatHolds.Add(hold);
        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            UserId = user.Id, Operation = "CreateHold", Key = key, ResultId = hold.Id,
            RequestHash = SHA256.HashData(Encoding.UTF8.GetBytes($"CreateHold:{show.Id:D}:{seat.Id:D}"))
        });
        await db.SaveChangesAsync();
        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(hold.Id, (await db.ShowtimeSeats.FindAsync(seat.Id))!.ActiveHoldId);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var holds = scope.ServiceProvider.GetRequiredService<HoldService>();
        var replay = await holds.CreateAsync(user.Id, key, show.Id, [seat.Id], default);
        Assert.Equal(hold.Id, replay.HoldId);
        Assert.Equal(hold.ExpiresAt, replay.ExpiresAt);
        Assert.Equal(seat.Price, replay.Total);
        var confirm = scope.ServiceProvider.GetRequiredService<ConfirmService>();
        var receipt = (await confirm.ConfirmAsync(user.Id, hold.Id, key, default)).Receipt;
        Assert.Equal(seat.Price, receipt.Total);

        var duplicateOrder = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Orders" ("Id", "HoldId", "UserId", "Total", "ConfirmedAt", "Status")
            VALUES ({Guid.NewGuid()}, {hold.Id}, {user.Id}, {receipt.Total}, {receipt.ConfirmedAt}, 'Confirmed')
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateOrder.SqlState);
        var duplicateTicket = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Tickets" ("Id", "OrderId", "HoldId", "ShowtimeSeatId")
            VALUES ({Guid.NewGuid()}, {receipt.OrderId}, {hold.Id}, {seat.Id})
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicateTicket.SqlState);
        var outsideGroup = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Tickets" ("Id", "OrderId", "HoldId", "ShowtimeSeatId")
            VALUES ({Guid.NewGuid()}, {receipt.OrderId}, {hold.Id}, {outsideHold.Id})
            """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, outsideGroup.SqlState);
    }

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
        Assert.Equal(360, upgraded.Count);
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
            Assert.Equal(360L, await count.ExecuteScalarAsync());
        }
        finally
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Seats\" SET \"VenueId\" = {DemoSeeder.VenueId} WHERE \"Id\" = {seatId}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Venues\" WHERE \"Id\" = {foreignVenue}");
            await migrator.MigrateAsync();
        }
    }
}
