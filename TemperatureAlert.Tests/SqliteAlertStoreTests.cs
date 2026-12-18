using Microsoft.Data.Sqlite;

namespace TemperatureAlert.Tests;

public sealed class SqliteAlertStoreTests
{
    private static readonly DateTimeOffset FixedTimestamp = new(2026, 12, 18, 13, 16, 0, TimeSpan.Zero);
    private static readonly TemperatureReading HighestReading = new(52125, "/sys/class/hwmon/hwmon0/temp1_input");

    [Fact]
    public void Save_CreatesParentDirectoriesTablesAndAlertWithSensorReadings()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "nested", "data", "alerts.db");
        var snapshot = new TemperatureSnapshot(
        [
            HighestReading,
            new TemperatureReading(42500, "/sys/class/thermal/thermal_zone0/temp")
        ]);

        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(FixedTimestamp, snapshot);
        }

        File.Exists(databasePath).Should().BeTrue();
        using var connection = OpenDatabase(databasePath);
        AssertSingleAlert(connection);
        AssertReadings(connection);
    }

    [Fact]
    public void Save_InsertsIndependentRowsAcrossMultipleAlerts()
    {
        using var fixture = new TemporaryDirectory();
        var databasePath = Path.Combine(fixture.DirectoryPath, "alerts.db");
        var snapshot = new TemperatureSnapshot([HighestReading]);

        using (var store = new SqliteAlertStore(databasePath))
        {
            store.Save(FixedTimestamp, snapshot);
            store.Save(FixedTimestamp.AddSeconds(60), snapshot);
        }

        using var connection = OpenDatabase(databasePath);
        using var alertCommand = connection.CreateCommand();
        alertCommand.CommandText = "SELECT COUNT(*) FROM temperature_alerts;";
        Convert.ToInt64(alertCommand.ExecuteScalar()).Should().Be(2);

        using var readingCommand = connection.CreateCommand();
        readingCommand.CommandText = "SELECT COUNT(*) FROM temperature_readings;";
        Convert.ToInt64(readingCommand.ExecuteScalar()).Should().Be(2);
    }

    [Fact]
    public void Constructor_ThrowsClearStorageExceptionWhenDatabaseCannotBeInitialized()
    {
        using var fixture = new TemporaryDirectory();
        var blocker = fixture.CreateFile("blocker", "not a directory");
        var databasePath = Path.Combine(blocker, "alerts.db");

        var open = () => new SqliteAlertStore(databasePath);

        open.Should().Throw<AlertStorageException>()
            .WithMessage($"Failed to initialize SQLite database at '{databasePath}'*");
    }

    [Fact]
    public void Save_ThrowsClearStorageExceptionWhenTheStoreIsDisposed()
    {
        using var fixture = new TemporaryDirectory();
        var store = new SqliteAlertStore(Path.Combine(fixture.DirectoryPath, "alerts.db"));
        store.Dispose();

        var save = () => store.Save(FixedTimestamp, new TemperatureSnapshot([HighestReading]));

        save.Should().Throw<AlertStorageException>()
            .WithMessage("*Failed to store temperature alert in SQLite database*");
    }

    private static SqliteConnection OpenDatabase(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void AssertSingleAlert(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, timestamp, type, temperature_c, sensor FROM temperature_alerts;";
        using var reader = command.ExecuteReader();

        reader.Read().Should().BeTrue();
        reader.GetInt64(0).Should().Be(1);
        reader.GetString(1).Should().Be("2026-12-18T13:16:00.000Z");
        reader.GetString(2).Should().Be("temperature_alert");
        reader.GetDouble(3).Should().Be(52.125d);
        reader.GetString(4).Should().Be(HighestReading.SensorPath);
        reader.Read().Should().BeFalse();
    }

    private static void AssertReadings(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT alert_id, sensor, temperature_c FROM temperature_readings ORDER BY sensor;";
        using var reader = command.ExecuteReader();

        var readings = new List<(long AlertId, string Sensor, double Temperature)>();
        while (reader.Read())
        {
            readings.Add((reader.GetInt64(0), reader.GetString(1), reader.GetDouble(2)));
        }

        readings.Should().Equal(
            (1L, "/sys/class/hwmon/hwmon0/temp1_input", 52.125d),
            (1L, "/sys/class/thermal/thermal_zone0/temp", 42.5d));
    }
}
