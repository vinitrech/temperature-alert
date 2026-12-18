namespace TemperatureAlert;

public sealed record AlertOptions(int IntervalSeconds, string SysfsRoot)
{
    public TimeSpan Interval => TimeSpan.FromSeconds(IntervalSeconds);
}
