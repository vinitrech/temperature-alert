namespace TemperatureAlert;

public sealed class AlertStorageException(string message, Exception innerException)
    : Exception(message, innerException);
