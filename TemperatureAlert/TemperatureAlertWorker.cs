namespace TemperatureAlert;

public sealed class TemperatureAlertWorker(
    AlertOptions options,
    ITemperatureReader reader,
    IAlertWriter alertWriter,
    IAlertStore alertStore,
    IDiagnosticWriter diagnosticWriter,
    TimeProvider timeProvider)
{
    private readonly AlertOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly ITemperatureReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IAlertWriter _alertWriter = alertWriter ?? throw new ArgumentNullException(nameof(alertWriter));
    private readonly IAlertStore _alertStore = alertStore ?? throw new ArgumentNullException(nameof(alertStore));
    private readonly IDiagnosticWriter _diagnosticWriter = diagnosticWriter ?? throw new ArgumentNullException(nameof(diagnosticWriter));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.Interval, _timeProvider);

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var snapshot = _reader.Read();
        if (snapshot is null)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new StartupValidationException(NoSensorsMessage);
            }

            return;
        }

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (snapshot is null)
                {
                    _diagnosticWriter.WriteError(NoSensorsMessage);
                }
                else
                {
                    EmitAlert(snapshot, cancellationToken);
                }

                if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    return;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                snapshot = _reader.Read();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation is the normal SIGTERM and Ctrl+C shutdown path.
        }
    }

    private void EmitAlert(TemperatureSnapshot snapshot, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var timestamp = _timeProvider.GetUtcNow();
        var json = TemperatureAlertFormatter.Format(timestamp, snapshot);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        WriteAlert(json);
        SaveAlert(timestamp, snapshot);
    }

    private void WriteAlert(string json)
    {
        try
        {
            _alertWriter.WriteAlert(json);
        }
        catch (Exception exception)
        {
            _diagnosticWriter.WriteError($"Failed to write temperature alert: {exception.Message}");
        }
    }

    private void SaveAlert(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        try
        {
            _alertStore.Save(timestamp, snapshot);
        }
        catch (Exception exception)
        {
            _diagnosticWriter.WriteError($"Failed to store temperature alert: {exception.Message}");
        }
    }

    private string NoSensorsMessage =>
        $"No readable, valid temperature sensors found under '{_options.SysfsRoot}'.";
}
