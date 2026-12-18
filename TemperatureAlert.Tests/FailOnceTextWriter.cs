using System.Text;

namespace TemperatureAlert.Tests;

internal sealed class FailOnceTextWriter : TextWriter
{
    private readonly StringBuilder _content = new();
    private bool _shouldFail = true;

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(string? value)
    {
        if (_shouldFail)
        {
            _shouldFail = false;
            throw new IOException("Simulated output failure");
        }

        _content.Append(value);
    }

    public override string ToString() => _content.ToString();
}
