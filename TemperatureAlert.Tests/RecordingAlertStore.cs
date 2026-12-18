namespace TemperatureAlert.Tests;

internal sealed class RecordingAlertStore : IAlertStore
{
    public Exception? NextFailure { get; set; }

    public List<SavedAlert> Saved { get; } = [];

    public void Save(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        if (NextFailure is { } failure)
        {
            NextFailure = null;
            throw failure;
        }

        Saved.Add(new SavedAlert(timestamp, snapshot));
    }
}

internal sealed record SavedAlert(DateTimeOffset Timestamp, TemperatureSnapshot Snapshot);
