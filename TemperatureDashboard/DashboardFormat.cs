using System.Globalization;

namespace TemperatureDashboard;

public static class DashboardFormat
{
    public const int MinimumUtcOffsetMinutes = -14 * 60;
    public const int MaximumUtcOffsetMinutes = 14 * 60;

    public static bool IsValidUtcOffset(int utcOffsetMinutes) =>
        utcOffsetMinutes >= MinimumUtcOffsetMinutes && utcOffsetMinutes <= MaximumUtcOffsetMinutes;

    public static string TimeZoneLabel(int utcOffsetMinutes = 0)
    {
        var offset = CreateUtcOffset(utcOffsetMinutes);
        if (offset == TimeSpan.Zero)
        {
            return "UTC";
        }

        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var absolute = offset.Duration();
        return $"UTC{sign}{absolute.Hours:00}:{absolute.Minutes:00}";
    }

    public static string Timestamp(DateTimeOffset timestamp, int utcOffsetMinutes = 0) =>
        FormatLocal(timestamp, utcOffsetMinutes, "yyyy-MM-dd HH:mm:ss") + " " + TimeZoneLabel(utcOffsetMinutes);

    public static string DetailedTimestamp(DateTimeOffset timestamp, int utcOffsetMinutes = 0) =>
        FormatLocal(timestamp, utcOffsetMinutes, "yyyy-MM-dd HH:mm:ss.fff") + " " + TimeZoneLabel(utcOffsetMinutes);

    public static string ShortTimestamp(DateTimeOffset timestamp, int utcOffsetMinutes = 0) =>
        FormatLocal(timestamp, utcOffsetMinutes, "HH:mm:ss");

    public static string Duration(TimeSpan duration)
    {
        if (duration.TotalDays >= 1)
        {
            return $"{(int)duration.TotalDays}d {duration:hh\\:mm\\:ss}";
        }

        return duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
    }

    public static string Temperature(double celsius) =>
        celsius.ToString("0.###", CultureInfo.InvariantCulture) + " °C";

    public static string Coordinate(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatLocal(DateTimeOffset timestamp, int utcOffsetMinutes, string format) =>
        timestamp
            .ToOffset(CreateUtcOffset(utcOffsetMinutes))
            .ToString(format, CultureInfo.InvariantCulture);

    private static TimeSpan CreateUtcOffset(int utcOffsetMinutes)
    {
        if (!IsValidUtcOffset(utcOffsetMinutes))
        {
            throw new ArgumentOutOfRangeException(
                nameof(utcOffsetMinutes),
                utcOffsetMinutes,
                $"UTC offset must be between {MinimumUtcOffsetMinutes} and {MaximumUtcOffsetMinutes} minutes.");
        }

        return TimeSpan.FromMinutes(utcOffsetMinutes);
    }
}
