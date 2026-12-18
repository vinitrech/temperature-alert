using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TemperatureAlert;

public static class TemperatureAlertFormatter
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static string Format(DateTimeOffset timestamp, TemperatureReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        var buffer = new ArrayBufferWriter<byte>(256);
        using var writer = new Utf8JsonWriter(buffer);

        writer.WriteStartObject();
        writer.WriteString("timestamp", timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture));
        writer.WriteString("type", "temperature_alert");
        writer.WriteNumber("temperatureC", reading.MillidegreesCelsius / 1000m);
        writer.WriteString("sensor", reading.SensorPath);
        writer.WriteEndObject();
        writer.Flush();

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
