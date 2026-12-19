using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class TemperatureSessionBuilderTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Build_EmptyAlertsReturnsNoSessions()
    {
        var sessions = TemperatureSessionBuilder.Build([], TimeSpan.FromMinutes(5));

        sessions.Should().BeEmpty();
    }

    [Fact]
    public void Build_SortsAlertsByTimestampThenId()
    {
        var later = CreateAlert(id: 1, seconds: 120);
        var sameTimeHigherId = CreateAlert(id: 3, seconds: 60);
        var sameTimeLowerId = CreateAlert(id: 2, seconds: 60);
        var earliest = CreateAlert(id: 4, seconds: 0);

        var sessions = TemperatureSessionBuilder.Build(
            [later, sameTimeHigherId, sameTimeLowerId, earliest],
            TimeSpan.FromMinutes(5));

        sessions.Should().ContainSingle();
        sessions[0].Alerts.Select(alert => alert.Id).Should().Equal(4, 2, 3, 1);
    }

    [Fact]
    public void Build_GroupsAlertsWithinGapAndStartsNewSessionAboveGap()
    {
        var alerts = new[]
        {
            CreateAlert(1, 0),
            CreateAlert(2, 300),
            CreateAlert(3, 600),
            CreateAlert(4, 901),
            CreateAlert(5, 1200)
        };

        var sessions = TemperatureSessionBuilder.Build(alerts, TimeSpan.FromMinutes(5));

        sessions.Should().HaveCount(2);
        sessions[0].Number.Should().Be(1);
        sessions[0].Alerts.Select(alert => alert.Id).Should().Equal(1, 2, 3);
        sessions[1].Number.Should().Be(2);
        sessions[1].Alerts.Select(alert => alert.Id).Should().Equal(4, 5);
    }

    [Fact]
    public void Build_ComputesSessionSummaryValues()
    {
        var alerts = new[]
        {
            CreateAlert(id: 1, seconds: 0, temperatureC: 40),
            CreateAlert(id: 2, seconds: 60, temperatureC: 60),
            CreateAlert(id: 3, seconds: 120, temperatureC: 50)
        };

        var session = TemperatureSessionBuilder.Build(alerts, TimeSpan.FromMinutes(5)).Single();

        session.Number.Should().Be(1);
        session.Start.Should().Be(BaseTime);
        session.End.Should().Be(BaseTime.AddSeconds(120));
        session.Duration.Should().Be(TimeSpan.FromSeconds(120));
        session.AlertCount.Should().Be(3);
        session.MinimumTemperatureC.Should().Be(40);
        session.MaximumTemperatureC.Should().Be(60);
        session.AverageTemperatureC.Should().Be(50);
        session.HighestAlert.Id.Should().Be(2);
    }

    [Fact]
    public void Build_SingleAlertSessionHasZeroDurationAndStartEqualsEnd()
    {
        var alert = CreateAlert(id: 7, seconds: 42, temperatureC: 55);

        var session = TemperatureSessionBuilder.Build([alert], TimeSpan.FromMinutes(5)).Single();

        session.Start.Should().Be(alert.Timestamp);
        session.End.Should().Be(alert.Timestamp);
        session.Duration.Should().Be(TimeSpan.Zero);
        session.AlertCount.Should().Be(1);
    }

    [Fact]
    public void Build_NegativeGapIsRejected()
    {
        var build = () => TemperatureSessionBuilder.Build(
            [CreateAlert(1, 0)],
            TimeSpan.FromSeconds(-1));

        build.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static AlertRecord CreateAlert(
        long id,
        int seconds,
        double temperatureC = 50,
        string sensor = "/sys/class/hwmon/hwmon0/temp1_input") =>
        new(
            id,
            BaseTime.AddSeconds(seconds),
            "temperature_alert",
            temperatureC,
            sensor);
}
