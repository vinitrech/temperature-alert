namespace TemperatureAlert;

public interface ITemperatureReader
{
    TemperatureSnapshot? Read();
}
