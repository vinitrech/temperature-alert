using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class DashboardHostTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Host_ServesDashboardWithSessionsAndTimeline()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "data", "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            var snapshot = new TemperatureSnapshot(
                [new TemperatureReading(52125, "/sys/class/hwmon/hwmon0/temp1_input")]);
            store.Save(BaseTime, snapshot);
            store.Save(BaseTime.AddMinutes(1), snapshot);
        }

        var port = FindFreePort();
        using var process = StartDashboard(
            databasePath: databasePath,
            port: port,
            environment: new Dictionary<string, string?>
            {
                [DashboardConfiguration.SessionGapVariable] = "300"
            });

        try
        {
            var html = await GetPageWhenReady(process, port).WaitAsync(TimeSpan.FromSeconds(20));

            html.Should().Contain("Temperature Dashboard");
            html.Should().Contain("Sessions");
            html.Should().Contain("#1");
            html.Should().Contain("timeline-point");
            html.Should().Contain("Click a point on the timeline");
            html.Should().Contain("dashboard-client.js");
            html.Should().Contain("live-indicator");
            html.Should().Contain("Live");

            using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            var css = await client.GetAsync("/app.css");
            css.StatusCode.Should().Be(HttpStatusCode.OK);
            (await css.Content.ReadAsStringAsync()).Should().Contain(".timeline-chart");

            var clientScript = await client.GetAsync("/dashboard-client.js");
            clientScript.StatusCode.Should().Be(HttpStatusCode.OK);
            (await clientScript.Content.ReadAsStringAsync()).Should().Contain("getUtcOffsetMinutes");
        }
        finally
        {
            await StopDashboard(process);
        }
    }

    [Fact]
    public async Task Host_MissingDatabaseShowsMessageAndCreatesNoFile()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "missing", "alerts.db");
        var port = FindFreePort();
        using var process = StartDashboard(databasePath: databasePath, port: port);

        try
        {
            var html = await GetPageWhenReady(process, port).WaitAsync(TimeSpan.FromSeconds(20));

            html.Should().Contain("Database not found at");
            html.Should().Contain("TEMPERATURE_ALERT_DB_PATH");
            File.Exists(databasePath).Should().BeFalse();
            Directory.Exists(Path.GetDirectoryName(databasePath)).Should().BeFalse();
        }
        finally
        {
            await StopDashboard(process);
        }
    }

    [Fact]
    public async Task Host_InvalidSessionGapExitsNonZeroWithStderrError()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using var process = StartDashboard(
            databasePath: databasePath,
            port: FindFreePort(),
            environment: new Dictionary<string, string?>
            {
                [DashboardConfiguration.SessionGapVariable] = "0"
            });

        try
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));

            process.ExitCode.Should().NotBe(0);
            (await output).Should().BeEmpty();
            (await error).Should()
                .Contain(DashboardConfiguration.SessionGapVariable)
                .And.Contain("'0'");
        }
        finally
        {
            await StopDashboard(process);
        }
    }

    private static Process StartDashboard(
        string databasePath,
        int port,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "TemperatureDashboard"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.Environment.Remove(AlertConfiguration.DatabasePathVariable);
        startInfo.Environment.Remove(DashboardConfiguration.SessionGapVariable);
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
        startInfo.Environment[AlertConfiguration.DatabasePathVariable] = databasePath;

        if (environment is not null)
        {
            foreach (var pair in environment)
            {
                if (pair.Value is null)
                {
                    startInfo.Environment.Remove(pair.Key);
                }
                else
                {
                    startInfo.Environment[pair.Key] = pair.Value;
                }
            }
        }

        return Process.Start(startInfo)!;
    }

    private static async Task<string> GetPageWhenReady(Process process, int port)
    {
        using var client = new HttpClient
        {
            BaseAddress = new Uri($"http://127.0.0.1:{port}"),
            Timeout = TimeSpan.FromSeconds(2)
        };

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException(
                    $"Dashboard exited early with code {process.ExitCode}: {await process.StandardError.ReadToEndAsync()}");
            }

            try
            {
                using var response = await client.GetAsync("/");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsStringAsync();
                }
            }
            catch (HttpRequestException)
            {
                // The server is still starting.
            }
            catch (TaskCanceledException)
            {
                // Retry until the deadline while Kestrel starts.
            }

            await Task.Delay(100);
        }

        throw new InvalidOperationException("Timed out waiting for the dashboard to respond.");
    }

    private static async Task StopDashboard(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
