namespace TemperatureAlert.Tests;

internal sealed class QueueTemperatureReader(params TemperatureReading?[] readings) : ITemperatureReader
{
    private readonly Queue<TemperatureReading?> _readings = new(readings);

    public int ReadCount { get; private set; }

    public TemperatureReading? Read()
    {
        ReadCount++;
        return _readings.Count > 0 ? _readings.Dequeue() : null;
    }
}
