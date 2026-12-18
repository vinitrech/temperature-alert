namespace TemperatureAlert;

public sealed record AlertOptions(int IntervalSeconds, string SysfsRoot, string DatabasePath)
{
    public TimeSpan Interval => TimeSpan.FromSeconds(IntervalSeconds);
}
