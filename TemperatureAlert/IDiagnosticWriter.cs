namespace TemperatureAlert;

public interface IDiagnosticWriter
{
    void WriteError(string message);
}
