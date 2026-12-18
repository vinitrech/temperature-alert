using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace TemperatureAlert.Tests;

public sealed class ProgramTests
{
    [Theory]
    [InlineData(15)]
    [InlineData(2)]
    public async Task Main_EmitsAlertAndExitsCleanlyOnTerminationSignal(int signal)
    {
        using var fixture = new TemporaryDirectory();
        var sensor = fixture.CreateFile("sys/class/hwmon/hwmon0/temp1_input", "52125\n");
        using var process = StartProcess(fixture, intervalSeconds: 60);

        try
        {
            var firstLine = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            firstLine.Should().NotBeNullOrEmpty();

            using var alert = JsonDocument.Parse(firstLine);
            alert.RootElement.GetProperty("type").GetString().Should().Be("temperature_alert");
            alert.RootElement.GetProperty("temperatureC").GetDecimal().Should().Be(52.125m);
            alert.RootElement.GetProperty("sensor").GetString().Should().Be(sensor);

            SendSignal(process.Id, signal).Should().Be(0, "the termination signal should be delivered to the application");
            var remainingOutput = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));

            process.ExitCode.Should().Be(0);
            (await remainingOutput).Should().BeEmpty();
            (await error).Should().BeEmpty();
        }
        finally
        {
            await EnsureStopped(process);
        }
    }

    [Fact]
    public async Task Main_CommaDecimalCultureStillEmitsInvariantJson()
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateFile("sys/class/thermal/thermal_zone0/temp", "52125");
        using var process = StartProcess(
            fixture,
            intervalSeconds: 60,
            configure: startInfo => startInfo.Environment["LC_ALL"] = "de_DE.UTF-8");

        try
        {
            var firstLine = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            firstLine.Should().NotBeNullOrEmpty();
            firstLine.Should().Contain("\"temperatureC\":52.125").And.NotContain("52,125");

            using var alert = JsonDocument.Parse(firstLine);
            alert.RootElement.GetProperty("timestamp").GetString()
                .Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$");

            SendSignal(process.Id, 15).Should().Be(0);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            process.ExitCode.Should().Be(0);
            (await process.StandardError.ReadToEndAsync()).Should().BeEmpty();
        }
        finally
        {
            await EnsureStopped(process);
        }
    }

    [Fact]
    public async Task Main_MissingSensorsFailsBeforeWritingToStdout()
    {
        using var fixture = new TemporaryDirectory();
        var startInfo = CreateStartInfo();
        startInfo.Environment[AlertConfiguration.SysfsRootVariable] = Path.Combine(fixture.DirectoryPath, "missing");
        using var process = Process.Start(startInfo)!;

        var (exitCode, output, error) = await WaitForExit(process);

        exitCode.Should().NotBe(0);
        output.Should().BeEmpty();
        error.Should().Contain("No readable, valid temperature sensors").And.Contain("missing");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("2147483647")]
    public async Task Main_InvalidIntervalFailsBeforeWritingToStdout(string interval)
    {
        var startInfo = CreateStartInfo();
        startInfo.Environment[AlertConfiguration.IntervalVariable] = interval;
        using var process = Process.Start(startInfo)!;

        var (exitCode, output, error) = await WaitForExit(process);

        exitCode.Should().NotBe(0);
        output.Should().BeEmpty();
        error.Should().Contain(AlertConfiguration.IntervalVariable).And.Contain(interval);
    }

    private static Process StartProcess(
        TemporaryDirectory fixture,
        int intervalSeconds,
        Action<ProcessStartInfo>? configure = null)
    {
        var startInfo = CreateStartInfo();
        startInfo.Environment[AlertConfiguration.SysfsRootVariable] = Path.Combine(fixture.DirectoryPath, "sys");
        startInfo.Environment[AlertConfiguration.IntervalVariable] = intervalSeconds.ToString();
        configure?.Invoke(startInfo);
        return Process.Start(startInfo)!;
    }

    private static ProcessStartInfo CreateStartInfo()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "TemperatureAlert"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.Environment.Remove(AlertConfiguration.SysfsRootVariable);
        startInfo.Environment.Remove(AlertConfiguration.IntervalVariable);
        return startInfo;
    }

    private static async Task<(int ExitCode, string Output, string Error)> WaitForExit(Process process)
    {
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        return (process.ExitCode, await output, await error);
    }

    private static async Task EnsureStopped(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
        }
    }

    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int SendSignal(int processId, int signal);
}
