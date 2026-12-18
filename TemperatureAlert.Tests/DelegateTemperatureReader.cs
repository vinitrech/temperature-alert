namespace TemperatureAlert.Tests;

internal sealed class DelegateTemperatureReader(Func<TemperatureReading?> read) : ITemperatureReader
{
    private readonly Func<TemperatureReading?> _read = read ?? throw new ArgumentNullException(nameof(read));

    public TemperatureReading? Read() => _read();
}
