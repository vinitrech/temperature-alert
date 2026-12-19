namespace TemperatureDashboard;

public sealed record AlertRecord(
    long Id,
    DateTimeOffset Timestamp,
    string Type,
    double TemperatureC,
    string Sensor,
    string? SensorName = null);
