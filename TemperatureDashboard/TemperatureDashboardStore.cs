using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TemperatureDashboard;

public sealed class TemperatureDashboardStore
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public TemperatureDashboardStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = Path.GetFullPath(databasePath);
    }

    public string DatabasePath { get; }

    public DashboardData LoadDashboard(TimeSpan sessionGap)
    {
        if (!File.Exists(DatabasePath))
        {
            return new DashboardData(Array.Empty<TemperatureSession>(), DatabaseExists: false, ErrorMessage: null);
        }

        try
        {
            var alerts = LoadAlerts();
            var sessions = TemperatureSessionBuilder.Build(alerts, sessionGap);
            return new DashboardData(sessions, DatabaseExists: true, ErrorMessage: null);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            return new DashboardData(
                Array.Empty<TemperatureSession>(),
                DatabaseExists: true,
                $"Failed to load dashboard data: {exception.Message}");
        }
    }

    public AlertDetails? LoadAlert(long alertId)
    {
        if (!File.Exists(DatabasePath))
        {
            return null;
        }

        try
        {
            using var connection = OpenReadOnly();
            var alert = LoadAlertRecord(connection, alertId);
            if (alert is null)
            {
                return null;
            }

            var readings = LoadReadings(connection, alertId);
            return new AlertDetails(alert, readings);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            throw new DashboardDataException(
                $"Failed to load alert details: {exception.Message}",
                exception);
        }
    }

    private IReadOnlyList<AlertRecord> LoadAlerts()
    {
        using var connection = OpenReadOnly();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, timestamp, type, temperature_c, sensor
            FROM temperature_alerts
            ORDER BY timestamp, id;
            """;

        using var reader = command.ExecuteReader();
        var alerts = new List<AlertRecord>();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            var rawTimestamp = reader.GetString(1);
            if (!TryParseTimestamp(rawTimestamp, out var timestamp))
            {
                continue;
            }

            alerts.Add(new AlertRecord(
                id,
                timestamp,
                reader.GetString(2),
                reader.GetDouble(3),
                reader.GetString(4)));
        }

        return alerts
            .OrderBy(alert => alert.Timestamp)
            .ThenBy(alert => alert.Id)
            .ToArray();
    }

    private static AlertRecord? LoadAlertRecord(SqliteConnection connection, long alertId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, timestamp, type, temperature_c, sensor
            FROM temperature_alerts
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", alertId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        if (!TryParseTimestamp(reader.GetString(1), out var timestamp))
        {
            return null;
        }

        return new AlertRecord(
            reader.GetInt64(0),
            timestamp,
            reader.GetString(2),
            reader.GetDouble(3),
            reader.GetString(4));
    }

    private static IReadOnlyList<SensorReadingRecord> LoadReadings(SqliteConnection connection, long alertId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, sensor, temperature_c
            FROM temperature_readings
            WHERE alert_id = $alert_id
            ORDER BY sensor, id;
            """;
        command.Parameters.AddWithValue("$alert_id", alertId);

        using var reader = command.ExecuteReader();
        var readings = new List<SensorReadingRecord>();
        while (reader.Read())
        {
            readings.Add(new SensorReadingRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetDouble(2)));
        }

        return readings.AsReadOnly();
    }

    private SqliteConnection OpenReadOnly()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString();

        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static bool TryParseTimestamp(string value, out DateTimeOffset timestamp) =>
        DateTimeOffset.TryParseExact(
            value,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out timestamp);

    private static bool IsDatabaseError(Exception exception) =>
        exception is SqliteException
            or IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or ArgumentException
            or NotSupportedException;
}
