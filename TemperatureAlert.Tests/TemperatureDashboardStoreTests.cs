using System.Globalization;
using Microsoft.Data.Sqlite;
using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class TemperatureDashboardStoreTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LoadDashboard_MissingDatabaseReturnsNotFoundAndCreatesNoFile()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "missing", "alerts.db");
        var store = new TemperatureDashboardStore(databasePath);

        var data = store.LoadDashboard(TimeSpan.FromMinutes(5));

        data.DatabaseExists.Should().BeFalse();
        data.ErrorMessage.Should().BeNull();
        data.Sessions.Should().BeEmpty();
        File.Exists(databasePath).Should().BeFalse();
        Directory.Exists(Path.GetDirectoryName(databasePath)).Should().BeFalse();
    }

    [Fact]
    public void LoadDashboard_ReturnsAlertsGroupedIntoSessionsOrderedByTimestamp()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var alertStore = new SqliteAlertStore(databasePath))
        {
            alertStore.Save(BaseTime.AddMinutes(10), Snapshot(55, "/sensor/a"));
            alertStore.Save(BaseTime, Snapshot(50, "/sensor/a"));
            alertStore.Save(BaseTime.AddMinutes(4), Snapshot(52, "/sensor/a"));
        }

        var store = new TemperatureDashboardStore(databasePath);

        var data = store.LoadDashboard(TimeSpan.FromMinutes(5));

        data.DatabaseExists.Should().BeTrue();
        data.ErrorMessage.Should().BeNull();
        data.Sessions.Should().HaveCount(2);
        data.Sessions[0].Number.Should().Be(1);
        data.Sessions[0].Alerts.Select(alert => alert.Timestamp).Should().Equal(
            BaseTime,
            BaseTime.AddMinutes(4));
        data.Sessions[0].Alerts.Select(alert => alert.TemperatureC).Should().Equal(50, 52);
        data.Sessions[0].Alerts.Should().OnlyContain(alert => alert.Type == "temperature_alert");
        data.Sessions[1].Number.Should().Be(2);
        data.Sessions[1].Alerts.Should().ContainSingle()
            .Which.TemperatureC.Should().Be(55);
    }

    [Fact]
    public void LoadDashboard_DatabaseWithoutExpectedTablesReturnsErrorMessage()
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

        var store = new TemperatureDashboardStore(databasePath);

        var data = store.LoadDashboard(TimeSpan.FromMinutes(5));

        data.DatabaseExists.Should().BeTrue();
        data.Sessions.Should().BeEmpty();
        data.ErrorMessage.Should().StartWith("Failed to load dashboard data:");
    }

    [Fact]
    public void LoadAlert_ReturnsAlertAndOnlyItsRelatedReadingsOrderedBySensor()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        long alertId;
        using (var alertStore = new SqliteAlertStore(databasePath))
        {
            alertStore.Save(
                BaseTime,
                new TemperatureSnapshot(
                [
                    new TemperatureReading(52500, "/sensor/b"),
                    new TemperatureReading(40000, "/sensor/a")
                ]));
            alertStore.Save(BaseTime.AddMinutes(30), Snapshot(60, "/sensor/c"));
        }

        using (var connection = OpenDatabase(databasePath))
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT id FROM temperature_alerts ORDER BY id LIMIT 1;";
            alertId = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        var store = new TemperatureDashboardStore(databasePath);

        var details = store.LoadAlert(alertId);

        details.Should().NotBeNull();
        details!.Alert.Id.Should().Be(alertId);
        details.Alert.Timestamp.Should().Be(BaseTime);
        details.Alert.Type.Should().Be("temperature_alert");
        details.Alert.TemperatureC.Should().Be(52.5);
        details.Alert.Sensor.Should().Be("/sensor/b");
        details.Readings.Select(reading => reading.Sensor).Should().Equal("/sensor/a", "/sensor/b");
        details.Readings.Select(reading => reading.TemperatureC).Should().Equal(40, 52.5);
    }

    [Fact]
    public void LoadAlert_NonExistentIdReturnsNull()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var alertStore = new SqliteAlertStore(databasePath))
        {
            alertStore.Save(BaseTime, Snapshot(50, "/sensor/a"));
        }

        var store = new TemperatureDashboardStore(databasePath);

        store.LoadAlert(999).Should().BeNull();
    }

    [Fact]
    public void LoadDashboard_IsReadOnlyAndDoesNotModifyDatabaseContents()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var alertStore = new SqliteAlertStore(databasePath))
        {
            alertStore.Save(BaseTime, Snapshot(50, "/sensor/a"));
        }

        var before = File.ReadAllBytes(databasePath);
        var store = new TemperatureDashboardStore(databasePath);

        store.LoadDashboard(TimeSpan.FromMinutes(5)).Sessions.Should().HaveCount(1);
        store.LoadAlert(1).Should().NotBeNull();

        File.ReadAllBytes(databasePath).Should().Equal(before);
    }

    [Fact]
    public void LoadDashboard_IgnoresRowsWithUnparseableTimestamps()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        using (var alertStore = new SqliteAlertStore(databasePath))
        {
        }

        using (var connection = OpenDatabase(databasePath))
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO temperature_alerts (timestamp, type, temperature_c, sensor)
                VALUES ('not-a-timestamp', 'temperature_alert', 50, '/sensor/a');
                """;
            command.ExecuteNonQuery();
        }

        var store = new TemperatureDashboardStore(databasePath);

        var data = store.LoadDashboard(TimeSpan.FromMinutes(5));

        data.DatabaseExists.Should().BeTrue();
        data.ErrorMessage.Should().BeNull();
        data.Sessions.Should().BeEmpty();
    }

    private static TemperatureSnapshot Snapshot(double celsius, string sensor) =>
        new([new TemperatureReading((int)(celsius * 1000), sensor)]);

    private static SqliteConnection OpenDatabase(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }
}
