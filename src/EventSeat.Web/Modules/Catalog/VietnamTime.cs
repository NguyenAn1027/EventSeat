using System.Globalization;

namespace EventSeat.Web.Modules.Catalog;

public static class VietnamTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public static DateTime ToLocal(DateTime utc)
    {
        if (utc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("An explicit UTC timestamp is required.", nameof(utc));
        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }

    public static string Format(DateTime utc) => ToLocal(utc).ToString("dd/MM/yyyy · HH:mm", CultureInfo.InvariantCulture);
}
