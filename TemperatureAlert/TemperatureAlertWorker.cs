namespace TemperatureAlert;

public sealed class TemperatureAlertWorker(
    AlertOptions options,
    ITemperatureReader reader,
    IAlertWriter alertWriter,
    IDiagnosticWriter diagnosticWriter,
    TimeProvider timeProvider)
{
    private readonly AlertOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly ITemperatureReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IAlertWriter _alertWriter = alertWriter ?? throw new ArgumentNullException(nameof(alertWriter));
    private readonly IDiagnosticWriter _diagnosticWriter = diagnosticWriter ?? throw new ArgumentNullException(nameof(diagnosticWriter));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.Interval, _timeProvider);

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var reading = _reader.Read();
        if (reading is null)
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
                if (reading is null)
                {
                    _diagnosticWriter.WriteError(NoSensorsMessage);
                }
                else
                {
                    EmitAlert(reading, cancellationToken);
                }

                if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    return;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                reading = _reader.Read();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation is the normal SIGTERM and Ctrl+C shutdown path.
        }
    }

    private void EmitAlert(TemperatureReading reading, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var json = TemperatureAlertFormatter.Format(_timeProvider.GetUtcNow(), reading);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        try
        {
            _alertWriter.WriteAlert(json);
        }
        catch (Exception exception)
        {
            _diagnosticWriter.WriteError($"Failed to write temperature alert: {exception.Message}");
        }
    }

    private string NoSensorsMessage =>
        $"No readable, valid temperature sensors found under '{_options.SysfsRoot}'.";
}
