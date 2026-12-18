namespace TemperatureAlert.Tests;

public sealed class AlertWriterTests
{
    [Fact]
    public void WriteAlert_WritesOneNewlineTerminatedLineAndFlushes()
    {
        var output = new TrackingTextWriter();
        var writer = new AlertWriter(output);

        writer.WriteAlert("{\"type\":\"temperature_alert\"}");

        output.ToString().Should().Be("{\"type\":\"temperature_alert\"}\n");
        output.FlushCount.Should().Be(1);
    }

    [Fact]
    public void WriteAlert_FlushesAfterEveryAlert()
    {
        var output = new TrackingTextWriter();
        var writer = new AlertWriter(output);

        writer.WriteAlert("first");
        writer.WriteAlert("second");

        output.ToString().Should().Be("first\nsecond\n");
        output.FlushCount.Should().Be(2);
    }

    [Fact]
    public void WriteAlert_PropagatesOutputFailuresForTheWorkerToReport()
    {
        var writer = new AlertWriter(new FailOnceTextWriter());

        var write = () => writer.WriteAlert("alert");

        write.Should().Throw<IOException>().WithMessage("Simulated output failure");
    }
}
