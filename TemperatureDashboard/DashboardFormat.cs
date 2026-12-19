using System.Globalization;

namespace TemperatureDashboard;

public static class DashboardFormat
{
    public static string Timestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";

    public static string DetailedTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " UTC";

    public static string ShortTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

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
}
