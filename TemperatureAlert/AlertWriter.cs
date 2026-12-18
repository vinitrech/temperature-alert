namespace TemperatureAlert;

public sealed class AlertWriter(TextWriter output) : IAlertWriter
{
    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));

    public void WriteAlert(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        _output.Write(json);
        _output.Write("\n");
        _output.Flush();
    }
}
