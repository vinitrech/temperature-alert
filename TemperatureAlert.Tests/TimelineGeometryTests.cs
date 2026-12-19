using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class TimelineGeometryTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ScalesXByTimestampAndYInverselyByTemperature()
    {
        var session = CreateSession(
            CreateAlert(1, 0, 40),
            CreateAlert(2, 60, 60),
            CreateAlert(3, 120, 50));

        var layout = TimelineGeometry.Create(session);

        layout.MinimumScaleTemperatureC.Should().BeLessThan(40);
        layout.MaximumScaleTemperatureC.Should().BeGreaterThan(60);
        layout.Points.Should().HaveCount(3);

        var first = layout.Points[0];
        var middle = layout.Points[1];
        var last = layout.Points[2];

        first.X.Should().BeApproximately(TimelineGeometry.PlotLeft, 0.001);
        middle.X.Should().BeApproximately(
            TimelineGeometry.PlotLeft + TimelineGeometry.PlotWidth / 2,
            0.001);
        last.X.Should().BeApproximately(
            TimelineGeometry.PlotLeft + TimelineGeometry.PlotWidth,
            0.001);

        middle.Y.Should().BeLessThan(last.Y);
        last.Y.Should().BeLessThan(first.Y);
        layout.Points.Should().OnlyContain(point =>
            point.X >= TimelineGeometry.PlotLeft
            && point.X <= TimelineGeometry.PlotLeft + TimelineGeometry.PlotWidth
            && point.Y >= TimelineGeometry.PlotTop
            && point.Y <= TimelineGeometry.PlotTop + TimelineGeometry.PlotHeight);
    }

    [Fact]
    public void Create_SingleAlertIsCentered()
    {
        var session = CreateSession(CreateAlert(1, 0, 52.125));

        var point = TimelineGeometry.Create(session).Points.Single();

        point.X.Should().BeApproximately(
            TimelineGeometry.PlotLeft + TimelineGeometry.PlotWidth / 2,
            0.001);
        point.Y.Should().BeApproximately(
            TimelineGeometry.PlotTop + TimelineGeometry.PlotHeight / 2,
            0.001);
    }

    [Fact]
    public void Create_EqualTemperaturesAreCenteredVertically()
    {
        var session = CreateSession(
            CreateAlert(1, 0, 50),
            CreateAlert(2, 60, 50));

        var layout = TimelineGeometry.Create(session);

        layout.MinimumScaleTemperatureC.Should().Be(49);
        layout.MaximumScaleTemperatureC.Should().Be(51);
        layout.Points.Should().OnlyContain(point =>
            Math.Abs(point.Y - (TimelineGeometry.PlotTop + TimelineGeometry.PlotHeight / 2)) < 0.001);
    }

    [Fact]
    public void Create_BoundsNegativeAndHighTemperaturesWithinPlotArea()
    {
        var session = CreateSession(
            CreateAlert(1, 0, -20),
            CreateAlert(2, 60, 150));

        var layout = TimelineGeometry.Create(session);

        layout.MinimumScaleTemperatureC.Should().BeLessThan(-20);
        layout.MaximumScaleTemperatureC.Should().BeGreaterThan(150);
        layout.Points.Should().OnlyContain(point =>
            point.Y >= TimelineGeometry.PlotTop
            && point.Y <= TimelineGeometry.PlotTop + TimelineGeometry.PlotHeight);
    }

    private static TemperatureSession CreateSession(params AlertRecord[] alerts) =>
        TemperatureSessionBuilder.Build(alerts, TimeSpan.FromMinutes(5)).Single();

    private static AlertRecord CreateAlert(long id, int seconds, double temperatureC) =>
        new(
            id,
            BaseTime.AddSeconds(seconds),
            "temperature_alert",
            temperatureC,
            "/sys/class/hwmon/hwmon0/temp1_input");
}
