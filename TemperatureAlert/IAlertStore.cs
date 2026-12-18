namespace TemperatureAlert;

public interface IAlertStore
{
    void Save(DateTimeOffset timestamp, TemperatureSnapshot snapshot);
}
