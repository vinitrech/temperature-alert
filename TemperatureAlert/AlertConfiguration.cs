using System.Globalization;

namespace TemperatureAlert;

public static class AlertConfiguration
{
    public const string IntervalVariable = "TEMPERATURE_ALERT_INTERVAL_SECONDS";
    public const string SysfsRootVariable = "TEMPERATURE_SYSFS_ROOT";
    public const string DatabasePathVariable = "TEMPERATURE_ALERT_DB_PATH";

    public const int MaximumIntervalSeconds = 4_294_967;

    private const int DefaultIntervalSeconds = 60;
    private const string DefaultSysfsRoot = "/sys";
    private const string DefaultDatabasePath = "./data/temperature-alerts.db";

    public static AlertOptions FromEnvironment()
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        AddIfPresent(values, IntervalVariable);
        AddIfPresent(values, SysfsRootVariable);
        AddIfPresent(values, DatabasePathVariable);

        return Parse(values);
    }

    public static AlertOptions Parse(IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var intervalSeconds = ParseInterval(values);
        var sysfsRoot = ParseSysfsRoot(values);
        var databasePath = ParseDatabasePath(values);

        return new AlertOptions(intervalSeconds, sysfsRoot, databasePath);
    }

    private static void AddIfPresent(IDictionary<string, string?> values, string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (value is not null)
        {
            values.Add(name, value);
        }
    }

    private static int ParseInterval(IReadOnlyDictionary<string, string?> values)
    {
        if (!values.TryGetValue(IntervalVariable, out var value))
        {
            return DefaultIntervalSeconds;
        }

        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var interval)
            && interval > 0
            && interval <= MaximumIntervalSeconds)
        {
            return interval;
        }

        throw new ConfigurationException(
            $"Invalid {IntervalVariable} value '{Display(value)}': expected a positive integer number of seconds " +
            $"no greater than {MaximumIntervalSeconds}.");
    }

    private static string ParseSysfsRoot(IReadOnlyDictionary<string, string?> values)
    {
        if (!values.TryGetValue(SysfsRootVariable, out var value))
        {
            return DefaultSysfsRoot;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(value) && Path.IsPathFullyQualified(value))
            {
                return Path.GetFullPath(value);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // Convert invalid path syntax into the same clear configuration error as other invalid roots.
        }

        throw new ConfigurationException(
            $"Invalid {SysfsRootVariable} value '{Display(value)}': expected an absolute filesystem directory path.");
    }

    private static string ParseDatabasePath(IReadOnlyDictionary<string, string?> values)
    {
        if (!values.TryGetValue(DatabasePathVariable, out var value))
        {
            return Path.GetFullPath(DefaultDatabasePath);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return Path.GetFullPath(value);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // Convert invalid path syntax into the same clear configuration error as other invalid paths.
        }

        throw new ConfigurationException(
            $"Invalid {DatabasePathVariable} value '{Display(value)}': expected a filesystem path.");
    }

    private static string Display(string? value) => value ?? "<null>";
}
