namespace TemperatureAlert;

public interface ITemperatureReader
{
    TemperatureReading? Read();
}
