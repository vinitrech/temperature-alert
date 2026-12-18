using System.Text.Json;

namespace TemperatureAlert.Tests;

public sealed class TemperatureAlertWorkerTests
{
    private static readonly TemperatureReading Reading = new(52125, "/sys/class/hwmon/hwmon0/temp1_input");

    [Fact]
    public async Task RunAsync_EmitsImmediatelyAndThenOnlyAfterTheConfiguredInterval()
    {
        var reader = new QueueTemperatureReader(Reading, Reading);
        await using var harness = new WorkerTestHarness(reader, intervalSeconds: 60);

        var run = harness.Start();

        harness.OutputLines.Should().ContainSingle();
        harness.Time.Advance(TimeSpan.FromSeconds(59));
        harness.OutputLines.Should().ContainSingle();

        harness.Time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => harness.OutputLines.Length == 2);

        harness.OutputLines.Should().HaveCount(2);
        run.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_EmitsOneAlertPerCustomInterval()
    {
        await using var harness = new WorkerTestHarness(
            new QueueTemperatureReader(Reading, Reading, Reading),
            intervalSeconds: 5);

        _ = harness.Start();
        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => harness.OutputLines.Length == 2);
        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => harness.OutputLines.Length == 3);

        var timestamps = harness.OutputLines
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("timestamp").GetString())
            .ToArray();
        timestamps.Should().Equal(
            "2026-12-18T13:16:00.000Z",
            "2026-12-18T13:16:05.000Z",
            "2026-12-18T13:16:10.000Z");
    }

    [Fact]
    public async Task RunAsync_DoesNotReadOrEmitWhenCancelledBeforeStartup()
    {
        var reader = new QueueTemperatureReader(Reading);
        await using var harness = new WorkerTestHarness(reader);
        harness.Shutdown.Cancel();

        await harness.Start();

        harness.OutputLines.Should().BeEmpty();
        reader.ReadCount.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_CoalescesMissedIntervalsInsteadOfBursting()
    {
        var secondReadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecondRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        var reader = new DelegateTemperatureReader(() =>
        {
            reads++;
            if (reads == 2)
            {
                secondReadStarted.SetResult();
                releaseSecondRead.Task.GetAwaiter().GetResult();
            }

            return Reading;
        });
        await using var harness = new WorkerTestHarness(reader);

        _ = harness.Start();
        var firstAdvance = Task.Run(() => harness.Time.Advance(TimeSpan.FromSeconds(5)));
        try
        {
            await secondReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
            harness.Time.Advance(TimeSpan.FromSeconds(15));
        }
        finally
        {
            releaseSecondRead.SetResult();
        }

        await firstAdvance.WaitAsync(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => harness.OutputLines.Length >= 2);
        await Task.Delay(100);

        harness.OutputLines.Should().HaveCount(2);
    }

    [Fact]
    public async Task RunAsync_LogsSensorLossAndResumesWhenAReadingReturns()
    {
        await using var harness = new WorkerTestHarness(
            new QueueTemperatureReader(Reading, null, Reading));

        _ = harness.Start();
        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => harness.Error.ToString().Contains("No readable, valid", StringComparison.Ordinal));

        harness.OutputLines.Should().ContainSingle();
        harness.Error.ToString().Should().Contain("No readable, valid temperature sensors").And.Contain("/sys");

        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => harness.OutputLines.Length == 2);
        harness.OutputLines.Should().HaveCount(2);
    }

    [Fact]
    public async Task RunAsync_LogsAlertWriteFailureAndContinuesAtTheNextInterval()
    {
        var output = new FailOnceTextWriter();
        await using var harness = new WorkerTestHarness(
            new QueueTemperatureReader(Reading, Reading),
            output: output);

        _ = harness.Start();

        harness.OutputLines.Should().BeEmpty();
        harness.Error.ToString().Should().Contain("Failed to write temperature alert")
            .And.Contain("Simulated output failure");

        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => harness.OutputLines.Length == 1);
        harness.OutputLines.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_CancellationDuringWaitExitsPromptlyWithoutFurtherAlerts()
    {
        await using var harness = new WorkerTestHarness(new QueueTemperatureReader(Reading, Reading));

        var run = harness.Start();
        harness.Shutdown.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(1));
        harness.Time.Advance(TimeSpan.FromSeconds(20));

        harness.OutputLines.Should().ContainSingle();
        harness.Error.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_CancellationDuringSensorReadPreventsTheNextAlert()
    {
        WorkerTestHarness? owner = null;
        var reads = 0;
        var reader = new DelegateTemperatureReader(() =>
        {
            reads++;
            if (reads == 2)
            {
                owner!.Shutdown.Cancel();
            }

            return Reading;
        });
        await using var harness = new WorkerTestHarness(reader);
        owner = harness;

        var run = harness.Start();
        harness.OutputLines.Should().ContainSingle();
        harness.Time.Advance(TimeSpan.FromSeconds(5));
        await run.WaitAsync(TimeSpan.FromSeconds(1));

        harness.OutputLines.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_FailsStartupClearlyWhenNoValidSensorExists()
    {
        using var shutdown = new CancellationTokenSource();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var worker = new TemperatureAlertWorker(
            new AlertOptions(5, "/missing-sys"),
            new QueueTemperatureReader((TemperatureReading?)null),
            new AlertWriter(output),
            new DiagnosticWriter(error),
            TimeProvider.System);

        var run = async () => await worker.RunAsync(shutdown.Token);

        await run.Should().ThrowAsync<StartupValidationException>()
            .WithMessage("*No readable, valid temperature sensors*'/missing-sys'*");
        output.ToString().Should().BeEmpty();
        error.ToString().Should().BeEmpty();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        condition().Should().BeTrue("the expected worker state was not reached before the timeout");
    }
}
