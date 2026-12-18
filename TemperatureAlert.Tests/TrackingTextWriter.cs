using System.Text;

namespace TemperatureAlert.Tests;

internal sealed class TrackingTextWriter : TextWriter
{
    private readonly StringBuilder _content = new();

    public override Encoding Encoding => Encoding.UTF8;

    public int FlushCount { get; private set; }

    public override void Write(string? value) => _content.Append(value);

    public override void Flush() => FlushCount++;

    public override string ToString() => _content.ToString();
}
