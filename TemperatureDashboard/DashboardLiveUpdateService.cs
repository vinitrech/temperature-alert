namespace TemperatureDashboard;

public sealed class DashboardLiveUpdateService : BackgroundService
{
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(1);

    private readonly DashboardChangeMonitor _monitor;
    private readonly TimeSpan _pollInterval;

    public DashboardLiveUpdateService(DashboardChangeMonitor monitor)
        : this(monitor, DefaultPollInterval)
    {
    }

    public DashboardLiveUpdateService(DashboardChangeMonitor monitor, TimeSpan pollInterval)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        if (pollInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(pollInterval), "Poll interval must be positive.");
        }

        _monitor = monitor;
        _pollInterval = pollInterval;
    }

    public TimeSpan PollInterval => _pollInterval;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _monitor.CheckForChanges();

        using var timer = new PeriodicTimer(_pollInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                _monitor.CheckForChanges();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
