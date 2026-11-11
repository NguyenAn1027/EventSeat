using System.Net;
using System.Net.Http.Json;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Tests;

public sealed class SeatMapIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task PublicSeatMapUsesOnlyTheRequestedShowtimeInventory()
    {
        await using var db = fixture.CreateContext();
        var venueSeats = await db.Seats.Where(s => s.VenueId == DemoSeeder.VenueId)
            .ToDictionaryAsync(s => s.Label);
        var closes = DateTime.UtcNow.AddDays(1);
        var a1 = Inventory(venueSeats["A1"], 175000);
        var a4 = Inventory(venueSeats["A4"], 250000);
        var c2 = Inventory(venueSeats["C2"], 310000);
        var a1SecondShow = Inventory(venueSeats["A1"], 90000);
        var first = ShowtimeWithSeats(closes, c2, a4, a1);
        var second = ShowtimeWithSeats(closes.AddHours(1), a1SecondShow);
        var item = EventWithShowtimes(PublicationStatus.Published, first, second);
        db.Events.Add(item);
        await db.SaveChangesAsync();

        using var guest = Guest();
        var before = await DatabaseTime(db);
        using var response = await guest.GetAsync(SeatMapUrl(first.Id));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var firstMap = Assert.IsType<SeatMap>(await response.Content.ReadFromJsonAsync<SeatMap>());
        var secondMap = Assert.IsType<SeatMap>(await guest.GetFromJsonAsync<SeatMap>(SeatMapUrl(second.Id)));
        var after = await DatabaseTime(db);

        Assert.Equal(DateTimeKind.Utc, firstMap.ServerNow.Kind);
        Assert.InRange(firstMap.ServerNow, before, after);
        Assert.Equal(new[]
        {
            new SeatMapEntry(a1.Id, "A1", 1, 1, 175000, "Available"),
            new SeatMapEntry(a4.Id, "A4", 1, 4, 250000, "Available"),
            new SeatMapEntry(c2.Id, "C2", 3, 2, 310000, "Available")
        }, firstMap.Seats.ToArray());
        Assert.Equal(new SeatMapEntry(a1SecondShow.Id, "A1", 1, 1, 90000, "Available"),
            Assert.Single(secondMap.Seats));

        var html = await guest.GetStringAsync($"/Events/Details/{item.Id}");
        Assert.Contains($"data-seat-map-url=\"{SeatMapUrl(first.Id)}\"", html);
        Assert.Contains($"data-seat-map-url=\"{SeatMapUrl(second.Id)}\"", html);
    }

    [Theory]
    [InlineData(PublicationStatus.Draft, 1)]
    [InlineData(PublicationStatus.Archived, 1)]
    [InlineData(PublicationStatus.Published, -1)]
    public async Task SeatMapReturns404ForNonPublicOrClosedShowtime(PublicationStatus status, int hoursUntilClose)
    {
        await using var db = fixture.CreateContext();
        var seat = await db.Seats.SingleAsync(s => s.VenueId == DemoSeeder.VenueId && s.Label == "A1");
        var closes = (await DatabaseTime(db)).AddHours(hoursUntilClose);
        var showtime = ShowtimeWithSeats(closes, Inventory(seat, 175000));
        var item = EventWithShowtimes(status, showtime);
        db.Events.Add(item);
        await db.SaveChangesAsync();

        using var guest = Guest();
        using var response = await guest.GetAsync(SeatMapUrl(showtime.Id));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        if (status == PublicationStatus.Published)
        {
            var html = await guest.GetStringAsync($"/Events/Details/{item.Id}");
            Assert.DoesNotContain(SeatMapUrl(showtime.Id), html);
        }
    }

    [Fact]
    public async Task SeatMapReturns404ForUnknownShowtime()
    {
        using var guest = Guest();
        using var response = await guest.GetAsync(SeatMapUrl(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private HttpClient Guest() => fixture.Factory.CreateClient(
        new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static string SeatMapUrl(Guid id) => $"/api/showtimes/{id}/seats";

    private static Task<DateTime> DatabaseTime(ApplicationDbContext db) =>
        db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync();

    private static Event EventWithShowtimes(PublicationStatus status, params Showtime[] showtimes) => new()
    {
        Id = Guid.NewGuid(), Slug = $"seat-map-{Guid.NewGuid():N}", Title = "Kiểm thử sơ đồ ghế",
        Category = "Kiểm thử", Description = "Dữ liệu kiểm thử sơ đồ ghế.", Status = status,
        Showtimes = showtimes.ToList()
    };

    private static Showtime ShowtimeWithSeats(DateTime closes, params ShowtimeSeat[] seats) => new()
    {
        Id = Guid.NewGuid(), VenueId = DemoSeeder.VenueId, SalesCloseAt = closes,
        StartsAt = closes.AddDays(1), Seats = seats.ToList()
    };

    private static ShowtimeSeat Inventory(Seat seat, decimal price) => new()
    {
        Id = Guid.NewGuid(), VenueId = seat.VenueId, SeatId = seat.Id, Label = seat.Label,
        Row = seat.Row, Column = seat.Column, Price = price
    };
}
