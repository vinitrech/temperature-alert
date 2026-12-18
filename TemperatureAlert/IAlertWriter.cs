namespace TemperatureAlert;

public interface IAlertWriter
{
    void WriteAlert(string json);
}
