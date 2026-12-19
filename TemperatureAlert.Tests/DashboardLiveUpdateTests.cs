using Microsoft.Data.Sqlite;
using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class DashboardLiveUpdateTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CheckForChanges_MissingDatabaseBaselineRaisesNoEventAndCreatesNoFiles()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "missing", "alerts.db");
        var monitor = new DashboardChangeMonitor(databasePath);
        var changes = 0;
        monitor.Changed += () => changes++;

        var changed = monitor.CheckForChanges();

        changed.Should().BeFalse();
        changes.Should().Be(0);
        File.Exists(databasePath).Should().BeFalse();
        Directory.Exists(Path.GetDirectoryName(databasePath)).Should().BeFalse();
    }

    [Fact]
    public void CheckForChanges_NewAlertRaisesEventOnlyOnce()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        var monitor = new DashboardChangeMonitor(databasePath);
        var changes = 0;
        monitor.Changed += () => changes++;
        monitor.CheckForChanges().Should().BeFalse();

        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime.AddMinutes(1), Snapshot(55));
        }

        monitor.CheckForChanges().Should().BeTrue();
        monitor.CheckForChanges().Should().BeFalse();
        changes.Should().Be(1);
    }

    [Fact]
    public void CheckForChanges_NewReadingForExistingAlertRaisesEvent()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        var monitor = new DashboardChangeMonitor(databasePath);
        monitor.CheckForChanges().Should().BeFalse();

        using (var connection = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO temperature_readings (alert_id, sensor, sensor_name, temperature_c)
                VALUES (1, '/sensor/extra', 'Extra', 42.0);
                """;
            command.ExecuteNonQuery();
        }

        monitor.CheckForChanges().Should().BeTrue();
    }

    [Fact]
    public void CheckForChanges_DatabaseCreatedLaterRaisesEvent()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        var monitor = new DashboardChangeMonitor(databasePath);
        var changes = 0;
        monitor.Changed += () => changes++;
        monitor.CheckForChanges().Should().BeFalse();

        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        monitor.CheckForChanges().Should().BeTrue();
        changes.Should().Be(1);
    }

    [Fact]
    public void CheckForChanges_DatabaseDeletedRaisesEvent()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        var monitor = new DashboardChangeMonitor(databasePath);
        monitor.CheckForChanges().Should().BeFalse();

        File.Delete(databasePath);

        monitor.CheckForChanges().Should().BeTrue();
    }

    [Fact]
    public void CheckForChanges_DatabaseWithMissingTablesBecomingValidRaisesEvent()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var connection = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE unrelated (id INTEGER);";
            command.ExecuteNonQuery();
        }

        var monitor = new DashboardChangeMonitor(databasePath);
        monitor.CheckForChanges().Should().BeFalse();

        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        monitor.CheckForChanges().Should().BeTrue();
    }

    [Fact]
    public void CheckForChanges_LeavesDatabaseContentsAndSchemaUnchanged()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        var before = File.ReadAllBytes(databasePath);
        var monitor = new DashboardChangeMonitor(databasePath);
        monitor.CheckForChanges();
        monitor.CheckForChanges();

        File.ReadAllBytes(databasePath).Should().Equal(before);
        Directory.GetFiles(fixture.DirectoryPath).Should().Equal(databasePath);
    }

    [Fact]
    public async Task LiveUpdateService_PollsAndRaisesEventForNewAlert()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(BaseTime, Snapshot(50));
        }

        var monitor = new DashboardChangeMonitor(databasePath);
        monitor.CheckForChanges().Should().BeFalse();
        var changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.Changed += () => changed.TrySetResult(true);

        using var service = new DashboardLiveUpdateService(monitor, TimeSpan.FromMilliseconds(25));
        service.PollInterval.Should().Be(TimeSpan.FromMilliseconds(25));
        await service.StartAsync(CancellationToken.None);

        try
        {
            using (var store = new SqliteAlertStore(databasePath))
            {
                store.Save(BaseTime.AddMinutes(1), Snapshot(60));
            }

            var completed = await Task.WhenAny(changed.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            completed.Should().Be(changed.Task);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    private static TemperatureSnapshot Snapshot(int temperatureC) =>
        new([new TemperatureReading(temperatureC * 1000, "/sys/class/hwmon/hwmon0/temp1_input")]);
}
