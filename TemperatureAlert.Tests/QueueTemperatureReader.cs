namespace TemperatureAlert.Tests;

internal sealed class QueueTemperatureReader(params TemperatureSnapshot?[] readings) : ITemperatureReader
{
    private readonly Queue<TemperatureSnapshot?> _readings = new(readings);

    public int ReadCount { get; private set; }

    public TemperatureSnapshot? Read()
    {
        ReadCount++;
        return _readings.Count > 0 ? _readings.Dequeue() : null;
    }
}
