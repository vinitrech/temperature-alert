namespace TemperatureAlert;

public sealed record TemperatureReading(int MillidegreesCelsius, string SensorPath, string? SensorName = null);
