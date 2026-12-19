namespace TemperatureDashboard;

public sealed record SensorReadingRecord(long Id, string Sensor, double TemperatureC);
