using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TemperatureAlert;

public static class TemperatureAlertFormatter
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture);

    public static string Format(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var buffer = new ArrayBufferWriter<byte>(256);
        using var writer = new Utf8JsonWriter(buffer);

        writer.WriteStartObject();
        writer.WriteString("timestamp", FormatTimestamp(timestamp));
        writer.WriteString("type", "temperature_alert");
        writer.WriteNumber("temperatureC", snapshot.Highest.MillidegreesCelsius / 1000m);
        writer.WriteString("sensor", snapshot.Highest.SensorPath);
        writer.WriteString("name", snapshot.Highest.SensorName);
        writer.WriteStartArray("sensors");
        foreach (var reading in snapshot.Readings)
        {
            writer.WriteStartObject();
            writer.WriteString("sensor", reading.SensorPath);
            writer.WriteString("name", reading.SensorName);
            writer.WriteNumber("temperatureC", reading.MillidegreesCelsius / 1000m);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
