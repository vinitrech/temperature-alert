namespace TemperatureDashboard;

public sealed class DashboardDataException(string message, Exception innerException)
    : Exception(message, innerException);
