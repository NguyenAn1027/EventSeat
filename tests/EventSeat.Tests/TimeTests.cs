using EventSeat.Web.Modules.Catalog;

namespace EventSeat.Tests;

public sealed class TimeTests
{
    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void DisplayRejectsAmbiguousTimestamp(DateTimeKind kind) =>
        Assert.Throws<ArgumentException>(() => VietnamTime.Format(new DateTime(2027, 1, 1, 12, 0, 0, kind)));

    [Theory]
    [InlineData(2027, 1, 1, 12, "01/01/2027 · 19:00")]
    [InlineData(2026, 12, 31, 20, "01/01/2027 · 03:00")]
    public void DisplayConvertsUtcToVietnamIncludingDateBoundary(int year, int month, int day, int hour, string expected) =>
        Assert.Equal(expected, VietnamTime.Format(new DateTime(year, month, day, hour, 0, 0, DateTimeKind.Utc)));
}
