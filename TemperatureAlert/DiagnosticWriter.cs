namespace TemperatureAlert;

public sealed class DiagnosticWriter(TextWriter error) : IDiagnosticWriter
{
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));

    public void WriteError(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _error.Write(message);
        _error.Write("\n");
        _error.Flush();
    }
}
