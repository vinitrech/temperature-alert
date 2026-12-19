using System.Globalization;
using System.Text.Json;

namespace TemperatureAlert.Tests;

public sealed class TemperatureAlertFormatterTests
{
    private static readonly DateTimeOffset FixedTimestamp = new(2026, 12, 18, 13, 16, 0, TimeSpan.Zero);

    [Fact]
    public void Format_ProducesTheExactSchemaLine()
    {
        var snapshot = Snapshot(new TemperatureReading(
            52125,
            "/sys/class/hwmon/hwmon0/temp1_input",
            "coretemp: Package id 0"));

        var json = TemperatureAlertFormatter.Format(FixedTimestamp, snapshot);

        json.Should().Be(
            "{\"timestamp\":\"2026-12-18T13:16:00.000Z\",\"type\":\"temperature_alert\",\"temperatureC\":52.125,\"sensor\":\"/sys/class/hwmon/hwmon0/temp1_input\",\"name\":\"coretemp: Package id 0\",\"sensors\":[{\"sensor\":\"/sys/class/hwmon/hwmon0/temp1_input\",\"name\":\"coretemp: Package id 0\",\"temperatureC\":52.125}]}");
    }

    [Fact]
    public void Format_ListsAllSensorsSortedByPathWhileKeepingHighestAsPrimary()
    {
        var snapshot = Snapshot(
            new TemperatureReading(42500, "/sys/class/thermal/thermal_zone0/temp", "x86_pkg_temp"),
            new TemperatureReading(52125, "/sys/class/hwmon/hwmon0/temp1_input", "coretemp: Package id 0"),
            new TemperatureReading(48000, "/sys/class/hwmon/hwmon0/temp2_input", "coretemp: Core 0"));

        using var document = FormatAndParse(FixedTimestamp, snapshot);
        var root = document.RootElement;

        root.GetProperty("temperatureC").GetDouble().Should().Be(52.125);
        root.GetProperty("sensor").GetString().Should().Be("/sys/class/hwmon/hwmon0/temp1_input");
        root.GetProperty("name").GetString().Should().Be("coretemp: Package id 0");
        root.GetProperty("sensors").EnumerateArray().Select(item => item.GetProperty("sensor").GetString())
            .Should().Equal(
                "/sys/class/hwmon/hwmon0/temp1_input",
                "/sys/class/hwmon/hwmon0/temp2_input",
                "/sys/class/thermal/thermal_zone0/temp");
        root.GetProperty("sensors").EnumerateArray().Select(item => item.GetProperty("name").GetString())
            .Should().Equal(
                "coretemp: Package id 0",
                "coretemp: Core 0",
                "x86_pkg_temp");
        root.GetProperty("sensors").EnumerateArray().Select(item => item.GetProperty("temperatureC").GetDouble())
            .Should().Equal(52.125, 48d, 42.5d);
    }

    [Theory]
    [InlineData(42000, 42d)]
    [InlineData(1, 0.001d)]
    [InlineData(0, 0d)]
    [InlineData(-5000, -5d)]
    public void Format_WritesMillidegreesAsCelsiusNumber(int millidegrees, double expected)
    {
        using var document = FormatAndParse(new TemperatureReading(millidegrees, "/sys/sensor"));

        document.RootElement.GetProperty("temperatureC").GetDouble().Should().Be(expected);
        document.RootElement.GetProperty("sensors")[0].GetProperty("temperatureC").GetDouble().Should().Be(expected);
    }

    [Fact]
    public void Format_ConvertsTimestampToUtcWithExactlyMillisecondPrecision()
    {
        var timestamp = new DateTimeOffset(2026, 12, 18, 15, 16, 0, 123, TimeSpan.FromHours(2))
            .AddTicks(4567);

        using var document = FormatAndParse(1000, "/sys/sensor", timestamp);

        document.RootElement.GetProperty("timestamp").GetString()
            .Should().Be("2026-12-18T13:16:00.123Z");
    }

    [Fact]
    public void Format_IsSingleLineWithoutBomAndUsesInvariantCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

            var json = TemperatureAlertFormatter.Format(
                FixedTimestamp,
                Snapshot(new TemperatureReading(52125, "/sys/sensor")));

            json.Should().StartWith("{");
            json.Should().NotContain("\r").And.NotContain("\n");
            json.Should().Contain("\"temperatureC\":52.125").And.Contain("\"temperatureC\":52.125}");
            json.Should().NotContain("52,125");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Format_UsesTheRequiredFieldOrderAndType()
    {
        using var document = FormatAndParse(1000, "/sys/sensor");

        document.RootElement.EnumerateObject().Select(property => property.Name)
            .Should().Equal("timestamp", "type", "temperatureC", "sensor", "name", "sensors");
        document.RootElement.GetProperty("type").GetString().Should().Be("temperature_alert");
        document.RootElement.GetProperty("sensors").EnumerateArray().Single()
            .EnumerateObject().Select(property => property.Name)
            .Should().Equal("sensor", "name", "temperatureC");
        document.RootElement.GetProperty("name").ValueKind.Should().Be(JsonValueKind.Null);
        document.RootElement.GetProperty("sensors")[0].GetProperty("name").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void Format_EscapesSensorPathsWithoutChangingTheirValue()
    {
        const string sensorPath = "/sys/class/hwmon/hwmon\"0/temp\\1_input";

        using var document = FormatAndParse(1000, sensorPath);
        var json = document.RootElement.GetRawText();

        document.RootElement.GetProperty("sensor").GetString().Should().Be(sensorPath);
        document.RootElement.GetProperty("sensors")[0].GetProperty("sensor").GetString().Should().Be(sensorPath);
        json.Should().NotContain("\n").And.NotContain("\r");
    }

    [Fact]
    public void Format_DoesNotShareStateBetweenInvocations()
    {
        var first = TemperatureAlertFormatter.Format(
            FixedTimestamp,
            Snapshot(new TemperatureReading(1000, "/sys/first")));
        var second = TemperatureAlertFormatter.Format(
            FixedTimestamp.AddSeconds(1),
            Snapshot(new TemperatureReading(2000, "/sys/second")));

        first.Should().Contain("/sys/first").And.Contain("1");
        second.Should().Contain("/sys/second").And.Contain("2026-12-18T13:16:01.000Z");
        second.Should().NotContain("/sys/first");
    }

    private static TemperatureSnapshot Snapshot(params TemperatureReading[] readings) => new(readings);

    private static JsonDocument FormatAndParse(TemperatureReading reading) =>
        FormatAndParse(FixedTimestamp, Snapshot(reading));

    private static JsonDocument FormatAndParse(
        int millidegrees,
        string sensorPath,
        DateTimeOffset? timestamp = null) =>
        FormatAndParse(
            timestamp ?? FixedTimestamp,
            Snapshot(new TemperatureReading(millidegrees, sensorPath)));

    private static JsonDocument FormatAndParse(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        var json = TemperatureAlertFormatter.Format(timestamp, snapshot);
        return JsonDocument.Parse(json);
    }
}
