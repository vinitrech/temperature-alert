using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class DashboardFormatTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Timestamp_AppliesNegativeBrowserUtcOffsetAndShowsLabel()
    {
        DashboardFormat.Timestamp(Timestamp, -180).Should().Be("2026-12-19 07:00:00 UTC-03:00");
        DashboardFormat.DetailedTimestamp(Timestamp, -180).Should().Be("2026-12-19 07:00:00.000 UTC-03:00");
        DashboardFormat.ShortTimestamp(Timestamp, -180).Should().Be("07:00:00");
        DashboardFormat.TimeZoneLabel(-180).Should().Be("UTC-03:00");
    }

    [Fact]
    public void Timestamp_AppliesPositiveAndHalfHourBrowserOffsets()
    {
        DashboardFormat.Timestamp(Timestamp, 330).Should().Be("2026-12-19 15:30:00 UTC+05:30");
        DashboardFormat.TimeZoneLabel(330).Should().Be("UTC+05:30");
        DashboardFormat.TimeZoneLabel(60).Should().Be("UTC+01:00");
    }

    [Fact]
    public void Timestamp_DefaultsToUtcWhenNoClientOffsetIsAvailable()
    {
        DashboardFormat.Timestamp(Timestamp).Should().Be("2026-12-19 10:00:00 UTC");
        DashboardFormat.DetailedTimestamp(Timestamp).Should().Be("2026-12-19 10:00:00.000 UTC");
        DashboardFormat.TimeZoneLabel().Should().Be("UTC");
    }

    [Fact]
    public void TimeZoneLabel_RejectsOffsetsOutsideTheValidRange()
    {
        var format = () => DashboardFormat.TimeZoneLabel(14 * 60 + 1);

        format.Should().Throw<ArgumentOutOfRangeException>();
        DashboardFormat.IsValidUtcOffset(14 * 60).Should().BeTrue();
        DashboardFormat.IsValidUtcOffset(14 * 60 + 1).Should().BeFalse();
    }
}
