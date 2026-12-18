using Microsoft.Extensions.Time.Testing;

namespace TemperatureAlert.Tests;

internal sealed class WorkerTestHarness : IAsyncDisposable
{
    private Task? _runningTask;

    public WorkerTestHarness(
        ITemperatureReader reader,
        int intervalSeconds = 5,
        TextWriter? output = null,
        FakeTimeProvider? timeProvider = null,
        RecordingAlertStore? store = null)
    {
        Reader = reader;
        Output = output ?? new StringWriter();
        Error = new StringWriter();
        Time = timeProvider ?? new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 13, 16, 0, TimeSpan.Zero));
        Shutdown = new CancellationTokenSource();
        Store = store ?? new RecordingAlertStore();

        Worker = new TemperatureAlertWorker(
            new AlertOptions(intervalSeconds, "/sys", "/tmp/temperature-alerts-test.db"),
            Reader,
            new AlertWriter(Output),
            Store,
            new DiagnosticWriter(Error),
            Time);
    }

    public ITemperatureReader Reader { get; }

    public TextWriter Output { get; }

    public StringWriter Error { get; }

    public FakeTimeProvider Time { get; }

    public CancellationTokenSource Shutdown { get; }

    public RecordingAlertStore Store { get; }

    public TemperatureAlertWorker Worker { get; }

    public string[] OutputLines => Output.ToString()!
        .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public Task Start()
    {
        _runningTask = Worker.RunAsync(Shutdown.Token);
        return _runningTask;
    }

    public async ValueTask DisposeAsync()
    {
        Shutdown.Cancel();
        if (_runningTask is not null)
        {
            await _runningTask.WaitAsync(TimeSpan.FromSeconds(2));
        }

        Shutdown.Dispose();
        Output.Dispose();
        Error.Dispose();
    }
}
