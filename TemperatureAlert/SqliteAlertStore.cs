using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TemperatureAlert;

public sealed class SqliteAlertStore : IAlertStore, IDisposable
{
    private const string AlertType = "temperature_alert";
    private readonly string _databasePath;
    private readonly SqliteConnection _connection;

    public SqliteAlertStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = Path.GetFullPath(databasePath);

        SqliteConnection? connection = null;
        try
        {
            var directory = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true,
                Pooling = false
            }.ToString();

            connection = new SqliteConnection(connectionString);
            connection.Open();
            InitializeSchema(connection);
            _connection = connection;
        }
        catch (Exception exception)
        {
            connection?.Dispose();
            throw new AlertStorageException(
                $"Failed to initialize SQLite database at '{_databasePath}': {exception.Message}",
                exception);
        }
    }

    public void Save(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        try
        {
            SaveCore(timestamp, snapshot);
        }
        catch (Exception exception)
        {
            throw new AlertStorageException(
                $"Failed to store temperature alert in SQLite database at '{_databasePath}': {exception.Message}",
                exception);
        }
    }

    public void Dispose() => _connection.Dispose();

    private static void InitializeSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS temperature_alerts (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                timestamp TEXT NOT NULL,
                type TEXT NOT NULL,
                temperature_c REAL NOT NULL,
                sensor TEXT NOT NULL,
                sensor_name TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_temperature_alerts_timestamp
                ON temperature_alerts (timestamp);

            CREATE TABLE IF NOT EXISTS temperature_readings (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                alert_id INTEGER NOT NULL REFERENCES temperature_alerts (id) ON DELETE CASCADE,
                sensor TEXT NOT NULL,
                sensor_name TEXT NULL,
                temperature_c REAL NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_temperature_readings_alert_id
                ON temperature_readings (alert_id);
            """;
        command.ExecuteNonQuery();
        EnsureSensorNameColumn(connection, "temperature_alerts");
        EnsureSensorNameColumn(connection, "temperature_readings");
    }

    private static void EnsureSensorNameColumn(SqliteConnection connection, string tableName)
    {
        using (var infoCommand = connection.CreateCommand())
        {
            infoCommand.CommandText = $"PRAGMA table_info({tableName});";
            using var reader = infoCommand.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), "sensor_name", StringComparison.Ordinal))
                {
                    return;
                }
            }
        }

        using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN sensor_name TEXT NULL;";
        alterCommand.ExecuteNonQuery();
    }

    private void SaveCore(DateTimeOffset timestamp, TemperatureSnapshot snapshot)
    {
        using var transaction = _connection.BeginTransaction();
        var alertId = InsertAlert(transaction, timestamp, snapshot.Highest);
        InsertReadings(transaction, alertId, snapshot.Readings);
        transaction.Commit();
    }

    private long InsertAlert(
        SqliteTransaction transaction,
        DateTimeOffset timestamp,
        TemperatureReading highest)
    {
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO temperature_alerts (timestamp, type, temperature_c, sensor, sensor_name)
            VALUES ($timestamp, $type, $temperature_c, $sensor, $sensor_name)
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$timestamp", TemperatureAlertFormatter.FormatTimestamp(timestamp));
        command.Parameters.AddWithValue("$type", AlertType);
        command.Parameters.AddWithValue("$temperature_c", ToCelsius(highest));
        command.Parameters.AddWithValue("$sensor", highest.SensorPath);
        command.Parameters.AddWithValue("$sensor_name", (object?)highest.SensorName ?? DBNull.Value);

        var result = command.ExecuteScalar()
            ?? throw new InvalidOperationException("Inserting the temperature alert returned no row id.");
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private void InsertReadings(
        SqliteTransaction transaction,
        long alertId,
        IReadOnlyList<TemperatureReading> readings)
    {
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO temperature_readings (alert_id, sensor, sensor_name, temperature_c)
            VALUES ($alert_id, $sensor, $sensor_name, $temperature_c);
            """;
        var alertIdParameter = command.Parameters.Add("$alert_id", SqliteType.Integer);
        var sensorParameter = command.Parameters.Add("$sensor", SqliteType.Text);
        var sensorNameParameter = command.Parameters.Add("$sensor_name", SqliteType.Text);
        var temperatureParameter = command.Parameters.Add("$temperature_c", SqliteType.Real);
        alertIdParameter.Value = alertId;

        foreach (var reading in readings)
        {
            sensorParameter.Value = reading.SensorPath;
            sensorNameParameter.Value = (object?)reading.SensorName ?? DBNull.Value;
            temperatureParameter.Value = ToCelsius(reading);
            command.ExecuteNonQuery();
        }
    }

    private static double ToCelsius(TemperatureReading reading) => reading.MillidegreesCelsius / 1000d;
}
