namespace TemperatureAlert.Tests;

internal sealed class DelegateTemperatureReader(Func<TemperatureSnapshot?> read) : ITemperatureReader
{
    private readonly Func<TemperatureSnapshot?> _read = read ?? throw new ArgumentNullException(nameof(read));

    public TemperatureSnapshot? Read() => _read();
}
