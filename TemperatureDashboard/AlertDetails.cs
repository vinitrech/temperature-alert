namespace TemperatureDashboard;

public sealed record AlertDetails(AlertRecord Alert, IReadOnlyList<SensorReadingRecord> Readings);
