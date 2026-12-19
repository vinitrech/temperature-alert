using Microsoft.Data.Sqlite;

namespace TemperatureDashboard;

public sealed class DashboardChangeMonitor
{
    private readonly string _databasePath;
    private readonly object _gate = new();
    private string? _lastFingerprint;
    private bool _hasBaseline;

    public DashboardChangeMonitor(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = Path.GetFullPath(databasePath);
    }

    public event Action? Changed;

    public bool CheckForChanges()
    {
        var fingerprint = ComputeFingerprint();

        lock (_gate)
        {
            if (!_hasBaseline)
            {
                _lastFingerprint = fingerprint;
                _hasBaseline = true;
                return false;
            }

            if (string.Equals(_lastFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return false;
            }

            _lastFingerprint = fingerprint;
        }

        Changed?.Invoke();
        return true;
    }

    private string ComputeFingerprint()
    {
        try
        {
            if (!File.Exists(_databasePath))
            {
                return "missing";
            }

            var file = new FileInfo(_databasePath);
            var metadata = $"{file.Length}:{file.LastWriteTimeUtc.Ticks}";

            try
            {
                using var connection = OpenReadOnly();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT
                        (SELECT COUNT(*) FROM temperature_alerts),
                        (SELECT COALESCE(MAX(id), 0) FROM temperature_alerts),
                        (SELECT COUNT(*) FROM temperature_readings);
                    """;

                using var reader = command.ExecuteReader();
                if (!reader.Read())
                {
                    return $"empty:{metadata}";
                }

                return $"data:{metadata}:{reader.GetInt64(0)}:{reader.GetInt64(1)}:{reader.GetInt64(2)}";
            }
            catch (Exception exception) when (IsDatabaseError(exception))
            {
                return $"error:{metadata}:{exception.GetType().Name}:{exception.Message}";
            }
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            return $"metadata-error:{exception.GetType().Name}";
        }
    }

    private SqliteConnection OpenReadOnly()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString();

        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static bool IsDatabaseError(Exception exception) =>
        exception is SqliteException
            or IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or ArgumentException
            or NotSupportedException;
}
